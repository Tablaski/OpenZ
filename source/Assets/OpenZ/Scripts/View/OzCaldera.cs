using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    // One instance, owned by a new Volcanic scene. All geometry is made from the same
    // metre lattice as navigation. No edits to the imported level 7 environment.
    [DefaultExecutionOrder(-8000), DisallowMultipleComponent]
    public sealed partial class OzCaldera : MonoBehaviour
    {
        public string level;
        public TextAsset chart;
        public Shader terrainShader, skyShader;
        public Mesh blastFurnace;
        public Texture2D basalt, grain, ash;
        public static OzCaldera Active { get; private set; }
        internal static bool HasOwnSky => Active && Active.sky && RenderSettings.skybox == Active.sky;
        public static float StartHour(string level) => level == "L08" ? .525f : level == "L06" ? .122f : .171f;
        ZMapData map;
        OzFortHorizon lookout;
        int W, H;
        int style;
        bool sulphur => style == 1;
        bool mill => style == 2;
        public float SunOffset => stratovolcano ? 107f : sulphur ? -92f : mill ? -9f : 70f;
        readonly List<Vector3> streetLights = new List<Vector3>();
        uint seed;
        const float tau = 6.28318530718f;
        GameObject scenery;
        Material ground, stone, metal, sinter, lamp, sky, originalSky;
        readonly List<Object> owned = new List<Object>();
        public int VertexCount { get; private set; }
        public int Tris { get; private set; }
        public int Draws { get; private set; }
        public bool Ready { get; private set; }

        void Awake() { if (Application.isPlaying) Construct(); }
        public void Construct()
        {
            if (scenery || !OzVolcanic.Is(level)) return;
            var start = Time.realtimeSinceStartup;
            Active = this;
            map = ZMapData.FromJson(chart.text);
            lookout=new OzFortHorizon(map);
            W = map.width * 2; H = map.height * 2;
            IndexSpans();
            style = level == "L05" || stratovolcano ? 0 : level == "L06" ? 1 : 2;
            scenery = new GameObject(level + "_Caldera") { hideFlags = HideFlags.DontSave };
            scenery.transform.SetParent(transform, false);
            originalSky = RenderSettings.skybox;
            sky = Own(new Material(skyShader) { name = level + " sky" });
            sky.SetFloat("_Scene", style);
            sky.SetTexture("_Cloud", ash);
            RenderSettings.skybox = sky;
            ground = Surface("floor", 0);
            RouteAtlas();
            stone = Surface("pillars", 1);
            metal = Surface("iron", 2);
            sinter = Surface("sulphur vents", 3);
            lamp = Surface("fire", 4);
            Seed(1); if(stratovolcano)VolcanoSurface();else Terrain();
            Seed(2); if (!stratovolcano) Columns();
            if(Application.isPlaying) DressBreakables();
            Seed(3); if (stratovolcano) Shoulders(); else Rim();
            Seed(9); if (!mill) Highlands(); else DistantCrater();
            if(style==0) FaultAprons();
            Seed(4); if (sulphur) Terraces();
            Seed(5); if (mill)
            {
                Foundry();
                // Two local loading-bay floods catch the armour as it comes off the line.
                // No additional shadow maps or per-soldier components.
                GateLight("North gate",new Vector3(W*.5f-3,10,-34));
                GateLight("South gate",new Vector3(W*.5f+3,10,-H+34));
            }
            Seed(6); Banks();
            if(stratovolcano)
            {
                Seed(31); Talus();
                Seed(32); LavaCascade(P(110.51f,0,-102.7f),Vector3.left,.95f,true);
                // The rest of the channels stay low. One distinctive split fall marks the radar.
            }
            Seed(7); Details();
            uint prior=seed;
            Seed(72);Districts();
            if(level=="L05"){Seed(43);Islet();}
            seed=prior;
            Relief();
            Vents();
            var dn = FindFirstObjectByType<DayNight>();
            if (dn) dn.Apply(dn.timeOfDay);
            Ready=true;
            Debug.Log($"[Caldera] {level} built {VertexCount:N0} vertices / {Tris:N0} triangles in {Draws} meshes and {1000*(Time.realtimeSinceStartup-start):0} ms");
        }
        T Own<T>(T obj) where T : Object
        {
            obj.hideFlags = HideFlags.DontSave;
            owned.Add(obj);
            return obj;
        }
        Material Surface(string tag, float use)
        {
            var m = Own(new Material(terrainShader) { name = level + "_" + tag });
            m.SetTexture("_Basalt", basalt);
            m.SetTexture("_Ash", ash);
            m.SetTexture("_Grain", grain);
            if(scoria)m.SetTexture("_Strata",scoria);
            m.SetFloat("_Rugged",stratovolcano?1f:0f);
            m.SetVector("_Area", new Vector4(W, H, style, use));
            return m;
        }
        void DressBreakables()
        {
            // Keep artist-authored intact and broken geometry, damage transitions
            // and collision. Only their finish and little talus skirts vary by province.
            var rock = Surface("fractures",1.32f);
            var baseBatch = new Batch();
            foreach(var p in FindObjectsByType<RockPillar>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(p.gameObject.scene!=gameObject.scene || !p.pillar) continue;
                foreach(var mr in p.GetComponentsInChildren<MeshRenderer>(true))
                    if(mr.sharedMaterial && mr.sharedMaterial.name.StartsWith("M_RockZ_Volcanic",System.StringComparison.Ordinal))mr.sharedMaterial=rock;
                p.chunkMaterial=rock;
                var pos=p.transform.position;
                Seed(39+(int)pos.x*37-(int)pos.z*43);
                for (int k=0;k<(stratovolcano?6:14);k++)
                {
                    var q=pos+Axis(R()*tau)*R(.68f,1.6f)-Up(.046f);
                    Pebble(baseBatch,q,R(.073f,.38f),R(.13f,.61f),Tint(DarkFace,R(.76f,1.28f)));
                }
            }
            Flush(baseBatch,"Fracture_Scree",stone,false);
        }

        readonly List<Light> bays = new List<Light>(2);
        void GateLight(string label, Vector3 pos)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(scenery.transform,false);
            obj.transform.localPosition = pos;
            var l=obj.AddComponent<Light>();
            l.type=LightType.Point;
            l.shadows=LightShadows.None;
            l.range=26;
            l.color=C(0xffe6c6);
            l.intensity=0;
            bays.Add(l);
        }
        void Update()
        {
            if (mill && scenery) RunCable(Time.time);
        }
        void OnDestroy() { Clear(); }
        public void Clear()
        {
            if (Active == this) Active = null;
            if (sky && RenderSettings.skybox == sky) RenderSettings.skybox = originalSky;
            if (scenery) Release(scenery);
            scenery = null;
            foreach (var o in owned) if (o) Release(o);
            owned.Clear();
            bays.Clear();
            trolleys.Clear();
            streetLights.Clear();
            plumes.Clear();
            VertexCount = Tris = Draws = 0; Ready=false; span=null; coast=null;
        }
        static void Release(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        public void LightClock(DayNight dn, float t)
        {
            if (!sky || dn.gameObject.scene != gameObject.scene) return;
            ApplyLighting(dn,t,sky,stratovolcano,sulphur,mill);
            if (mill) foreach(var bay in bays) if (bay) bay.intensity=NightGrade.Night(t)*28f;
        }

        internal static void ApplyLighting(DayNight dn,float t,Material sky,bool stratovolcano,bool sulphur,bool mill)
        {
            float night = NightGrade.Night(t);
            float dusk = Mathf.Max(0, 1 - Mathf.Abs(t - .394f) * 9f);
            float dawn = DayNight.MorningK(t);
            float pink = Mathf.Max(dusk, dawn);
            Color mix = stratovolcano ? C(0xa2a19d) : sulphur ? C(0xd8c6a9) : C(0x7d9ecc);
            var horizon = Color.Lerp(Color.Lerp(stratovolcano ? C(0xe4c89d) : sulphur ? C(0xe0c2a0) : C(0x8dbfef), C(0xe4a89e), pink),
                mill ? C(0x664472) : C(0x423e62), night);
            sky?.SetColor("_Skydome", Color.Lerp(Color.Lerp(stratovolcano ? C(0x564f49) : sulphur ? C(0x66544a) : C(0x174d8c), C(0x63629a), pink), C(0x171742), night));
            sky?.SetColor("_SkyLow", horizon);
            sky?.SetFloat("_Twilight", pink);
            sky?.SetFloat("_Evening", night);
            RenderSettings.fogColor = Color.Lerp(horizon, mill ? C(0x433756) : C(0x4c4468), night * .70f);
            RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(RenderSettings.ambientSkyColor, mix, .57f), C(0xbfbfd5), night * .87f);
            RenderSettings.ambientEquatorColor = Color.Lerp(stratovolcano ? C(0x766858) : sulphur ? C(0xb6aea7) : C(0x928e9d), C(0x90849f), night);
            RenderSettings.ambientGroundColor = Color.Lerp(sulphur ? C(0x86694c) : C(0x665260), C(0x613947), night);
            if (dn.sun)
            {
                dn.sun.color = Color.Lerp(dn.sun.color, C(0xc0cef3), night * .86f);
                dn.sun.color = Color.Lerp(dn.sun.color, sulphur ? C(0xffdfb8) : (stratovolcano?C(0xffedcd):C(0xffdeb4)), (1-night) * (1-pink));
                dn.sun.intensity *= Mathf.Lerp(stratovolcano?1.64f:sulphur?1.14f:1.26f, 1.74f, night);
            }
            Shader.SetGlobalFloat("_CalderaNight", night);
        }
        public void Air(float night, float golden)
        {
            ApplyAir(night,golden,mill);
        }

        internal static void ApplyAir(float night,float golden,bool mill)
        {
            Shader.SetGlobalColor("_FogColor", RenderSettings.fogColor);
            Shader.SetGlobalFloat("_FogDensity", Mathf.Lerp(.00048f, mill ? .0005f : .00048f, night));
            Shader.SetGlobalFloat("_FogHeightFalloff", 35f);
            Shader.SetGlobalFloat("_FogSunScatter", .55f + .27f*golden);
        }
        void Seed(int pass) { seed = (uint)(150039UL + (uint)style * 911UL + (uint)pass * 87553UL); }
        float R()
        {
            uint a = seed;
            a ^= a << 13; a ^= a >> 17; a ^= a << 5;
            seed = a;
            return (a >> 8) * (1f / 16777216f);
        }
        float R(float a, float b) => a + (b-a)*R();
        static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Color Tint(Color c, float k) => new Color(c.r*k,c.g*k,c.b*k, c.a);
        static Vector3 P(float x, float y, float z) => new Vector3(x,y,z);
        static Vector3 Up(float y) => new Vector3(0, y, 0);
        static Vector3 Axis(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        static float N(float x, float y) => Mathf.Clamp01(Mathf.PerlinNoise(x + 99.87f, y + 145.14f));
        bool Cliff(int x, int y) => x >= 0 && y >= 0 && x < map.width && y < map.height && map.ClassAt(x, y) == ZClass.Impassable && Deck(x,y)==0 && !map.LavaAt(x, y);
        bool Lava(int x,int y) => map.LavaAt(x,y) || UnderSpan(x,y);
    }
}

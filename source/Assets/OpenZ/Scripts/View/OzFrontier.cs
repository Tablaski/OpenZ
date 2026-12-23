using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;

namespace OpenZ
{
    // One world per scene. Artwork is an overlay on the original campaign's tile
    // and object coordinates. A detail instance never contributes a hit collider.
    [DefaultExecutionOrder(-8000),DisallowMultipleComponent]
    public sealed partial class OzFrontier:MonoBehaviour
    {
        public const string Mayhem="L19";
        public static bool Polar(string s)=>s=="L09"||s=="L11"||s=="L12";
        public static bool Grove(string s)=>s=="L13"||s=="L14"||s=="L15";
        public static bool Added(string s)=>Polar(s)||Grove(s)||s==Mayhem;
        public static bool Enabled(string s)=>Added(s)||(s=="L10"&&!UseOldWall);
        static readonly bool oldWall=System.Array.Exists(System.Environment.GetCommandLineArgs(),s=>string.Equals(s,"-oz-l10-v1",System.StringComparison.OrdinalIgnoreCase));
#if UNITY_EDITOR
        public static bool CompareOriginal, EditorFlow, Measure;
        public static bool UseOldWall=>oldWall||CompareOriginal;
#else
        const bool Measure=false;
        public static bool UseOldWall=>oldWall;
#endif
        public static float StartHour(string s)=>s=="L09"?.16f:s=="L10"?.122f:s=="L11"?.557f:s=="L12"?.065f:
            s=="L13"?.184f:s=="L14"?.157f:s=="L15"?.605f:.51f;
        public static string Label(string s)=>s=="L09"?"SLIPPERY JIM":s=="L10"?"THE WALL":s=="L11"?"CHILLY WILLY":
            s=="L12"?"HEAVY METAL":s=="L13"?"HOT N STEAMY":s=="L14"?"RESTORATION":s=="L15"?"SWAMP FEVER":s==Mayhem?"MAYHEM":s;
        public static string SceneId(string id)=>id+(Polar(id)?"_Arctic":Grove(id)?"_Jungle":id==Mayhem?"_Mayhem":"_TheWall");
        public static string Tag(string id)=>id+" · "+Label(id);
        public static OzFrontier Active {get; private set;}
        internal static bool OwnSky=>Active && Active.sky && RenderSettings.skybox==Active.sky;
        public static void AttachWall(ZGame g)
        {
            if(UseOldWall || g.level!="L10" || Active)return;
            var kit=Resources.Load<GameObject>("OpenZ/Maps/WallV2");
            if(!kit){Debug.LogError("Missing Wall V2. Original profile active.");return;}
            var root=Instantiate(kit);
            root.name="Wall V2";
            if(root.scene!=g.gameObject.scene)SceneManager.MoveGameObjectToScene(root,g.gameObject.scene);
            root.SetActive(true);
        }
        public string level;
        public TextAsset chart, basin;
        public Shader shader, skyShader, vapour;
        public Texture2D grain, strata, page, shoulder, breeze, surface, overgrowth, noise;
        [System.Serializable] public sealed class Prop
        {
            public string name;
            public Mesh mesh;
            public Material[] materials;
            public Quaternion rotation;
            public Vector3 factor,offset;
            public Bounds bounds;
        }
        public Prop[] models;
        readonly Dictionary<string,Prop> kit=new Dictionary<string,Prop>();
        readonly List<Object> owned=new List<Object>();
        static void Drop(Object o){if(Application.isPlaying)Destroy(o);else DestroyImmediate(o);}
        T Own<T>(T resource) where T:Object {resource.hideFlags=HideFlags.DontSave;owned.Add(resource);return resource;}
        int W,H,id;
        ZMapData map;
        OzFortHorizon lookout;
        GameObject scenery;
        Material ground,stone,trim,lamp,sky,before,tide,ice,cliff,leaf;
        Texture2D route,delta;
        byte[] depth,drive;
        Color horizon;
        bool winter=>id<=12;
        bool tropical=>id>=13&&id<=15;
        bool port=>id==19;
        bool wall=>id==10;
        public bool Ready { get; private set; }
        public int VertexCount{get;private set;}
        public int Tris{get;private set;}
        public int Draws{get;private set;}
        public float SunOffset=>id==12?127f:port?42f: id==13?97f:id==14?116f:126f;
        uint seed;
        const float tau=6.28318530718f;
        void Seed(int pass){seed=(uint)(150039UL+(uint)id*911ul+(uint)pass*87553UL);}
        float R(){uint a=seed;a^=a<<13;a^=a>>17;a^=a<<5;seed=a;return(a>>8)*(1f/16777216f);}
        float R(float a,float b)=>a+(b-a)*R();
        static Color C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Color Tint(Color c,float k)=>new Color(c.r*k,c.g*k,c.b*k,c.a);
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        static Vector3 Up(float y)=>new Vector3(0,y,0);
        static Vector3 Axis(float a)=>new Vector3(Cos(a),0,Sin(a));
        static float N(float x,float y)=>Clamp01(PerlinNoise(x+99.87f,y+145.14f));
        static float Smooth(float a,float b,float v)=>SmoothStep(0,1,InverseLerp(a,b,v));
        void Awake(){if(Application.isPlaying)Construct();}
        public void Construct()
        {
            if(scenery||!Enabled(level))return;
            double begin=Time.realtimeSinceStartupAsDouble;
            id=int.Parse(level.Substring(1));
            map=ZMapData.FromJson(chart.text);
            lookout=new OzFortHorizon(map);
            W=map.width*2;H=map.height*2;
            if(map.file!="p02_bb_orig"+level.Substring(1)+".map")throw new InvalidDataException(level+" map");
            foreach(var m in models)kit.Add(m.name,m);
            LoadFields();
            Active=this;
            scenery=new GameObject(level+"_Scenery"){hideFlags=HideFlags.DontSave};
            scenery.transform.SetParent(transform,false);
            before=RenderSettings.skybox;
            sky=Own(new Material(skyShader){name=level+" horizon"});
            RenderSettings.skybox=sky;
            sky.SetTexture("_Cloud",noise);sky.SetFloat("_Scene",id);
            ground=Surface("basin",0);stone=Surface("column",1);trim=Surface("iron",2);tide=Surface("tide",3);
            lamp=Surface("lamp",4);ice=Surface("ice",5);cliff=Surface("crag",6);leaf=Surface("undergrowth",7);
            var dn=FindFirstObjectByType<DayNight>();
            if(dn)
            {
                dn.timeOfDay=StartHour(level);DayNight.LevelStartTod=dn.timeOfDay;
                if(dn.sun && dn.sun.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalLightData data))
                {
                    data.usePipelineSettings=false;
                    dn.sun.shadowBias=.173f;
                    dn.sun.shadowNormalBias=.139f;
                }
            }
            Seed(11);
            if(wall)SkinWall();else{BuildBed();MakeBanks();}
            DressColumns();
            if(winter)North();
            if(winter && !wall)WinterShelf();
            if(tropical)Greenbelt();
            if(port)Harbour();
            drive=null;
            PlacePosts();
            PlaceGroups();
            ParticleFinish();
            if(Application.isPlaying&&undergrowth.Count!=0)FxManager.Exploded+=Scatter;
            if (dn) dn.Apply(dn.timeOfDay);
            Ready=true;
            Debug.Log($"[Frontier] {level} {VertexCount:N0} vertices {Tris:N0} tris {Draws} draws in {(Time.realtimeSinceStartupAsDouble-begin)*1000:0}ms");
        }
        void LoadFields()
        {
            byte[] binary=basin.bytes;
            using var r=new BinaryReader(new MemoryStream(binary,false));
            if(r.ReadUInt32()!=0x33425a4f||r.ReadInt32()!=W*8||r.ReadInt32()!=H*8)throw new InvalidDataException(level+" area");
            int n=r.ReadInt32();
            Texture2D Expand(int start,int len,int scale)
            {
                var pixels=new byte[W*H*scale*scale*4];
                using(var s=new DeflateStream(new MemoryStream(binary,start,len,false),CompressionMode.Decompress))
                {
                    for(int i=0;i<pixels.Length;)
                    {
                        int k=s.Read(pixels,i,pixels.Length-i);if(k<=0)throw new EndOfStreamException("Short "+level);
                        i+=k;
                    }
                    if(s.ReadByte()>=0)throw new InvalidDataException("Profile overflow "+level);
                }
                if(scale==4)depth=pixels;
                else drive=pixels;
                var t=Own(new Texture2D(W*scale,H*scale,TextureFormat.RGBA32,true,true)
                    {name=level+" field "+scale,wrapMode=TextureWrapMode.Clamp,anisoLevel=4,filterMode=FilterMode.Trilinear});
                t.SetPixelData(pixels,0);t.Apply(true,true);return t;
            }
            route=Expand(16,n,8);delta=Expand(16+n,binary.Length-16-n,4);
        }
        Material Surface(string tag,float mode)
        {
            var m=Own(new Material(shader){name=level+" "+tag});
            m.SetVector("_Area",new Vector4(W,H,id,mode));
            m.SetTexture("_Road",route);m.SetTexture("_Field",delta);
            m.SetTexture("_Grain",grain);m.SetTexture("_Rock",strata);m.SetTexture("_Soil",page);m.SetTexture("_Dust",shoulder);
            m.SetTexture("_Current",breeze);m.SetTexture("_Ground",surface);m.SetTexture("_Grass",overgrowth);m.SetTexture("_Dirt",noise);
            return m;
        }
        void OnDestroy()=>Clear();
        public void Clear()
        {
            if(Active==this)
            {
                if(wall)
                {
                    Shader.SetGlobalFloat("_OzWallSurface",0);
                    Shader.SetGlobalTexture("_OzWallRoad",null);
                    Shader.SetGlobalTexture("_OzWallCliffs",null);
                    Shader.SetGlobalTexture("_OzWallGrit",null);
                    Shader.SetGlobalTexture("_OzWallWeather",null);
                    Shader.SetGlobalTexture("_OzWallStone",null);
                }
                Shader.SetGlobalFloat("_OzFrontNight",0);
                Shader.SetGlobalFloat("_OzSalvageMoon",0);
                Active=null;
            }
            if(sky&&RenderSettings.skybox==sky)RenderSettings.skybox=before;
            if(scenery)Drop(scenery);
            ReleaseHorizon();
            ReleaseContact();
            scenery=null;
            foreach(var o in owned)if(o)Drop(o);
            owned.Clear();kit.Clear();depth=drive=null;VertexCount=Tris=Draws=0;Ready=false;
            ClearSites();groves.Clear();pendants.Clear();flares.Clear();particles.Clear();capMaterial.Clear();ridgeHeight=null;falls=null;
            anchors.Clear();
        }
    }
}

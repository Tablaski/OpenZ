using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace OpenZ
{
    // One static strip per fort. Outside the art hierarchy so that debris,
    // recolouring and the base-to-ruin swap never pick up pieces of ground.
    // No colliders, polling, light sources or edits to building geometry.
    [DefaultExecutionOrder(170)]
    public sealed class OzFortFooting : MonoBehaviour
    {
                                                                             
                                                                            
                                                                                
        static readonly Vector2[] edge={
            new(3.43f,8.35f),new(3.58f,7.44f),new(3.81f,6.83f),new(4.29f,6.89f),
            new(5.47f,8.23f),new(6.39f,8.42f),new(6.68f,8.62f),new(8.27f,8.57f),
            new(8.48f,8.27f),new(8.92f,8.12f),new(9.59f,7.29f),new(9.68f,6.79f),
            new(9.98f,6.53f),new(9.96f,4.76f),new(9.59f,4.39f),new(9.55f,3.83f),
            new(8.93f,3.09f),new(8.10f,2.60f),new(8.17f,1.58f),new(7.85f,1.19f),
            new(7.85f,-3.39f),new(8.92f,-4f),new(9.54f,-4.71f),new(9.63f,-5.24f),
            new(9.98f,-5.68f),new(9.97f,-7.51f),new(9.60f,-7.81f),new(9.58f,-8.49f),
            new(8.94f,-9.31f),new(8.42f,-9.49f),new(8.24f,-9.87f),new(6.71f,-9.87f),
            new(6.32f,-9.68f),new(5.61f,-9.61f),new(4.30f,-8.05f),new(3.61f,-8.17f),
            new(3.53f,-9.28f),new(1.62f,-9.29f),new(1.29f,-8.99f),new(0,-8.99f)
        };
        readonly List<Mesh> meshes=new List<Mesh>(2);
        Material surface;
        static Color From(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        void Start()
        {
            var game=GetComponent<ZGame>();
            if(!game || game.level=="L13" || game.World?.Map==null)return;
            var shader=Resources.Load<Shader>("OpenZ/FX/OzFortFooting");
            if(!shader || !shader.isSupported){Debug.LogError("[Fort footing] material unavailable");return;}
            int kind=OzFogBiomeLooks.BiomeOf(game.level,game.World.Map.planet);
            surface=new Material(shader){name="Accumulation",hideFlags=HideFlags.DontSave};
            foreach(var o in game.World.Objects)
            {
                if(!o.IsFort || !game.StaticViews.TryGetValue(o.Id,out var house)||!house)continue;
                Build(game,house.transform,kind);
            }
#if UNITY_EDITOR
            Debug.Log($"[Fort footing] {game.level} {meshes.Count} foundations, biome {kind}");
#endif
        }
        void Build(ZGame game,Transform house,int kind)
        {
            bool cold=kind==OzFogBiomeLooks.Arctic;
            int dark,light;
            float peak,width,opacity;
            switch(kind)
            {
                case OzFogBiomeLooks.Arctic: dark=0x7895af;light=0xe6f1f8;peak=.31f;width=.95f;opacity=.98f;break;
                case OzFogBiomeLooks.Lava:
                    bool pale=game.level=="L06";
                    dark=pale?0x624b37:0x2d2627;light=pale?0xc2a883:game.level=="L08"?0x5b5355:0x65554d;
                    peak=.143f;width=.70f;opacity=.82f;break;
                case OzFogBiomeLooks.Jungle: dark=0x3c3828;light=0x77734a;peak=.164f;width=.78f;opacity=.81f;break;
                case OzFogBiomeLooks.City: dark=0x332f2c;light=0x776b5e;peak=.107f;width=.63f;opacity=.71f;break;
                default: dark=0x764d32;light=0xcc985c;peak=.187f;width=.85f;opacity=.86f;break;
            }
            Color shade=From(dark),sun=From(light);
            bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
            var path=new List<Vector2>(330);
            void Trace(Vector2 p,Vector2 q)
            {
                int cuts=CeilToInt(Vector2.Distance(p,q)*3.9f);
                for(int s=0;s<cuts;s++)path.Add(Vector2.Lerp(p,q,(float)s/cuts));
            }
            for(int i=1;i<edge.Length;i++)Trace(edge[i-1],edge[i]);
            Vector2 Flip(Vector2 v) => new Vector2(-v.x,v.y);
            for(int i=edge.Length-1;i>0;i--)Trace(Flip(edge[i]),Flip(edge[i-1]));
            path.Add(Flip(edge[0]));
            const int strips=5;
            int size=path.Count*strips;
            var v=new Vector3[size];
            var col=new Color32[size];
            var tris=new int[(path.Count-1)*(strips-1)*6];
            int t=0;
            for(int i=0;i<path.Count;i++)
            {
                Vector2 p=path[i];
                var tangent=(path[Min(i+1,path.Count-1)]-path[Max(i-1,0)]).normalized;
                var side=new Vector3(-tangent.y,0,tangent.x);
                var local=new Vector3(p.x,0,p.y);
                var world=house.TransformPoint(local);
                float low=PerlinNoise(world.x*.313f+36.2f,world.z*.364f+22);
                float high=PerlinNoise(world.z*1.692f+33,world.x*1.463f-3);
                float drift=SmoothStep(.04f,1,InverseLerp(.215f,.78f,.76f*low+.24f*high));
                float end=SmoothStep(0,1,Clamp01(Min(i,path.Count-1-i)/6f));
                float sheltered=Clamp01((Abs(p.x)-3.36f)/2.35f);
                float bank=peak*(.23f+1.23f*drift+.18f*high)*end;
                float reach=width*(.32f+.77f*drift+.23f*high)*Lerp(.49f,1,sheltered);
                float lift=Clamp(game.GroundYBase(world.x,world.z)-world.y,-.11f,.175f);
                for(int k=0;k<strips;k++)
                {
                    float d=k==0?-.265f:k==1?.024f:k==2?.28f*reach:k==3?.64f*reach:reach;
                    float h=k==0?1.12f:k==1?.96f:k==2?.69f:k==3?.23f:0;
                    int a=i*strips+k;
                    v[a]=local+side*d+Vector3.up*(lift+(k==4?-.036f:.018f)+bank*h);
                    float value=k==0?.09f:k==1?(cold?.66f:.22f):k==2?.82f:.61f;
                    var c=Color.Lerp(shade,sun,value+.41f*(high-.5f)+.23f*(low-.5f));
                    if(linear)c=c.linear;
                    c.a=(k==4?0:k==3?.58f:.996f)*end*opacity*(.58f+.48f*drift);
                    col[a]=c;
                    if(k==0||i==0)continue;
                    int b=a-strips-1;
                    tris[t++]=b;tris[t++]=b+1;tris[t++]=a;
                    tris[t++]=b;tris[t++]=a;tris[t++]=a-1;
                }
            }
            var m=new Mesh{name="Tower deposits",hideFlags=HideFlags.DontSave};
            meshes.Add(m);m.vertices=v;m.colors32=col;m.triangles=tris;
            m.RecalculateNormals();m.RecalculateBounds();m.UploadMeshData(true);
            var obj=new GameObject("Tower skirts"){hideFlags=HideFlags.DontSave,layer=house.gameObject.layer};
            obj.transform.SetParent(transform,false);
            obj.transform.SetPositionAndRotation(house.position,house.rotation);
            obj.AddComponent<MeshFilter>().sharedMesh=m;
            var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=surface;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        void OnDestroy()
        {
            foreach(var m in meshes)if(m)Destroy(m);
            if(surface)Destroy(surface);
        }
    }
}

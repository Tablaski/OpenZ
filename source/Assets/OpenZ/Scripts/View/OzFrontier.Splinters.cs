using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        // The hull/death event belongs to the world. Fragments are short-lived
        // scenery. They cannot change paths, damage, or the simulation RNG.
        sealed class LooseCrown
        {
            public Mesh mesh;
            public Material[] mats;
            public Vector3 origin, scale, foot, axis, reach;
            public Quaternion rotation;
            public float age, duration;
            public bool landed;
            public Transform holder;
            public float ground;
        }
        List<LooseCrown> falling;
        readonly Stack<MeshRenderer> folded=new Stack<MeshRenderer>(6);
        Transform RentCrown(LooseCrown c)
        {
            if(folded.Count==0)
            {
                var node=new GameObject("Toppling tree"){hideFlags=HideFlags.DontSave};
                node.transform.SetParent(scenery.transform,false);
                node.AddComponent<MeshFilter>();
                var renderer=node.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
                folded.Push(renderer);
            }
            var crown=folded.Pop();
            crown.GetComponent<MeshFilter>().sharedMesh=c.mesh;
            crown.sharedMaterials=c.mats;
            crown.transform.localScale=c.scale;
            crown.transform.SetPositionAndRotation(c.origin,c.rotation);
            crown.gameObject.SetActive(true);
            return crown.transform;
        }
        Vector3 LeanIntoClearing(Vector3 p,Vector3 aim,float length)
        {
            // Strike pushes the trunk away. Deflect only where the crown
            // would go through a bank, rock face or an intact building.
            float best=-100f;
            var picked=aim;
            for(int i=0;i<12;i++)
            {
                var dir=Quaternion.Euler(0,30*((i+1)/2)*(i%2==1?-1:1),0)*aim;
                float score=2.6f*Vector3.Dot(dir,aim);
                for(int j=1;j<=4;j++)
                {
                    var q=p+dir*(length*(.23f*j));
                    if(ShelterAt(q.x,q.z) || q.x<0||q.z>0||q.x>W||-q.z>H)
                        score-=8f;
                    else
                    {
                        if(Field(q.x,q.z,2)<.29f)score-=6f;
                        if(Field(q.x,q.z,3)<.38f)score-=4f;
                        if(Field(q.x,q.z)<.06f)score-=3f;
                    }
                }
                if(score<best)continue;
                best=score;picked=dir;
                if(best>2.55f)break;
            }
            return picked;
        }
        static readonly string[] TimberHits={"Foley/sd_dive_land_sand_a","Foley/sd_dive_land_sand_b","Foley/sd_dive_land_sand_c"};
        static readonly string[] Snap={"s3_creak_c","s3_creak_d"};
        void TipTree(Site item,Vector3 impact)
        {
            var c=item.crown;
            if(c==null || !c.mesh || falling?.Count>=24)return;
            var camera=Camera.main;
            if(camera && !DetailKit.OnScreen(camera,item.foot,.19f))return;
            c.foot=item.foot;
            var direction=item.foot-impact;
            direction.y=0;
            direction=direction.sqrMagnitude<.0004f?Axis(1.59f*item.foot.z+.84f*item.foot.x):direction.normalized;
            direction=LeanIntoClearing(c.foot,direction,item.height);
            #if UNITY_EDITOR
            if(Application.isBatchMode)Debug.Log($"[OpenZ] fall {item.kind} at {c.foot} direction {direction:F3}");
#endif
            c.axis=Vector3.Cross(Vector3.up,direction);
            c.holder=RentCrown(c);
            c.ground=Clamp(Height(c.foot.x,c.foot.z)-c.foot.y,0,.39f);
            c.reach=direction*(.72f*item.height);
            c.duration=Clamp(.29f*Sqrt(item.height),.48f,.94f);
            falling??=new List<LooseCrown>(24);falling.Add(c);
            if(item.height>3f)DetailProp.Play("dtl_tree_creak",Snap,c.foot,.33f,1.02f,-1,0f);
        }
        void FallingTick(float dt)
        {
            if(falling==null)return;
            for(int j=falling.Count-1;j>=0;j--)
            {
                var c=falling[j];
                c.age+=dt;
                float down=c.age-c.duration;
                if(down>=1.64f || !c.mesh)
                {
                    if(c.holder)
                    {
                        c.holder.gameObject.SetActive(false);
                        folded.Push(c.holder.GetComponent<MeshRenderer>());
                        c.holder=null;
                    }
                    falling[j]=falling[falling.Count-1];falling.RemoveAt(falling.Count-1);
                    continue;
                }
                float u=Clamp01(c.age/c.duration);
                float rise=Max(0,down)*PI/.26f;
                float angle=86.4f*u*(.28f+.72f*u)-5.8f*Abs(Sin(rise))*Exp(-4.3f*Max(down,0));
                var rot=Quaternion.AngleAxis(angle,c.axis);
                var pos=c.foot+rot*(c.origin-c.foot)+Up(c.ground*u*u-2.26f*Smooth(.37f,1.64f,down));
                if(down>=0&&!c.landed)
                {
                    c.landed=true;
                    var at=c.foot+c.reach;
                    at.y=Height(at.x,at.z);
                    DetailProp.Play("dtl_tree_crash",TimberHits,at,.54f,.91f,-1,0f);
                    Shatter(new Site{foot=at,radius=.83f,height=1.1f,kind=winter?"small":"fan"},(int)(c.foot.z*141f),false,false,true);
                }
                c.holder.SetPositionAndRotation(pos,rot*c.rotation);
            }
        }
        enum DebrisType : byte { Ice, Granite, Thatch, Slats, Steel, Leaves, Berry, Powder, Dust }
        struct Chip
        {
            public Vector3 start, end, size;
            public float age, life, flight, lift, turn, spin, roll, crush;
            public Vector3 slide;
            public Color tint;
            public DebrisType kind;
        }
        List<Chip> chips;
        Batch chipsDraw, hazeDraw;
        Mesh chipMesh, hazeMesh;
        Material hazeMat;
        int nextChip;
        const int Capacity=280;

        void Shatter(Site site, int key, bool hut, bool timber, bool brush)
        {
            var c=site.foot;
            var camera=Camera.main;
            if(camera && !DetailKit.OnScreen(camera,c,.15f))return;
            bool snow=winter && !timber && (hut||site.kind=="drift"||site.kind=="small"||site.kind=="pineA"||site.kind=="pineB");
            bool steel=port&&(hut||site.kind=="lantern"||!brush||site.kind.StartsWith("cargo",System.StringComparison.Ordinal));
            bool leaves=brush&&tropical&&!timber;
            bool berries=site.kind=="berries";
            bool bollard=site.kind=="lantern" || site.kind=="stake";
            float radius=Clamp(site.radius,.31f,1.66f);
            int count=berries?15:brush?(site.height<1.6f?6:11):hut?35:22;
            chips??=new List<Chip>(Capacity);
            var rng=new System.Random(unchecked(key*37139+id*73487));
            float Pick(float a,float b)=>a+(b-a)*(float)rng.NextDouble();
            for(int j=0;j<count;j++)
            {
                bool powder=j<(brush?1:hut?8:5);
                bool panels=!powder&&(j%4==0||j%7==3);
                // Split the roof into three broad sections. Start along the eaves,
                // above the wall splinters and low dust of the first frame.
                bool roof=hut && (timber||snow) && (j==8 || j==16 || j==24);
                DebrisType k=powder?(winter?DebrisType.Powder:DebrisType.Dust):
                    berries?(j%3==0?DebrisType.Berry:j%3==1?DebrisType.Slats:DebrisType.Ice):
                    snow?DebrisType.Ice:steel?DebrisType.Steel:leaves?DebrisType.Leaves:
                    timber?(hut && (j&2)==0?DebrisType.Thatch:DebrisType.Slats):DebrisType.Granite;
                float phi=Pick(0,tau),path=Pick(.13f,1.0f);
                if(roof)phi=key*.726f+j*(tau/24f)+Pick(-.19f,.19f);
                var dir=Axis(phi);
                var start=c+dir*(radius*Pick(.14f,.71f))+Up(.18f+Pick(.13f,.61f)*Min(2.6f,site.height));
                var end=c+dir*radius*(.37f+1.97f*path);
                if(roof)
                {
                    start=c+dir*(radius*.64f)+Up(site.height*(snow?.49f:.82f));
                    end=c+dir*radius*Pick(1.11f,1.96f);
                }
                else if(hut && (j==1 || j==3 || j==6 || j==13 || j==26 || j==29))
                {
                    start=c+dir*(radius*.85f)+Up(.149f);
                    end=c+dir*radius*Pick(1.17f,1.53f);
                }
                if(bollard && port)
                {
                    if(Field(end.x,end.z)<.43f)
                    {
                        dir=-dir;
                        end=c+dir*(radius*(.29f+1.48f*path));
                    }
                    if(Field(end.x,end.z)<.29f)end=Vector3.Lerp(c,end,.11f);
                }
                end.y=Height(end.x,end.z);
                float life=Pick(brush?1.38f:3.71f,brush?2.54f:6.25f);
                float speed=Pick(.72f,1.22f);
                float dim=Pick(.06f,.144f)*(panels?1.69f:1f)*(brush?.63f:1f);
                Color col;
                Vector3 size;
                switch(k)
                {
                    case DebrisType.Powder: case DebrisType.Dust:
                        float span=Pick(.91f,2.12f)*radius;
                        size=P(span,span*Pick(.67f,1.26f),Pick(.24f,.62f));
                        start.y=c.y+(hut && (j&1)==1?.19f:Pick(.36f,.89f));
                        end.y=start.y+Pick(.3f,1.17f);
                        life=Pick(.63f,1.54f);
                        col=new Color(Pick(.02f,.99f),1,snow?.95f:!winter?0:.73f,1);
                        break;
                    case DebrisType.Berry:
                    size=Vector3.one*Pick(.032f,.066f);
                    col=C(j%2==0?0xc33823:0x842730);
                    break;
                case DebrisType.Ice:
                    size=P(1.42f,Pick(.49f,.95f),1.01f)*dim;
                        col=C(panels?0xecf5ff:j%3==1?0x9cbde0:0xc2dcf1);
                        break;
                    case DebrisType.Thatch:
                        size=P(Pick(1.67f,2.59f),.42f,Pick(.61f,1.06f))*dim;
                        col=C(j%2==0?0xbf9147:0x906427);
                        break;
                    case DebrisType.Leaves:
                        size=P(1.83f,.119f,.56f)*dim;
                        col=C((key+j)%3==0?0x7d9835:0x536e31);
                        break;
                    case DebrisType.Slats:
                        size=P(Pick(2.1f,3.54f),.27f,Pick(.12f,.37f))*dim;
                        col=C(panels?0x623d27:j%3==1?0x9b622f:0x79492c);
                        break;
                    case DebrisType.Steel:
                        size=P(Pick(1.4f,2.28f),.237f,1.05f)*dim;
                        col=C(j%3==0?0xab6033:panels?0x8c8173:0x58514b);
                        break;
                    default:
                        size=P(1.18f,.69f,1.14f)*dim;
                        col=C(winter?0x8795a7:j%2==1?0x635c43:0x807554);
                        break;
                }
                if(berries && k==DebrisType.Slats)
                {
                    size=P(Pick(.142f,.23f),.018f,.021f);
                    col=C(0x5d3925);
                }
                if(bollard && k==DebrisType.Steel)
                    size=j==2?P(.25f,.043f,.064f):P(.059f,.027f,.051f)*speed;
                if(roof)
                {
                    size=(snow?P(.461f,.187f,.334f):P(.62f,.099f,.41f))*
                        (j==8?1.13f:j==16?.74f:.91f);
                    if(!snow)size.z*=j==8?.90f:j==16?1.10f:.61f;
                    col=C(snow?0xe7f4ff:j==8?0xcba65c:j==16?0xb58a49:0xc39b5c);
                    speed=1f;
                }
                float vy=roof?Pick(-.88f,.55f):Pick(.69f,3.48f)*path*(brush?.57f:1f);
                float flight=(vy+Sqrt(vy*vy+19.62f*Max(.02f,start.y-end.y)))/9.81f;
                var chip=new Chip{start=start,end=end,turn=phi+Pick(-1.43f,1.26f),size=size,life=life,
                    flight=flight,lift=vy,spin=roof?(j==8?57f:j==16?-92f:19f):Pick(-540,540),roll=Pick(-10f,10f),kind=k,tint=powder?col:Tint(col,speed)};
                if(chips.Count<Capacity)chips.Add(chip);
                else chips[nextChip++%Capacity]=chip;
            }
        }

        // Two shared draws while active. No particle scripts on intact props.
        // Purely visual. Press fallen roof panels into the surface as the
        // tracks reach them. Leave distant debris and the airborne arc alone.
        void PressDebris(Vector3 at,Vector3 heading,float front)
        {
            if(heading.sqrMagnitude<.5f)return;
            for(int j=0;j<chips.Count;j++)
            {
                var q=chips[j];
                if(q.crush>0f||q.age<q.flight||q.size.x<.201f||
                    q.kind==DebrisType.Dust||q.kind==DebrisType.Powder)continue;
                var d=q.end-at;
                if(d.sqrMagnitude>25f)continue;
                float along=Vector3.Dot(d,heading);
                // Navigation clearance includes the nose and spaces between
                // vehicles. Wait for the leading tread to cover the fragment.
                float cross=Abs(heading.x*d.z-heading.z*d.x);
                if(along<-.37f || along>front*.73f || cross>front*.46f+q.size.z*.06f)continue;
                q.crush=.0001f;
                q.slide=heading*Min(.068f,q.size.x*.19f);
                q.life=Min(q.life,q.age+.45f);
                chips[j]=q;
            }
        }

        // A broken snow block has chipped shoulders and a bevel, no shared
        // central spike. Keep the top cap distinct from the buried ice.
        void IceBlock(Chip q,Vector3 c,Vector3 x,Vector3 y,Vector3 z)
        {
            var top=c+y*.86f+x*(.13f*Sin(q.turn*3f));
            var bottom=c-y*.77f;
            Vector3 prev=default,lip=default;
            for(int i=0;i<=6;i++)
            {
                int k=i==6?0:i;
                float phase=q.turn*.76f+q.spin*.053f+k*2.35f;
                float a=k*1.04719755f+.191f*Sin(phase);
                var r=x*(Cos(a)*(.92f+.21f*Sin(phase*.85f)))+z*(Sin(a)*(.92f+.13f*Cos(phase)));
                var under=c+r-y*(.57f+.14f*Cos(phase));
                var edge=top+r*(.61f+.219f*Cos(phase*.67f))-y*(.24f+.29f*Sin(phase));
                if(i!=0)
                {
                    chipsDraw.Quad(prev,lip,edge,under,Tint(q.tint,.49f),Tint(q.tint,.87f+.09f*Cos(phase)));
                    chipsDraw.Tri(lip,top,edge,Tint(q.tint,1.023f));
                    chipsDraw.Tri(prev,under,bottom,Tint(q.tint,.48f));
                }
                prev=under;lip=edge;
            }
        }

        void DebrisTick(float dt)
        {
            if(chips==null||chips.Count==0)return;
            chipsDraw??=new Batch();hazeDraw??=new Batch();
            for(int j=chips.Count-1;j>=0;j--)
            {
                var q=chips[j];
                if((q.age+=dt)>=q.life)
                {
                    chips[j]=chips[chips.Count-1];chips.RemoveAt(chips.Count-1);
                    continue;
                }
                if(q.crush>0f)q.crush+=dt;
                chips[j]=q;
                if(q.kind==DebrisType.Powder||q.kind==DebrisType.Dust)
                {
                    float u=q.age/q.life;
                    var cloud=Vector3.Lerp(q.start,q.end,1f-(1f-u)*(1f-u));
                    var span=q.size*(.4f+1.27f*u);
                    var ink=q.tint;
                    ink.a=q.size.z*(.33f+.67f*Smooth(0,.084f,u))*(1f-Smooth(.12f,1f,u));
                    int v=hazeDraw.Push(cloud,span,ink,Vector2.zero);
                    hazeDraw.Push(cloud,span,ink,Vector2.up);
                    hazeDraw.Push(cloud,span,ink,Vector2.one);
                    hazeDraw.Push(cloud,span,ink,Vector2.right);
                    hazeDraw.QuadIds(v,v+1,v+2,v+3);
                    continue;
                }
                float travel=Min(q.age,q.flight),u1=travel/q.flight,coast=1f-u1;
                float bounce=q.age<q.flight?0f:Max(0f,1f-(q.age-q.flight)/.218f);
                var center=Vector3.Lerp(q.start,q.end,u1);
                var d=q.size*Smooth(0,q.crush>0?.21f:.7f,q.life-q.age);
                if(q.crush>0f)
                {
                    float squash=Smooth(0,.16f,q.crush);
                    center+=q.slide*squash;
                    d.y*=1f-.93f*squash;
                    bounce=0;
                }
                center.y=q.start.y+q.lift*travel-4.905f*travel*travel+d.y*.76f*u1+.29f*bounce*(1-bounce);
                var rot=Quaternion.Euler(q.roll+coast*q.spin*.319f,q.turn*Rad2Deg+q.spin*travel*.42f,coast*q.spin+bounce*9);
                var x=rot*Vector3.right*d.x;var y=rot*Vector3.up*d.y;var z=rot*Vector3.forward*d.z;
                if(q.kind==DebrisType.Ice && q.size.x>.076f)
                {
                    IceBlock(q,center,x,y,z);
                    continue;
                }
                if(q.kind==DebrisType.Thatch)
                {
                    // Five overlapping torn bundles around a bent centre rib.
                    float cut=Sin(q.spin*.73f)*.2f;
                    var shaft=center-.14f*x+.35f*y;
                    for(int i=0;i<5;i++)
                    {
                        float f=i*.4f-.8f;
                        float slope=Sin(q.spin*(i+3))*.22f;
                        var baseEdge=shaft+z*f-y*(f*f*.64f);
                        var left=baseEdge-x*(.72f+cut+slope)-y*(.52f+Abs(f)*.38f)+z*slope;
                        var right=baseEdge+x*(.91f-cut-slope)-y*(.34f+Abs(f)*.84f)-z*slope;
                        var w=z*.24f;
                        var tint=Tint(q.tint,.77f+(i%3)*.125f);
                        chipsDraw.Quad(left-w*.56f,left+w*.42f,baseEdge+w,baseEdge-w,tint);
                        chipsDraw.Quad(baseEdge-w,baseEdge+w,right+w*.52f,right-w*.66f,tint);
                        chipsDraw.Tri(right+w*.51f,right+x*(.18f+slope*.54f)+w*.25f,right-w*.64f,tint);
                        chipsDraw.Quad(right-w*.63f,right+w*.49f,left+w*.4f,left-w*.56f,Tint(tint,.83f));
                    }
                    chipsDraw.Rail(shaft-z-y*.47f,shaft+z-y*.47f,.012f*d.x/.2f,.019f*d.x/.2f,Tint(q.tint,.59f));
                    continue;
                }
                if(q.kind==DebrisType.Berry||q.kind==DebrisType.Ice||q.kind==DebrisType.Granite)
                {
                    // Uneven bevels and sloping broken faces. Keep the
                    // underside low so fragments rest on their footprint.
                    var first=center+x-y*.58f;
                    var prev=first;
                    var tip=center+x*(.26f*Sin(q.turn*3f))+y*(.95f+.35f*Cos(q.spin))+z*(.41f*Sin(q.spin));
                    var baseTip=center-y*.89f;
                    for(int i=1;i<=5;i++)
                    {
                        float a1=i*1.256637f;
                        var rim=i==5?first:center+x*(Cos(a1)*(.87f+.13f*Sin(q.turn*i)))+
                            z*(Sin(a1)*(.86f+.23f*Sin(q.spin*i)))-y*(.31f+.46f*Cos(q.spin*i));
                        chipsDraw.Tri(prev,tip,rim,Tint(q.tint,.86f+.13f*Cos(i*3.1f)));
                        chipsDraw.Tri(prev,rim,baseTip,Tint(q.tint,.59f));
                        prev=rim;
                    }
                    continue;
                }
                if(q.kind==DebrisType.Leaves)
                {
                    var mid=center+.51f*y;
                    chipsDraw.Tri(center-x,mid+z,center+x,Tint(q.tint,.9f));
                    chipsDraw.Tri(center-x,center+x,mid-z,q.tint);
                    chipsDraw.Tri(center+x,mid+z,center-x,Tint(q.tint,.64f));
                    chipsDraw.Tri(center+x,center-x,mid-z,Tint(q.tint,.76f));
                    continue;
                }
                // Uneven fractured ends, one long edge and a bevel.
                float shear=.24f*Sin(q.turn*4.76f);
                var a=center-x-z-y;var b=center+x*(.68f+shear)-z-y;var d0=center+x+z*.55f-y;var e=center-x*(.64f-shear)+z-y;
                var m=a+1.68f*y+.21f*x;var l=b+1.52f*y;var g=d0+1.95f*y-.173f*x;var h=e+1.14f*y-.18f*z;
                Color side=Tint(q.tint,.77f);
                chipsDraw.Quad(a,m,l,b,side);chipsDraw.Quad(b,l,g,d0,q.tint);
                chipsDraw.Quad(d0,g,h,e,side);chipsDraw.Quad(e,h,m,a,q.tint);
                chipsDraw.Quad(m,h,g,l,q.tint);chipsDraw.Quad(a,b,d0,e,side);
            }
            if(!hazeMat && hazeDraw.v.Count>0)
            {
                hazeMat=Own(new Material(vapour){name="Settling powder"});
                hazeMat.SetTexture("_Drift",noise);
            }
            UpdateChips(chipsDraw,ref chipMesh,trim,"Broken panels",false);
            UpdateChips(hazeDraw,ref hazeMesh,hazeMat,"Scattered powder",true);
        }

        void UpdateChips(Batch b,ref Mesh m,Material mat,string label,bool veil)
        {
            if(m)m.Clear();
            if(b.v.Count==0)return;
            if(!m)
            {
                m=Flush(b,label,mat,!veil,true).GetComponent<MeshFilter>().sharedMesh;
                m.MarkDynamic();
            }
            else
            {
                m.SetVertices(b.v);m.SetNormals(b.n);m.SetColors(b.c);m.SetUVs(0,b.uv);
                m.SetTriangles(b.indices,0,true);b.Clear();
            }
            if(veil){var box=m.bounds;box.Expand(8f);m.bounds=box;}
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Rand=System.Random;
namespace OpenZ
{
    // One static pass. Original scene objects keep their meshes, transforms and simulation state.
    public static class DesertRockV2
    {
        public static void Apply()
        {
            if (GameObject.Find("V2_RiparianScrub")) return;
            var shader=Resources.Load<Shader>("DesertRockV2");
            if (!shader || !shader.isSupported) throw new System.InvalidOperationException("Missing sandstone shader");
            var root=OzDesertStyle.Add(new GameObject("V2_RiparianScrub"));
            var site=new Scatter(root.transform);
            var variants=new Dictionary<Material,Material>();
            var flora=new Dictionary<(Material,bool,bool),Material>();
            int palms=0,cacti=0;
            var grain=OzDesertStyle.Own(Grain());
            int slots=0;
            foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(!OzDesertStyle.InScene(r)) continue;
                var a=r.sharedMaterials;
                bool changed=false;
                bool palm=false,cactus=false;
                for(var tr=r.transform;tr;tr=tr.parent){
                    string obj=tr.name;
                    palm|=obj.IndexOf("palm",System.StringComparison.OrdinalIgnoreCase)>=0;
                    cactus|=obj.IndexOf("cact",System.StringComparison.OrdinalIgnoreCase)>=0;
                    if(cactus||palm)break;
                }
                for(int i=0;i<a.Length;i++)
                {
                    var src=a[i]; if(!src) continue;
                    string id=src.name;
                    if((palm||cactus||id.StartsWith("M_DV2_Palm")||id.IndexOf("grass",System.StringComparison.OrdinalIgnoreCase)>=0||id.IndexOf("weed",System.StringComparison.OrdinalIgnoreCase)>=0||id.IndexOf("fern",System.StringComparison.OrdinalIgnoreCase)>=0) && src.HasProperty("_BaseColor")){
                        bool palmSlot = palm || id.StartsWith("M_DV2_Palm");
                        if(!flora.TryGetValue((src,cactus,palmSlot),out var z)){
                            z=new Material(src){name=id+" Dusk olive"};
                            // This atlas packs the fronds and bark separately. Leave the
                            // trunk, cut ends, coconuts and neighbouring desert plants alone.
                            if (palmSlot && id.StartsWith("M_DV2_Palm",System.StringComparison.Ordinal)
                                && z.HasProperty("_OzFrondsV2")) z.SetFloat("_OzFrondsV2",1f);
                            var tint = cactus ? new Color(.56f,.512f,.594f,1)
                                : palmSlot ? new Color(.515f,.468f,.563f,1) : new Color(.458f,.409f,.519f,1);
                            z.SetColor("_BaseColor",src.GetColor("_BaseColor")*tint);
                            if(z.HasProperty("_AmbientBoost"))z.SetFloat("_AmbientBoost",.78f);
                            flora[(src,cactus,palmSlot)]=OzDesertStyle.Own(z);
                        }
                        a[i]=z;changed=true;
                        if(cactus)cacti++;else palms++;
                        continue;
                    }
                    bool wall=id.StartsWith("M_CliffV3_Rock_L02") || id.StartsWith("M_CliffV3_Top_L02") || id.StartsWith("M_Cliff_Sandstone");
                    if(!wall && !id.StartsWith("M_RockZ_Desert"))continue;
                    if(!variants.TryGetValue(src,out var m))
                    {
                        m=new Material(src){shader=shader,name=id};
                        m.SetTexture("_StoneGrain",grain);
                        m.SetFloat("_SoftFill",.21f);m.SetFloat("_AmbientBoost",1.14f);
                        m.SetColor("_RimColor",new Color(.052f,.041f,.029f));
                        var tint=m.GetColor("_BaseColor");
                        m.SetColor("_BaseColor",tint*new Color(.935f,1.016f,1.08f,1));
                        m.SetColor("_RimColor",new Color(.052f,.041f,.029f));
                        variants[src]=OzDesertStyle.Own(m);
                    }
                    a[i]=m;changed=true;slots++;
                    if(wall && r.enabled && r.gameObject.activeInHierarchy && !r.name.StartsWith("OUT3_"))site.Shelves(r,i);
                }
                if(changed) OzDesertStyle.Slots(r,a);
            }
            site.Banks();
            site.Pillars();
            site.Bake();
            if (ZGame.I && ZGame.I.level!="L01")
                root.AddComponent<DesertBridgeV2>().Install(grain);
            Debug.Log($"[DesertRockV2] palm {palms} cactus {cacti} slots {slots}, shelves {site.upper}, shoreline {site.bank}, foot {site.foot}, vertices {site.verts}, batches {site.cells.Count}");
        }

        static float Hash(int x,int y,int period)
        {
            unchecked{
                uint h=(uint)((x&(period-1))*17389+(y&(period-1))*39301+1099);
                h ^= h>>16; h*=0x7feb352d; h ^= h>>15; h*=0x846ca68b; h^=h>>16;
                return (h&65535)/65535f;
            }
        }
        static float Noise(float u,float v,int n)
        {
            u*=n; v*=n; int x=Mathf.FloorToInt(u),y=Mathf.FloorToInt(v);
            float a=u-x,b=v-y;
            a*=a*(3-2*a);b*=b*(3-2*b);
            return Mathf.Lerp(Mathf.Lerp(Hash(x,y,n),Hash(x+1,y,n),a),Mathf.Lerp(Hash(x,y+1,n),Hash(x+1,y+1,n),a),b);
        }
        static Texture2D Grain()
        {
            const int size=256;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name="Jointed strata",filterMode=FilterMode.Trilinear,anisoLevel=4};
            var px=new Color32[size*size];
            for(int j=0;j<size;j++)
            for(int i=0;i<size;i++)
            {
                float u=i/(float)size,v=j/(float)size;
                float coarse=Noise(u,v,8)*.62f+Noise(u,v,16)*.26f+Noise(u,v,32)*.12f;
                float grit=Hash(i,j,size)*.46f+Noise(u,v,64)*.54f;
                float x=u*8+coarse*.51f+grit*.08f,y=v*8+Noise(v,u,16)*.35f;
                int a=(int)x,b=(int)y;
                float d=10,e=10;
                for(int k=b-1;k<=b+1;k++)for(int l=a-1;l<=a+1;l++)
                {
                    float dx=l+.12f+.76f*Hash(l,k,8)-x,dy=k+.12f+.76f*Hash(k+3,l,8)-y;
                    float dist=dx*dx+dy*dy;
                    if(dist<d){e=d; d=dist;} else if(dist<e)e=dist;
                }
                float fracture=Mathf.Clamp01(1-(e-d)*15)*Mathf.Clamp01((Noise(v,u,8)-.25f)*2.8f);
                px[j*size+i]=new Color(coarse,grit,fracture,Mathf.Clamp01((.27f-grit)*6));
            }
            tex.SetPixels32(px);tex.Apply(true,true);return tex;
        }

        sealed class Batch
        {
            readonly List<Vector3> pos=new List<Vector3>(),norm=new List<Vector3>();
            readonly List<Color32> col=new List<Color32>();
            readonly List<int> idx=new List<int>();
            readonly List<Vector4> rootWeight=new List<Vector4>();
            public bool skip;
            public int tuft;
            Vector3 foot;
            public void Anchor(int id, Vector3 origin) { tuft=id; foot=origin; }
            // The shader needs the position of the supporting surface, even
            // when the tips are swaying, to share its camera visibility.
            Vector4 Bend(Vector3 p) => new Vector4(tuft,p.y-foot.y,foot.x,foot.z);
            public void Face(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc,bool back=false)
            {
                if (skip) return;
                int i=pos.Count;
                rootWeight.Add(Bend(a));rootWeight.Add(Bend(b));rootWeight.Add(Bend(c));
                var n=Vector3.Cross(b-a,c-a).normalized;
                pos.Add(a);pos.Add(b);pos.Add(c);
                norm.Add(n);norm.Add(n);norm.Add(n);
                col.Add(ca);col.Add(cb);col.Add(cc);
                idx.Add(i);idx.Add(i+1);idx.Add(i+2);
                if(back){idx.Add(i+2);idx.Add(i+1);idx.Add(i);}
            }
            public int Make(Transform root,Material mat)
            {
                if (pos.Count==0) return 0;
                var go=new GameObject("Brush");go.transform.SetParent(root,false);
                var mesh=new Mesh{name="V2 alluvium"};
                if(pos.Count>65534)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(pos);mesh.SetNormals(norm);mesh.SetColors(col);mesh.SetTriangles(idx,0);
                mesh.SetUVs(1,rootWeight);
                mesh.RecalculateBounds();
                var bounds=mesh.bounds; bounds.Expand(1.7f); mesh.bounds=bounds;
                mesh.UploadMeshData(true);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
                r.shadowCastingMode=ShadowCastingMode.TwoSided;
                return pos.Count;
            }
        }
        sealed class Scatter
        {
            readonly Transform root;
            readonly Rand rng=new Rand(19933);
            readonly Batch gap=new Batch { skip=true };
            readonly DesertBrushV2 movement;
            readonly Collider ground;
            public Dictionary<Vector2Int,Batch> cells=new Dictionary<Vector2Int,Batch>();
            public int bank,upper,foot,verts;
            readonly Vector3 up=Vector3.up;
            public Scatter(Transform root)
            {
                this.root=root;
                movement=root.gameObject.AddComponent<DesertBrushV2>();
                var o=GameObject.Find("COL_Terrain");ground=o?o.GetComponent<Collider>():null;
            }
            float R(float a=0,float b=1)=>a+(b-a)*(float)rng.NextDouble();
            Vector3 Direction(float t)=>new Vector3(Mathf.Cos(t),0,Mathf.Sin(t));
            Vector3 Out()=>Direction(R(0,6.283185f));
            Batch At(Vector3 p)
            {
                var k=new Vector2Int(Mathf.FloorToInt(p.x/32),Mathf.FloorToInt(p.z/32));
                if(!cells.TryGetValue(k,out Batch b))cells[k]=b=new Batch();
                return b;
            }
            public void Bake()
            {
                var m=movement.Seal();
                foreach(var b in cells.Values)verts+=b.Make(root,m);
            }
            // Irregular five-sided crowns with shaded stems, broken by clusters of leaves.
            void Crown(Batch b,Vector3 p,float w,float h,Color c)
            {
                if (b.tuft==0) b.Anchor(0,p);
                var low=p-up*h*.74f; var apex=p+up*h+Out()*w*.24f;
                float a=R(0,6.28f);
                var head=p+Direction(a)*w;
                var last=head;
                for(int i=1;i<=5;i++)
                {
                    Vector3 next=i==5?head:p+Direction(a+1.256637f*i)*w*R(.74f,1.15f)+up*h*R(-.2f,.19f);
                    var shade=c*R(.67f,.94f);
                    b.Face(last,apex,next,shade,c*1.14f,shade);
                    b.Face(next,low,last,shade,c*.35f,shade);
                    last=next;
                }
            }
            void Leaf(Batch b,Vector3 p,Vector3 dir,float w,Color c)
            {
                var cross=Vector3.Cross(up,dir).normalized*w;
                var m=p+dir*.44f+up*w*.68f;
                var l=m-cross;var r=m+cross;
                b.Face(p,l,r,c*.40f,c*.88f,c*.76f,true);
                b.Face(l,p+dir,r,c*.88f,c*1.23f,c*.76f,true);
            }

            void Plant(Vector3 p,float s,bool wet,bool reeds=false)
            {
                // Preserve the deterministic scatter stream for all the other
                // decorations. Omitted clusters do not upload any geometry.
                float seed=Hash(Mathf.FloorToInt(p.x*97),Mathf.FloorToInt(p.z*103),32768);
                float grove=Mathf.PerlinNoise(p.x*.174f+5.23f,p.z*.174f+9.87f);
                bool omit=wet && (grove<.33f || seed<.12f || (grove<.404f && seed<.66f));
                if(wet) s=Mathf.Min(reeds ? 1.06f : 1.19f, s*(reeds ? .55f : .63f)*(.92f+.13f*grove));
                var b=omit ? gap : At(p);
                if(wet) p=Surface(p);
                if(!omit) b.Anchor(movement.Register(p,s,wet,reeds),p);
                Color c=Color.Lerp(new Color(.265f,.323f,.136f),new Color(.549f,.569f,.224f),R())*R(.76f,1.14f);
                if(!wet)c=Color.Lerp(c,new Color(.45f,.40f,.25f),R(.25f,.76f));
                else c=Color.Lerp(c,new Color(.51f,.47f,.285f),.16f+.15f*seed);
                var wood=new Color(.37f,.26f,.13f);
                var heel=p-up*.068f;
                if(!reeds)
                {
                    int arms=rng.Next(5,9);
                    var tilt=Out()*R(.01f,.19f)*s;
                    Crown(b,p+up*s*.24f,s*.329f,s*.277f,c*.74f);
                    for(int i=0;i<arms;i++)
                    {
                        var dir=Out();
                        float breadth=R(.21f,.66f);
                        var t=heel+tilt+(dir*breadth+up*(R(.46f,.92f)-breadth*.34f))*s;
                        Leaf(b,heel,(t-heel)*1.06f,s*.054f,wood);
                        var dye=c*R(.69f,1.16f);
                        float radius=R(.129f,.239f)*s;
                        Crown(b,t,radius,radius*R(.77f,1.4f),dye);
                        for(int l=0;l<5;l++)
                        {
                            var d=Out();
                            var basePt=t+d*radius*.36f;
                            Leaf(b,basePt,(d*R(.56f,1.20f)+up*R(.45f,1.44f))*radius,radius*R(.091f,.213f),dye*R(.91f,1.27f));
                        }
                    }
                }
                int blades=reeds?28:24;
                for(int i=0;i<blades;i++)
                {
                    var d=Out();var start=heel+d*R(0,.15f)*s;
                    float h=R(.35f,1.08f);
                    var top=(d*(reeds?R(.15f,.64f):R(.5f,.92f))+up*(reeds?h:h*.54f))*s;
                    Leaf(b,start,top,s*R(.014f,.039f),Color.Lerp(c,new Color(.78f,.62f,.34f),R(0,.74f)));
                    if((reeds && i%5==0)||(!reeds && i%13==0))
                    {
                        var stem=(up*R(.8f,1.29f)+d*R(.06f,.34f))*s;
                        Leaf(b,start,stem,s*.015f,wood);
                        Crown(b,start+stem*.97f,.025f*s,.102f*s,wood*1.23f);
                    }
                }
                b.Anchor(0,Vector3.zero); // Stone and rubble vertices stay rigid.
            }
            bool Seat(float x,float z,out Vector3 p)
            {
                p=Vector3.zero;
                if(!ground || !ground.Raycast(new Ray(new Vector3(x,140,z),Vector3.down),out var hit,260))return false;
                p=hit.point;return hit.normal.y>.65f && (!ZGame.I || ZGame.I.GroundYBase(x,z)<p.y+.16f);
            }
            // The bank selection runs on the original map. Anchor the plant and
            // any loose gravel to the drawn beach on the coarser L02 collision mesh.
            static Vector3 Surface(Vector3 p)
            {
                if (ZGame.I && ZGame.I.level=="L02" && TrackMarks.I && TrackMarks.I.Surface!=null &&
                    TrackMarks.I.Surface.RenderY(p.x,p.z,out float y)) p.y=y;
                return p;
            }
            void Stones(Vector3 p,float radius)
            {
                for(int i=0;i<6;i++)
                {
                    var a=p+Out()*R(.19f,radius);
                    if(!Seat(a.x,a.z,out var q) || Mathf.Abs(q.y-p.y)>.41f)continue;
                    float w=R(.079f,.295f);
                    Crown(At(q),Surface(q),w,w*R(.36f,.94f),new Color(.62f,.42f,.29f)*R(.74f,1.14f));
                }
            }
            public void Banks()
            {
                OzWaterSurface.Ensure();
                if(!ground || !OzWaterSurface.Has)return;
                float size=OzWaterSurface.Cell;
                for(int j=0;j<OzWaterSurface.Height;j+=2)
                for(int i=0;i<OzWaterSurface.Width;i+=2)
                {
                    float x=OzWaterSurface.X0+(i+R(0,2))*size,z=OzWaterSurface.Z0+(j+R(0,2))*size;
                    if(!OzWaterSurface.At(x,z,out float y))continue;
                    if(!Seat(x,z,out var p))continue;
                    float depth=y-p.y;
                    if(depth>.16f || depth<-.48f)continue;
                    float patch=Mathf.PerlinNoise(x*.21f+11,z*.21f+20);
                    if(R()>.28f+.91f*patch)continue;
                    bool reed=depth>-.026f || (depth>-.18f && patch<.49f && R()<.47f);
                    if(!reed)
                    {
                        bool near=false;
                        for(int k=0;k<6;k++)
                        {
                            var q=p+Direction(k*1.047198f)*1.52f;
                            if(OzWaterSurface.At(q.x,q.z,out float waterY) && Seat(q.x,q.z,out var s) && s.y<waterY-.035f){near=true;break;}
                        }
                        if(!near)continue;
                    }
                    float scale=R(.67f,1.48f)*(.82f+patch*.9f)*1.08f;
                    Plant(p,scale,true,reed);bank++;
                    if(!reed && R()<.53f)Stones(p,1.38f);
                    if(patch>.345f)
                    {
                        var a=p+Out()*R(.37f,1.34f);
                        if(Seat(a.x,a.z,out var q) && q.y>=y-.046f && q.y<y+.5f)
                        { Plant(q,scale*R(.48f,.78f),true,q.y<y+.05f);bank++; }
                    }
                }
            }
            public void Shelves(MeshRenderer r,int slot)
            {
                var f=r.GetComponent<MeshFilter>();Mesh m=f?f.sharedMesh:null;
                if(!m || !m.isReadable || slot>=m.subMeshCount)return;
                var verts=m.vertices; var tris=m.GetTriangles(slot);var world=r.localToWorldMatrix;
                for(int i=0;i+2<tris.Length;i+=3)
                {
                    var a=world.MultiplyPoint3x4(verts[tris[i]]);
                    var b=world.MultiplyPoint3x4(verts[tris[i+1]]);
                    var c=world.MultiplyPoint3x4(verts[tris[i+2]]);
                    var n=Vector3.Cross(b-a,c-a);
                    if(n.y<=0 || n.y<n.magnitude*.77f)continue;
                    float samples=n.y*.057f;
                    int count=Mathf.Min(12,Mathf.FloorToInt(samples+R()));
                    for(int k=0;k<count;k++)
                    {
                        var p=Vector3.Lerp(a,Vector3.Lerp(b,c,R()),Mathf.Sqrt(R()));
                        if(p.y<.85f || Mathf.PerlinNoise(.18f*p.x,.18f*p.z)<.43f)continue;
                        Plant(p,R(.41f,1.36f),false);upper++;
                        for(int l=0;l<7;l++)
                        {
                            var q=Vector3.Lerp(p,Vector3.Lerp(a,Vector3.Lerp(b,c,R()),Mathf.Sqrt(R())),R(.05f,.52f));
                            float w=R(.045f,.18f);
                            Crown(At(q),q,w,w*R(.4f,.9f),new Color(.67f,.42f,.26f)*R(.66f,1.09f));
                        }
                    }
                }
            }
            
                                                                                                      
                                                                                                 
            void Erode(MeshRenderer rr,Vector3 centre)
            {
                MeshFilter f=rr.GetComponent<MeshFilter>();
                if(!f || !f.sharedMesh || !f.sharedMesh.isReadable)return;
                Mesh shape=Object.Instantiate(f.sharedMesh);
                shape.name="Sandstone cap";
                var v=shape.vertices;
                var w=rr.localToWorldMatrix;var inv=rr.worldToLocalMatrix;
                Bounds b=rr.bounds;
                float k=R(.79f,1.06f), shear=R(-.49f,.49f), run=R(-.43f,.43f);
                float c=R(-.42f,.42f),j=R(-.47f,.47f),phase=R(-10,10);
                float seed=R(5,34);
                for(int i=0;i<v.Length;i++)
                {
                    Vector3 a=w.MultiplyPoint3x4(v[i]);
                    float dx=a.x-b.center.x,dz=a.z-b.center.z;
                    float h=Mathf.InverseLerp(b.min.y,b.max.y,a.y);
                    float erosion=Mathf.SmoothStep(0,1,h);
                    float strata=Mathf.Sin(a.y*2.35f+phase)*.058f;
                    float line=Mathf.PerlinNoise(a.y*1.6f+phase,seed);
                    float cleft=Mathf.Clamp01((dx*run-dz*shear+.14f)*2.1f)*Mathf.SmoothStep(0f,1f,Mathf.Clamp01((h-.31f)*1.61f));
                    float grit=Mathf.PerlinNoise(a.x*.72f+seed,a.z*.78f+a.y*.26f)-.5f;
                    float sc=1.093f-.208f*erosion+strata+grit*.327f-.181f*cleft+.156f*(line-.5f);
                    a.x+=dx*(sc-1)+c*erosion;
                    a.z+=dz*(sc-1)+j*erosion;
                    a.y+=(shear*dx+run*dz+.56f*grit-.28f*cleft+(k-1)*b.size.y)*erosion;
                    v[i]=inv.MultiplyPoint3x4(a);
                }
                shape.vertices=v;shape.RecalculateBounds();shape.RecalculateNormals();
                if (shape.uv.Length==v.Length)shape.RecalculateTangents();
                shape.UploadMeshData(true);OzDesertStyle.MeshSwap(f,shape);
                var basePoint=new Vector3(b.center.x,b.min.y,b.center.z);
                for(int j2=0;j2<7;j2++)
                {
                    var q=basePoint+Out()*R(1.4f,2.24f);
                    if(!Seat(q.x,q.z,out var pos)||Mathf.Abs(pos.y-b.min.y)>.9f)continue;
                    float r=R(.12f,.46f);
                    Crown(At(pos),pos,r,r*R(.43f,1.24f),new Color(.72f,.42f,.245f)*R(.62f,1.16f));
                }
            }
            public void Pillars()
            {
                var rocks=Object.FindObjectsByType<RockPillar>(FindObjectsSortMode.None);
                System.Array.Sort(rocks,(r,t)=>{var a=r.transform.position; var b=t.transform.position;return a.x==b.x?a.z.CompareTo(b.z):a.x.CompareTo(b.x);});
                foreach(var rock in rocks)
                {
                    var p=rock.transform.position;
                    if(rock.pillar){
                        var wall=rock.pillar.GetComponentInChildren<MeshRenderer>();
                        if(wall){
                                                        Erode(wall,p);
                            
                        }
                    }
                    for(int i=0;i<3;i++)
                    {
                        var q=p+Out()*R(1.37f,2.13f);
                        bool free=true;
                        foreach(var other in rocks)
                        {
                            var delta=other.transform.position-q;delta.y=0;
                            if(delta.sqrMagnitude<1.17f){free=false;break;}
                        }
                        if(!free || !Seat(q.x,q.z,out var a) || Mathf.Abs(a.y-p.y)>.71f)continue;
                        if(OzWaterSurface.At(a.x,a.z,out float y) && y>a.y)continue;
                        Stones(a,1.06f);
                        if(R()<.90f){Plant(a,R(.76f,1.63f),false);foot++;}
                        break;
                    }
                }
            }
        }
    }
}

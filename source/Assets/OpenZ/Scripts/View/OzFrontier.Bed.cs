using UnityEngine;
using OpenZ.Sim;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        internal const float Sea=-.20f;
        internal static bool SeaHere(string world)=>Added(world)&&Active&&Active.level==world;
        // Join each side to the next along their shared diagonal. Peaks can
        // stand a full map width away in either direction. A rectangular
        // strip leaves their feet silhouetted against the sky at a corner.
        static readonly float[] shelfDepth={0,4,8,13,19,26,34,43,53,64,76,89,103,119,138,158,184,218,272,348,488,736};
        // Built after the mountain meshes have been fitted to the sightlines.
        // Match snow skirts to their placed feet, without adding shadow passes.
        readonly System.Collections.Generic.List<Vector4> iceFeet=new System.Collections.Generic.List<Vector4>(22);
        void WinterShelf()
        {
            var strip=new Batch();
            Apron(strip,P(0,0,0),Vector3.right,Vector3.forward,W);
            Apron(strip,P(W,0,0),Vector3.back,Vector3.right,H);
            Apron(strip,P(W,0,-H),Vector3.left,Vector3.back,W);
            Apron(strip,P(0,0,-H),Vector3.forward,Vector3.left,H);
            Flush(strip,"Shelf beyond perimeter",trim,false);
            iceFeet.Clear();
        }
        float Lee(float x,float z)
        {
            float drift=0;
            for(int i=0;i<iceFeet.Count;i++)
            {
                var a=iceFeet[i];
                float u=x-a.x, v=z-a.y;
                float r=(u*u+.74f*v*v+.35f*u*v)*a.z;
                if(r<1f)drift=Max(drift,(1-r)*(1-r)*a.w);
            }
            return drift;
        }
        void Apron(Batch strip,Vector3 start,Vector3 along,Vector3 outside,float length)
        {
            float Height(float x,float z)
            {
                float dx=Max(0,Max(-x,x-W)), dz=Max(0,Max(z,-H-z));
                float r=Max(dx,dz);
                float low=N(x*.017f,z*.019f);
                float dune=N(.037f*x+.025f*z,.028f*z-.021f*x);
                float wash=Smooth(4f,29f,r);
                // Keep the entire apron below the playable horizon. An ice
                // shelf runs into overlapping windblown banks at the feet.
                float ridge=1-Abs(2*N(.0092f*x,.0118f*z)-1);
                float crags=Smooth(29,114,r)*(1.23f+3.46f*low+5.23f*ridge*ridge+2.78f*dune);
                float drifts=Lerp(-1.18f,-.89f+low*1.93f+dune*1.15f,wash);
                // Small windward crests, then broader bands of compressed snow.
                float crest=1-Abs(2*N(.037f*x+.014f*z,.023f*z-.006f*x)-1);
                float tail=Smooth(15,54,r)*(crest*crest*(1.71f+2.86f*low)-1.12f);
                // A scoured hollow under the rock toe exposes the slope without increasing its silhouette.
                float lee=Lee(x,z);
                float skirt=Smooth(25,63,r)*lee*(.35f+.5f*dune);
                float hollow=Smooth(21,51,r)*(1-Smooth(76,114,r))*Lerp(1.0f,2.4f,Clamp01(lee));
                return Max(-1.18f,drifts+crags*.79f+tail+skirt-hollow)+Smooth(121,264,r)*(4.2f+8.8f*ridge*low)-Smooth(260,670,r)*11;
            }
            int across=Max(31,CeilToInt(length/4.18f));
            var snow=C(0xdce9f3);var shade=C(0x9eb7d5);
            for(int j=0;j<shelfDepth.Length;j++)
            {
                var r=shelfDepth[j];
                for(int i=0;i<=across;i++)
                {
                    float d=i==across?length+r:(length+2*r)*i/across-r;
                    var point=start+outside*r+along*d;
                    float x=point.x,z=point.z;
                    point.y=Height(x,z);
                    var n=new Vector3(Height(x-1,z)-Height(x+1,z),2f,Height(x,z-1)-Height(x,z+1)).normalized;
                    float wind=N(x*.045f+z*.016f,z*.084f-x*.024f);
                    float grit=N(x*.087f,z*.081f);
                    Color tone=Color.Lerp(shade,snow,Clamp01(.34f+.64f*wind+.22f*grit-.67f*Abs(n.z)));
                    float drift=Lee(x-3.1f,z+4.24f);
                    float gust=N(x*.034f+z*.051f,z*.13f-.047f*x);
                    float rime=Smooth(.24f,.735f,gust)*Smooth(12,55,r);
                    float shelter=Clamp01(drift*(.791f+.36f*wind)+.13f*rime);
                    tone=Color.Lerp(tone,C(0x617f9d),shelter*.815f);
                    int v=strip.Push(point,n,tone,Vector2.zero);
                    if(j!=0 && i!=0)strip.QuadIds(v-across-2,v-1,v,v-across-1);
                }
            }
        }
        Collider oldGround;
        float Field(float x,float z,int k=0)
        {
            float u=Clamp(x*4-.5f,0,W*4-1.001f),v=Clamp(-z*4-.5f,0,H*4-1.001f);
            int i=(int)u,j=(int)v,b=4*(j*W*4+i)+k,c=b+16*W;
            float a=Lerp(depth[b],depth[b+4],u-i);
            float d=Lerp(depth[c],depth[c+4],u-i);
            return (Lerp(a,d,v-j)/127.5f-1)*(k==3?10:k==1?7:9);
        }
        internal bool Shallows(float x,float z,float margin)
        {
            if(depth==null || wall || x<0 || x>=W || z>0 || z<=-H)return false;
            float edge=Field(x,z);
            if(edge>1.25f)return false;
            return Skin(x,z,edge)<Sea-margin;
        }

        internal float DistanceToWater(float x,float z)=>Field(x,z);
        internal bool Peninsula(float x,float z)=>Dry(x,z,.65f)&&Field(x,z,3)>4&&!ReserveSpan(x,z,4.6f);

        bool Road(float x,float z)=>map.ClassAt(FloorToInt(x*.5f),FloorToInt(-z*.5f))==ZClass.Road;
        // Sample the painted service spur, including the space between the
        // tracks. Reuse the expanded source only while vegetation is built.
        bool Drive(float x,float z,float edge)
        {
            if(drive==null)return false;
            int w=W*8,h=H*8;
            int px=FloorToInt(x*8),py=FloorToInt(-z*8);
            int r=CeilToInt(edge*8),step=Max(1,r/3);
            int x0=Max(0,px-r),x1=Min(w-1,px+r);
            for(int j=Max(0,py-r);j<=Min(h-1,py+r);j+=step)
            for(int i=x0;i<=x1;i+=step)
            {
                int k=(i+j*w)*4;
                if(drive[k] > 107 || drive[k+2] > 51 || drive[k+3] > 78)return true;
            }
            return false;
        }
        bool Dry(float x,float z,float margin=.6f)=>x>margin&&x<W-margin&&z<-margin&&z>margin-H&&
            Field(x,z)>margin&&Field(x,z,2)>margin&&Field(x,z,3)>margin&&!Road(x,z)&&(!winter || !Drive(x,z,Min(1.13f,margin)));
        float Skin(float x,float z,float edge)
        {
            float swell=port?0:(N(x*.43f,z*.43f)-.5f)*.075f+(N(x*.099f,z*.099f)-.5f)*.09f;
            float broken=(N(x*.56f+42,z*.62f)-.5f)*.49f+(N(x*1.52f,z*1.49f+2.7f)-.5f)*.15f;
            float signed=edge+(port?0:broken*(winter?.64f:.81f));
            if(port)return .001f-.96f*Smooth(.43f,-.5f,signed);
            float depression=Smooth(.87f,-.94f,signed);
            float crest=Smooth(.03f,1.3f,signed)*Smooth(4.8f,1.1f,signed);
            float top=Road(x,z)?.001f:Clamp(swell,-.043f,.064f)+crest*(winter?.134f:.058f);
            return top-(.28f+.24f*Smooth(.12f,-.59f,signed))*depression-.61f*Smooth(-.30f,-2.61f,signed);
        }
        float Height(float x,float z)
        {
            if(wall&&oldGround)
                return oldGround.Raycast(new Ray(P(x,48,z),Vector3.down),out var hit,97f)?hit.point.y:0;
            return Skin(x,z,Field(x,z));
        }
        Vector3 At(float x,float z,float inset=0)=>P(x,Height(x,z)-inset,z);
        void BuildBed()
        {
            // The same mesh provides contact and picking, including shallow bar,
            // deeper channel and snow lip. The liquid surface itself has no collider.
            const int res=2; int  nx=res*W+1,nz=res*H+1;
            var grid=new float[nx*nz];
            for(int j=0;j<nz;++j)for(int i=0;i<nx;++i)
            {
                float x=(float)i/res,z=(float)-j/res;
                grid[j*nx+i]=Skin(x,z,Field(x,z));
            }
            var m=new Batch();
            m.v.Capacity=m.n.Capacity=m.c.Capacity=m.uv.Capacity=nx*nz;
            m.indices.Capacity=(nx-1)*(nz-1)*6;
            for(int j=0;j<nz;++j)for(int i=0;i<nx;++i)
            {
                int p=j*nx+i;
                Vector3 n=P(grid[i==0?p:p-1]-grid[i==nx-1?p:p+1],2f/res,grid[j==nz-1?p:p+nx]-grid[j==0?p:p-nx]).normalized;
                m.Push(P((float)i/res,grid[p],(float)-j/res),n,Color.white,new Vector2((float)i/(nx-1),(float)j/(nz-1)));
                if(i==0||j==0)continue;
                int a=p-nx-1;
                if(((j+i)&1)==0)m.QuadIds(a,a+1,p,p-1);else m.QuadIds(p-1,a,a+1,p);
            }
            GameObject terrain=Flush(m,"TER_Ground_"+level,ground,false,true);
            var col=transform.Find("COL_Terrain").GetComponent<MeshCollider>();
            col.transform.localPosition=Vector3.zero;col.transform.localScale=Vector3.one;
            col.sharedMesh=terrain.GetComponent<MeshFilter>().sharedMesh;
            // Minimise water overdraw on dry missions.
            int step=4;
            for(int z=0;z<H;z+=step)for(int x=0;x<W;x+=step)
            {
                int u=Min(x+step,W),v=Min(z+step,H);
                if(Field((float)(u+x)/2,-(v+z)*.5f)>3.96f)continue;
                m.Quad(P(x,Sea,-z),P(u,Sea,-z),P(u,Sea,-v),P(x,Sea,-v),Color.white);
            }
            if(tropical)
            {
                // Fade the last row of real river cells into a shallow apron.
                // Its top cuts the water naturally at a winding bank.
                var catchment=new Batch();
                for(int s=0;s<4;s++)
                {
                    Vector3 a=s==0?P(0,0,0):s==1?P(W,0,0):s==2?P(W,0,-H):P(0,0,-H);
                    Vector3 u=Axis(-s*PI*.5f),outward=Axis((1-s)*PI*.5f);
                    float length=s%2==0?W:H;
                    var outer=a+outward*16;
                    m.Quad(a+Up(Sea),outer+Up(Sea),outer+u*length+Up(Sea),a+u*length+Up(Sea),Color.white);
                    FillBank(catchment,a,u,outward,length);
                }
                FlushScenery(catchment,"Riparian toe",id==14 || id==15 ? ground : cliff,false);
            }
            if(port)
            {
                const float y=-1.52f;
                // Continuous offshore water above the legacy skirt. The old
                // shelf cut diagonally though this plane at the port corners.
                m.Quad(P(-2120,y,-2120),P(-2120,y,2120),P(2120,y,2120),P(2120,y,-2120),Color.white);
            }
            Flush(m,"WAT_Tide_"+level,tide,false);
        }

        // Every wall is backed by the exact impassable cells, except for the
        // four-tile lanes under bridges. Large scenery only grows on the outer side.
        void MakeBanks()
        {
            ridgeHeight=new float[map.width*map.height];
            var b=new Batch();var detail=new Batch();
            for(int y=0;y<map.height;y++)
            for(int x=0;x<map.width;x++)
            {
                if(map.ClassAt(x,y)!=ZClass.Impassable)continue;
                float px=2*x+1,pz=-2*y-1;
                if(Field(px,pz,1)>=0)continue;
                float within=Min(Min(px,W-px),Min(-pz,H+pz));
                float a=N(px*.065f,pz*.065f);
                if(port){QuayRemnant(b,detail,px,pz,within,a);continue;}
                float lift=within>13f?(tropical?1.7f:1.04f):Lerp(6.7f,1.7f,Smooth(1f,13,within));
                float mouth=Max(.5f,lift*(.49f+a*.91f)+R(.09f,1.04f));
                if(within<13f)mouth=Min(mouth,2.37f+1.32f*a+.037f*within);
                // Ice Run's five crossings are roads with fixed shoulders. Keep
                // the dark ice below the curb. The tall bank snow is for cliffs.
                bool rail=id==9 && RailIn(x,y)!=Vector3.zero;
                if(rail)mouth=-.322f+.064f*a;
                ridgeHeight[x+y*map.width]=rail?0:mouth;
                float baseWidth=rail?.48f:1f;
                Pillar(b,P(px,-.84f,pz),mouth+.84f,R(1.34f,1.64f)*baseWidth,R(1.24f,1.56f)*baseWidth,R(0,tau),Tint(C(winter?0x96948f:0x9a8b6a),R(.65f,1.12f)),winter);
                if(R()<.65f)
                {
                    Vector3 q=P(px,-.23f,pz)+Axis(R()*tau)*R(.61f,1.20f);
                    Boulder(detail,rail?Vector3.Lerp(P(px,-.23f,pz),q,.55f)-Up(.19f):q,
                        R(.24f,.84f)*baseWidth,R(.25f,.76f)*baseWidth,C(winter?0x767778:0x736047));
                }
            }
            FlushScenery(b,"Wet escarpments",port?trim:cliff);
            FlushScenery(detail,"Stone cushions",cliff,false);
            var verdure=new Batch();var rootlets=new Batch();
            if(tropical)canopySites.Clear();
            void Side(Vector3 p,Vector3 along,Vector3 outside,float length)
            {
                for(float s=-6;s<length+7;)
                {
                    float spread=R(2.6f,6.8f),gap=s+R(.3f,1.2f);
                    var center=p+along*gap;
                    float a=N(center.x*.030f,center.z*.030f);
                    // The root sector already supplies the playable cliff. The large
                    // polygon caps behind it must never cantilever back onto the stream.
                    float margin=R(-.66f,1.48f);
                    var q=center+outside*(tropical?spread*1.52f+.97f+margin:spread+margin)-Up(2.66f);
                    float high=tropical?5.8f+12*a:4.7f+12.6f*a;
                    float preserve=0;
                    if(tropical && (id==13||Abs(along.x)>.5f))
                    {
                        // This bank lies between the camera and the temple. Drop
                        // it to the stair landing instead of crossing the gate.
                        float target=length*(Abs(along.x)>.5f?.58f:.28f);
                        float span=id==13?26:19;
                        preserve=Smooth(span+12,span,Abs(gap-target));
                        high=Lerp(high,Min(high,5.63f+1.53f*a),preserve);
                    }
                    if(!port)
                    {
                        high=lookout.Limit(q,spread*1.29f,high);
                        Pillar(b,q,high,spread*1.2f,spread*1.29f,R(-.3f,.3f),Tint(C(winter?0x978777:0x726249),R(.68f,1.15f)),winter);
                        if(tropical)
                        {
                            uint saved=seed;
                            var crown=q+Up(high-.24f);
                            canopySites.Add(new Vector4(q.x,crown.y,q.z,spread*1.03f));
                            // Hanging ferns follow the actual upper ledge, while darker buttresses
                            // step down toward the water and mask the sharp silhouette from above.
                            for(int l=-2;l<3;l++)
                            {
                                float side=l*.32f*spread;
                                var face=crown+along*side-outside*spread*(1.053f-.092f*Abs(l));
                                float reach=spread*R(.25f,.40f);
                                if(l%2==0)
                                {
                                    var basePoint=q+along*side-outside*spread*.859f;
                                    Pillar(b,basePoint,high*R(.48f,.924f),reach*1.31f,reach,R(0,tau),C(0x706243),false);
                                }
                                Spray(verdure,face,R(1.37f,2.1f),10,C(0x8fb348),C(0x233d14));
                                Root(rootlets,face-outside*.38f,-outside,along,R(.27f,.71f)*high);
                            }
                            seed=saved;
                        }
                        for(int k=0;k<2;k++)
                        {
                            var q2=q+outside*R(4,21)+along*R(-4,4);
                            float rise=R(.92f,1.68f)*high;
                    if(winter && !wall)
                    {
                        q2+=outside*6.4f;
                        // The rear rank has an extra six metres of setback.
                        // Ground and cap each ledge once against its own radius.
                        float safe=lookout.Fit(q2,2.1f*spread,45f);
                        rise=Min(.9f*safe,rise*1.55f);
                    }
                    else rise=lookout.Limit(q2,spread*1.6f,rise);
                            if(tropical)
                            {
                                rise=Lerp(rise,Min(rise,6.11f),preserve);
                                canopySites.Add(new Vector4(q2.x,q2.y+rise-.3f,q2.z,spread*1.4f));
                            }
                            Pillar(b,q2,rise,spread*1.6f,spread*1.58f,R(0,tau),C(winter?0x7f6f65:0x665d46),winter,
                                tropical && rise>7f?verdure:null,rootlets,-outside);
                        }
                    }
                    s+=spread*1.07f;
                }
            }
            Side(P(0,0,0),Vector3.right,Vector3.forward,W);
            Side(P(W,0,0),Vector3.back,Vector3.right,H);
            Side(P(W,0,-H),Vector3.left,Vector3.back,W);
            Side(P(0,0,-H),Vector3.forward,Vector3.left,H);
            FlushScenery(b,"Outer faces",cliff);
            if(tropical){FlushScenery(verdure,"Canopy ferns",leaf,false);FlushScenery(rootlets,"Hanging strangler roots",trim,false);}
        }

        void Pillar(Batch b,Vector3 p,float height,float r,float s,float angle,Color tint,bool snow,
                    Batch crownLeaves=null,Batch crownRoots=null,Vector3 toward=default)
        {
            int m=r<2?6:8;
            var x=Axis(angle)*r;var z=Axis(angle+PI*.5f)*s;
            var top=p+Axis(angle)*R(-.1f,.1f)*r+Up(height);
            float slope=R(.02f,.10f);
            float shift=R(.25f,.75f);
            var a=p;var q=p;var d=p;var u=p;
            Vector3 a0=p,q0=p,d0=p,u0=p;
            for(int j=0;j<=m;j++)
            {
                var oldA=a;var oldQ=q;var oldD=d;var oldU=u;
                if(j<m)
                {
                    float t=(j+shift)*tau/m;
                    var dir=(x*Cos(t)+z*Sin(t))*R(.94f,1.10f);
                    a=p+dir*1.15f;
                    q=top+dir*.94f+Up(r*(Cos(t)*slope+R(-.056f,.06f)));
                    d=q+dir*.054f-Up(Min(.43f*height,r*R(.12f,.29f)));
                    u=q-dir*(snow?.024f:.06f)+Up((snow?.172f:.078f)*Min(1.8f,r));
                    if(j==0){a0=a;q0=q;d0=d;u0=u;continue;}
                }
                else{a=a0;q=q0;d=d0;u=u0;}
                if(OnWallSkirt(p))continue;
                b.Quad(oldA,oldD,d,a,Tint(tint,.45f),tint);
                b.Quad(oldD,oldQ,q,d,tint,Tint(tint,1.24f));
                Color lid=snow?C(0xe4f2ff):C(0x779341);
                b.Quad(oldQ,oldU,u,q,snow?C(0x80b9ca):C(0x657947),lid);
                b.Tri(top+Up((snow?.225f:.09f)*Min(r,1.8f)),u,oldU,lid);
                if(crownLeaves!=null)
                {
                    // In oblique views distant trunks can meet the sloped
                    // shoulder rather than the top of the hill. Dress the actual
                    // edge vertices, independent of the approximate site radius.
                    Vector3 middle=(oldD+d)*.5f;
                    Vector3 front=middle-top;front.y=0f;
                    if(Vector3.Dot(front.normalized,toward)>.41f)
                    {
                        uint state=seed;
                        float reach=Min(3.71f,r*.49f);
                        for(int k=0;k<2;k++)
                        {
                            float t=k==0?.23f:.72f;
                            var edge=Vector3.Lerp(oldD,d,t);
                            var upper=Vector3.Lerp(oldQ,q,t);
                            var shelf=Vector3.Lerp(edge,upper,R(.06f,.61f));
                            Spray(crownLeaves,shelf,reach*R(.79f,1.28f),7,C(0x739547),C(0x19311a));
                            if(k==0||r>7f)
                            {
                                var vec=front.normalized;
                                float length=R(2.44f,6.53f);
                                var end=edge+vec*.42f-Up(length);
                                crownRoots.Rail(upper-vec*.75f,edge+vec*.27f,.232f,.25f,C(0x433425));
                                crownRoots.Rail(edge+vec*.27f,end,.122f,.15f,C(0x402e1e));
                                Spray(crownLeaves,Vector3.Lerp(edge,end,.39f),reach*.83f,6,C(0x687d34),C(0x1d3215));
                            }
                        }
                        seed=state;
                    }
                }
            }
        }
        void Boulder(Batch b,Vector3 p,float r,float h,Color c)
        {
            float a=R(0,tau),scale=R(.53f,.91f),shear=R(-.52f,.52f);
            var x=Axis(a)*r;var z=Axis(a+PI*.5f)*r*scale;
            var top=p+x*shear*.52f+Up(h);
            Vector3 l=p,lt=p,f=p,ft=p;
            for(int k=0;k<=6;k++)
            {
                float t=tau*k/6f;
                var dir=(Cos(t)*x+Sin(t)*z)*R(.81f,1.11f);
                var a1=p+dir-Up(.15f*h);var a2=top+dir*R(.52f,.84f)+Up(h*R(-.22f,-.036f));
                if(OnWallSkirt(p))continue;
                if(k==0){f=l=a1;ft=lt=a2;continue;}
                if(k==6){a1=f;a2=ft;}
                b.Quad(l,lt,a2,a1,Tint(c,.49f),c);
                b.Tri(top,a2,lt,Tint(c,1.05f));
                l=a1;lt=a2;
            }
        }
    }
}

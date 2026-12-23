using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        readonly System.Collections.Generic.List<Vector4> canopySites=new System.Collections.Generic.List<Vector4>();
        float TerraceHeight(Vector3 p)
        {
            float floor=-1.38f;
            foreach(var q in canopySites)
            {
                float dx=q.x-p.x,dz=q.z-p.z;
                if(dx*dx+dz*dz<q.w*q.w)floor=Max(floor,q.y-.48f);
            }
            return floor;
        }
        // A single continuous surface across all four corners. The grid
        // follows the original map axes, then coarsens beyond the tree line.
        // Gameplay terrain, picking and the riparian strip stay separate.
        const int GroveStep=4, GroveReach=180;
        static readonly float[] GroveTail={188,196,204,212,220,232,244,256,272,288,308,328,352,380,412,448,496,560,640,736,880,1080};

        float GroveDistance(float x,float z)=>Max(Max(-x,x-W),Max(z,-H-z));

        // Positive outside the masonry. Keep the entire processional approach
        // clear, including the two additional side temples on Hot N Steamy.
        float RuinClearance(float x,float z)
        {
            bool temple=id==13;
            float span=temple?25.5f:18.56f;
            float back=temple?58f:73f;
            float north=Max(Abs(x-W*.58f)-span,z-back);
            float south=Max(Abs(x-W*.42f)-span,-H-z-back);
            float along=z>=0?north:z<=-H?south:1000;
            if(temple && x>=W)along=Min(along,Max(Abs(z+H*.28f)-span,x-W-back));
            if(temple && x<=0)along=Min(along,Max(Abs(z+H*.72f)-span,-x-back));
            return along;
        }

        float GroveHeight(float x,float z)
        {
            float d=GroveDistance(x,z);
            if(d<=0)return -1.18f;
            float a=x+.33f*z+id*57,b=z-.23f*x;
            float roll=N(a*.019f,b*.017f);
            float detail=N(.046f*b+.024f*a,.041f*a);
            float floor=Lerp(-1.18f,-1.21f+2.32f*roll+.68f*detail,Smooth(4,29,d));
            float rise=Smooth(15,53,d)*Smooth(-2,16,RuinClearance(x,z));
            if(rise<=0)return floor;
            float spine=1-Abs(2*N(a*.013f+roll*.37f,b*.024f)-1);
            float ridge=Smooth(.24f,.84f,N(.0087f*a+.42f*detail,.011f*b));
            float massif=Smooth(62,217,d)*(4+38*ridge*ridge+12*spine*ridge);
            float high=rise*(1.1f+7.6f*roll*roll+4.8f*spine*spine+2.7f*detail+massif);
            float slope=lookout.Limit(P(x,0,z),3,high);
            return floor+slope*(1-Smooth(310,780,d))-Smooth(412,940,d)*16;
        }

        void DistantGrove()
        {
            uint state=seed;
            Seed(9721+id);
            var land=new Batch();
            int margin=GroveReach/GroveStep+GroveTail.Length;
            int nx=W/GroveStep+2*margin+1,nz=H/GroveStep+2*margin+1;
            float Coordinate(int k,int size)
            {
                int a=(k-margin)*GroveStep;
                if(a< -GroveReach)return -GroveTail[(-a-GroveReach)/GroveStep-1];
                if(a>size+GroveReach)return size+GroveTail[(a-size-GroveReach)/GroveStep-1];
                return a;
            }
            land.v.Capacity=land.n.Capacity=land.c.Capacity=land.uv.Capacity=nx*nz;
            land.indices.Capacity=6*(nx-1)*(nz-1);
            for(int j=0;j<nz;j++)
            for(int i=0;i<nx;i++)
            {
                float x=Coordinate(i,W),z=-Coordinate(j,H);
                var p=P(x,GroveHeight(x,z),z);
                float cool=N(.026f*x,.04f*z);
                var tint=Color.Lerp(C(0x67503a),C(0x324629),cool);
                int v=land.Push(p,Vector3.up,tint,new Vector2(-4,1));
                if(i==0||j==0 || (x>0&&x<=W&&z<0&&z>=-H))continue;
                int a=v-nx-1;
                land.QuadIds(a,a+1,v,v-1);
            }
            // Share the normals at corners too. Use the actual spacing on
            // the coarse, distant ridges instead of extrapolating the slope.
            for(int j=0;j<nz;j++)
            for(int i=0;i<nx;i++)
            {
                int v=j*nx+i;
                Vector3 u=land.v[i+1<nx?v+1:v]-land.v[i>0?v-1:v];
                Vector3 down=land.v[j+1<nz?v+nx:v]-land.v[j>0?v-nx:v];
                land.n[v]=Vector3.Cross(u,down).normalized;
            }

            // Barycentric height on the two drawn triangles, including
            // their diagonal. Never sample procedural noise for a root seat.
            float Soil(float x,float z)
            {
                float u=x/GroveStep+margin,v=-z/GroveStep+margin;
                int i=(int)u,j=(int)v,k=j*nx+i;
                u-=i;v-=j;
                float a=land.v[k].y,b=land.v[k+nx+1].y;
                return u>v?a*(1-u)+b*v+land.v[k+1].y*(u-v)
                          :a*(1-v)+b*u+land.v[k+nx].y*(v-u);
            }
            void Shade(Vector3 p,float radius)
            {
                int x=RoundToInt(p.x/GroveStep)+margin,z=RoundToInt(-p.z/GroveStep)+margin;
                int span=CeilToInt(radius/GroveStep);
                for(int j=z-span;j<=z+span;j++)
                for(int i=x-span;i<=x+span;i++)
                {
                    int k=j*nx+i;
                    var q=land.v[k]-p;
                    float a=Clamp01(1-(q.x*q.x+q.z*q.z)/(radius*radius));
                    land.uv[k]=new Vector2(-4,Min(land.uv[k].y,1-.58f*a*a));
                }
            }
            var trunks=new System.Collections.Generic.List<Vector3>(512);
            bool Open(Vector3 p,float gap)
            {
                foreach(var q in trunks)
                {
                    float x=q.x-p.x,z=q.z-p.z;
                    if(x*x+z*z<gap*gap)return false;
                }
                return true;
            }
            void Plant(Vector3 p,string species,float size)
            {
                float d=GroveDistance(p.x,p.z);
                if(d<34 || d>162 || !Open(p,3.8f))return;
                var extent=kit[species].bounds.extents;
                float reach=Sqrt(extent.x*extent.x+extent.z*extent.z)/(2*extent.y)+Heel(species).magnitude;
                float radius=size*reach;
                if(RuinClearance(p.x,p.z)<radius+1)return;
                float h=Soil(p.x,p.z);
                // Include the hillside itself in the camera allowance. Shrink
                // the whole model around the root, never just the trunk.
                size=Min(size,lookout.Fit(p,radius,h+size)-h);
                if(size<4.2f)return;
                float lo=h,ring=.085f*size;
                for(int n=0;n<8;n++)
                {
                    var v=p+Axis(n*tau/8)*ring;
                    lo=Min(lo,Soil(v.x,v.z));
                }
                if(h-lo>size*.14f)return;
                float yaw=R(0,360);
                var heel=Quaternion.Euler(0,yaw,0)*(size*Heel(species));
                var foot=p-heel+Up(lo-.075f*size);
                Model(species,foot,size,yaw,false,true);
                Shade(p,Max(5.4f,size*.61f));
                trunks.Add(p);
            }
            void Outcrop(Vector3 center)
            {
                float angle=R(0,tau),size=R(4.4f,9.8f);
                for(int j=0;j<3;j++)
                {
                    var p=center+Axis(angle)*(size*j*.42f)+Axis(angle+PI*.5f)*R(-1,1);
                    float d=GroveDistance(p.x,p.z);
                    if(d<32 || d>160 || RuinClearance(p.x,p.z)<6 || !Open(p,3.5f))continue;
                    float h=Soil(p.x,p.z);
                    float w=size*(1-.23f*j),height=w*kit["moss"].bounds.size.y/kit["moss"].bounds.size.x;
                    float safe=lookout.Fit(p,w*.75f,h+height)-h;
                    w*=Clamp01(safe/height);
                    if(w<2.1f)continue;
                    Model("moss",p+Up(h-.17f*w),w,angle*Rad2Deg+R(-31,31),false);
                    Shade(p,w*.68f);
                    trunks.Add(p);
                }
            }
            // Offset each thicket separately. Denser crowns on low shoulders
            // open into isolated trees and broken stone as the land recedes.
            for(float z=148;z> -H-159;z-=25)
            for(float x=-148;x<W+159;x+=25)
            {
                var p=P(x+R(-12,12),0,z+R(-12,12));
                float d=GroveDistance(p.x,p.z);
                if(d<26||d>157)continue;
                float pocket=N(.037f*p.x+id,.026f*p.z);
                float fade=Smooth(69,159,d+34*(pocket-.5f));
                if(R()<.25f+.45f*(1-pocket))Outcrop(p+Axis(R(0,tau))*R(6,14));
                if(R()>.63f+.54f*pocket-.74f*fade)continue;
                int count=RoundToInt(R(3,6)+2*pocket-3*fade);
                float phase=R(0,tau);
                for(int n=0;n<count;n++)
                {
                    var q=p+Axis(phase+n*2.40f)*(n==0?0:R(4.4f,13.7f));
                    float draw=R();
                    string tree=draw<.29f?"banyan":draw<.62f?"canopy":draw<.82f?"drape":"kapok";
                    Plant(q,tree,n==0?R(14.5f,21.8f):R(8.7f,17.4f));
                }
            }
            // Break up the broad, bare upper shelves between the existing
            // trunks. Their caps are recorded just below the actual stone.
            foreach(var site in canopySites)
            {
                if(site.w<4.2f||site.y<.3f||GroveDistance(site.x,site.z)<14||R()>.66f)continue;
                var p=P(site.x,0,site.z);
                if(RuinClearance(p.x,p.z)<4)continue;
                float bearing=R(0,tau);
                for(int k=0;k<3;k++)
                {
                    int n=k==2?-1:k;
                    var q=p+Axis(bearing)*(n*site.w*.30f);
                    if(!Open(q,1.8f))continue;
                    string key=n==0?"moss":n<0?"bush":"fern";
                    var size=kit[key].bounds.size;
                    float w=Min(site.w*.64f,R(2.1f,4.6f));
                    float h=site.y;
                    float y=w*size.y/Max(size.x,size.z);
                    w*=Clamp01((lookout.Fit(q,.76f*w,h+y)-h)/y);
                    if(w<1.53f)continue;
                    Model(key,q+Up(h),w,R(0,360),false);
                    trunks.Add(q);
                }
            }
            // This low-resolution surface extends past the camera's far clip.
            // Subdividing the tail into 54 m cells would make hundreds of draws.
            Flush(land,"Jungle foothills",cliff,false);
            seed=state;
        }

        void Greenbelt()
        {
            Seed(83);
            bool temple=id==13,rain=id==15;
            var tendrils=new Batch();var growth=new Batch();var veins=new Batch();
            var wood=new Batch();var lights=new Batch();var stonework=new Batch();
            // The broad tree forms are confined to the no-go side of the escarpment.
            // Behind them the drowned temple and the ruins of the residential ridge
            // are visible in oblique cameras, not in the route to a flag.
            for(int k=0;k<4;k++)
            {
                var north=Axis((1-k)*PI*.5f);
                var along=Axis(-k*PI*.5f);
                var start=k==0?Vector3.zero:k==1?P(W,0,0):k==2?P(W,0,-H):P(0,0,-H);
                float len=k%2==0?W:H;
                float ruinAt=len*(k%2==0?.58f:.28f);
                var podium=start+along*ruinAt+north*(temple?32.4f:54.3f);
                if(k%2==0||temple)
                {
                    float longSide=temple?46:32;
                    var basePos=podium+Up(6.57f);
                    Terrace(stonework,growth,basePos,along,north,longSide*.514f,-4f);
                    Processional(stonework,growth,basePos,along,north,longSide*.514f);
                    Model(k==0?"temple":"damaged",basePos-Up(.19f),longSide*(temple?1f:.745f),90*k+R(-2.2f,2.2f),true);
                    for(int j=0;j<4;j++)
                    {
                        var p=podium+along*((j-1.5f)*longSide*.32f)-north*(temple?24.3f:26.4f);
                        var gate=p+Up(R(5.96f,6.72f));float extent=R(5.58f,7.77f);
                        Terrace(stonework,growth,gate,along,north,extent*.555f,-2.14f);
                        Model((j%2)==0?"gate":"idol",gate,extent,90*k+R(-5,5));
                    }
                }
                for(float s=-9;s<len+9;s+=R(2.57f,5.67f))
                {
                    bool shade=(k%2==1&&!temple)||Abs(s-ruinAt)>(temple?25.5f:18.56f);
                    Vector3 rim=start+along*s;
                    for(int f=0;f<3;f++)
                    {
                        if(!shade)continue;
                        var p=rim+along*R(-2.01f,1.93f)+north*(f*13.9f+R(1.7f,8));
                        string species=f==0?R()<.48f?"drape":"kapok":R()<.5f?(f==2?"banyan":"kapok"):"canopy";
                        // Root the closest trees on the same formation the camera sees.
                        float floor=TerraceHeight(p);
                        float size=R(14.1f,22.3f)+f*R(3.88f,7.47f);
                        float crown=Max(12,size-Max(0,floor)*.36f);
                        if(f==0)
                        {
                            p+=north*1.84f;
                            floor=TerraceHeight(p);
                        }
                        // Plant the distant stems against the visual cliff, whose rim
                        // can slope several metres below the ideal terrace surface.
                        float settle=f>0 && floor>.01f?Min(2.4f,crown*.096f):0f;
                        float bearing=R(0,360);
                        var foot=p+Up(floor-(f==0?1.95f:settle));
                    // Keep the buttress and hanging roots planted with their own
                    // crown. A reduced height here must also reach GroveFoot.
                    crown=Max(3.2f,lookout.Fit(foot,.65f*(crown+settle),crown+settle)-settle);
                        Model(species,foot,crown+settle,bearing,f==0,true);
                        if(f==0)Buttress(wood,growth,p+Up(floor),crown,north,along);
                        else if(floor>.01f)GroveFoot(veins,wood,growth,species,foot,bearing,crown+settle,north,along);
                    }
                    if(R()<.51f)
                    {
                        var p=rim+along*R(-2,2)-north*R(1.37f,3.8f);
                        float surface=Lip(p.x,p.z);
                        if(Field(p.x,p.z,1)<-.48f&&surface>1.83f&&Quiet(p,2.74f))
                        {
                            Model(R()<.69f?"fan":"clump",P(Floor(p.x*.5f)*2+1,surface-.66f,-1-Floor(-p.z*.5f)*2),R(3.85f,6.2f),R(0,360));
                        }
                    }
                }
            }

            DistantGrove();

            // Dark wet grooves in the sheer rock, buttress roots, stone doorways
            // reclaimed by the canopy and colonies of bioluminescent brackets.
            int dressed=0;
            for(int y=1;y<map.height-1;y++)
            for(int x=1;x<map.width-1;x++)
            {
                float px=2*x+1,pz=-2*y-1;
                if(Field(px,pz,1)>=-.42f)continue;
                float within=Min(Min(px,W-px),Min(-pz,H+pz));
                float h=Lip(px,pz);
                if(h<=0)continue;
                Vector3 p=P(px,h,pz);
                bool face=false;
                for(int s=0;s<4;s++)
                {
                    Vector3 dir=Axis(s*PI*.5f);
                    Vector3 step=p+2*dir;
                    if(Field(step.x,step.z,1)<-.2f)continue;
                    face=true;
                    if(R()<.76f)
                    {
                        float phase=R(-.82f,.83f);
                        Vector3 side=Vector3.Cross(Vector3.up,dir);
                        var origin=p+side*phase;
                        for(int i=0;i<4;i++)
                        {
                            var q=origin+side*R(-.55f,.55f)+dir*R(1.27f,1.49f)-Up(.19f);
                            Root(tendrils,q,dir,side,Max(.73f,h-.28f));
                        }
                    }
                    if(rain && N(px*.136f,pz*.10f)>.367f && R()<.59f)
                        Brackets(growth,lights,p+dir*1.25f-Up(h*R(.23f,.58f)),dir);
                }
                if(!face || ReserveSpan(px,pz,2.5f)||!Quiet(p,2.58f))continue;
                for(int s=0;s<4;s++)
                {
                    var q=p+Axis(R(0,tau))*R(.15f,.82f)-Up(.086f);
                    Spray(growth,q,R(.51f,1.05f),9,C(rain?0x5ca268:0x9ec049),C(0x364b1a));
                }
                bool focal=within>4.5f && Field(px,pz,3)>5.7f && ClearNear(p,12f);
                if(focal&&R()<.50f&&dressed<24)
                {
                    float dim=Min(Lerp(3.73f,6.37f,N(px*.099f,pz*.097f)),within*.58f);
                    var draw=R();
                    Totem(stonework,growth,p,dim,draw<.25f?"idol":draw<.56f?"broken":temple?"arch":"swamp");
                    dressed++;
                }
                else if(R()<.22f)
                    Model(R()<.28f?"banana":"bush",p-Up(.38f),R(1.8f,3.15f),R(0,360));
            }

            // Grow in drifts instead of evenly spaced singles. Inward clipping keeps
            // the patch clear of gates and the entire gameplay road surface.
            int palms=0,shrubs=0;
            for(int j=0;j<W*H/2;j++)
            {
                float x=R(1.1f,W-1.1f),z=R(1-H,-1.1f);
                float shore=Field(x,z);
                if(Field(x,z,3)<1.12f||Field(x,z,2)<.18f||Road(x,z)||ReserveSpan(x,z,1.46f))continue;
                float patch=N(x*.17f,z*.17f)*.60f+N(x*.27f,z*.27f)*.40f;
                if(shore<-.48f)
                {
                    if(shore> -2.86f&&patch>.48f&&R()<.29f)
                    {
                        var p=P(x,Sea+R(.012f,.026f),z);
                        Model(R()<.60f?"liliesA":"liliesB",p,R(.66f,1.47f),R(0,360),false);
                        if(R()<.17f)Bloom(growth,p,.3f,C(rain?0x76b7bd:0xffe6d5));
                    }
                    continue;
                }
                float cover=Field(x,z,2);
                bool bank=shore<1.83f,shade=cover<2.35f;
                if(patch<(shade?.30f:bank?.27f:.644f))continue;
                var origin=At(x,z,.045f);
                if(bank && R()<.21f)
                {
                    string reed=R()<.53f?"tuft":"rush";
                    Model(reed,origin,R(.635f,1.47f),R(0,360),false);
                }
                if(shade&&R()<.34f&&palms<86&&Quiet(origin,3.8f)&&ClearNear(origin,6.37f))
                {
                    float w=R(2.84f,4.53f);
                    Model(bank&&rain?"mangrove":R()<.5f?"banana":"fan",origin-Up(.12f),w,R(0,360));palms++;
                }
                if(patch<.38f)continue;
                float weight=Saturate((patch-.27f)*2.1f);
                if(R()<.28f&&shrubs<655&&Quiet(origin,1.45f))
                {
                    Model(R()<(shade?.45f:.24f)?"bush":"fern",origin,R(1.01f,2.50f)*(.77f+weight*.34f),R(0,360),shade);
                    shrubs++;
                }
                else
                {
                    Color tip=rain?C(0x77ae60):temple?C(0xadce3f):C(0x8caa48);
                    Spray(growth,origin,R(.24f,.88f),7,Tint(tip,R(.72f,1.14f)),C(0x2d441c));
                    if(R()<.086f)Bloom(growth,origin+Up(.31f),R(.15f,.31f),C(rain?0x3cd7a5:temple?0xff4625:0xf29235));
                }
                if(R()<.13f)
                {
                    if(cover<1.42f && R()<.47f)
                        Model("moss",origin,R(.5f,1.03f),R(0,360),false);
                    else Boulder(veins,origin,R(.079f,.34f),R(.071f,.30f),C(0x6a6b45));
                }
            }
            Gates((p,d,u)=>{
                if(id==14)
                {
                    Beacon(wood,lights,p,1.04f,false,true);
                    return;
                }
                Beacon(wood,lights,p,1.21f,false);
            });
            if(rain)
            {
                var hutPost=new Batch();var hutFlame=new Batch();
                foreach(var o in map.objects)
                {
                    if(o.kind!="map_item:hut")continue;
                    var a=At(o.x*2+2.42f,-2*o.y-2.27f);
                    if(Field(a.x,a.z)>.44f && !Road(a.x,a.z) && sites.TryGetValue((o.x,o.y,o.oid),out var hut))
                    {
                        BeginSite(hut);
                        Beacon(hutPost,hutFlame,a,1.24f,false);
                        Flush(hutPost,"Hut lantern post",trim);
                        Flush(hutFlame,"Hut lantern wick",lamp,false);
                        EndSite();
                    }
                }
            }
            WildMargin(veins,growth);
            SiltFans(veins,growth,tendrils);
            ReedsAndShallows(veins,growth);
            Spills(veins,tendrils,growth);
            Rookery(growth);
            Flush(stonework,"Temple steps and courses",trim);
            FlushScenery(wood,"Pitch pots",trim);
            FlushScenery(veins,"Creek stones",cliff,false);
            FlushScenery(tendrils,"Hanging roots",trim);
            FlushScenery(growth,"Heliconia",leaf,false);
            FlushScenery(lights,"Blue fungi and fire",lamp,false);
        }
        static float Saturate(float x)=>Clamp01(x);
        void Root(Batch b,Vector3 start,Vector3 dir,Vector3 side,float length)
        {
            float curve=R(-.37f,.37f),phase=R()*tau,w=R(.077f,.214f);
            var p=start-dir*.81f+Up(.06f);
            for(int j=0;j<=5;j++)
            {
                float t=j/5f;
                Vector3 q=start+side*(Sin(t*6f+phase)*.137f+curve*t)+dir*(.17f*t+t*t*t*t*.48f)-Up(length*t);
                b.Rail(p,q,w,w*.73f,Tint(C(0x60462f),R(.85f,1.16f)));
                w*=.88f;p=q;
            }
        }
        void Curtain(Batch b,Vector3 p,Vector3 r)
        {
            float angle=R(0,tau);
            var dir=Axis(angle);
            var side=Axis(angle+PI*.5f);
            for(int q=0;q<7;q++)
            {
                var point=p+side*R(-.64f,.64f)+dir*((r.x+r.z)*.454f)-Up(.095f);
                Root(b,point,dir,side,R(.47f,1.38f)*r.y);
                Spray(b,point-dir*.23f,R(.24f,.61f),9,C(0x8fbb38),C(0x34501b));
            }
        }
        void Brackets(Batch b,Batch light,Vector3 p,Vector3 dir)
        {
            var side=Vector3.Cross(dir,Vector3.up);
            int caps=2+(int)(R()*2);
            float start=R(-.32f,.11f);
            for(int j=0;j<caps;j++)
            {
                float extent=R(.37f,.89f);
                Vector3 a=p+Up(start+j*.31f)+side*R(-.69f,.69f)-dir*.39f;
                var prev=a;
                for(int k=0;k<=9;k++)
                {
                    float t=k*PI/9;
                    var q=a+(side*Cos(t)*.81f+dir*Sin(t)*1.34f)*extent+Up(R(-.04f,.04f));
                    if(k>0)
                    {
                        b.Tri(a,prev,q,C(0x5eb399));b.Tri(a,q,prev,C(0x557973));
                        var basePoint=a-Up(.24f*extent);
                            light.Tri(basePoint,q,prev,C(0x165542),C(0x239872),C(0x21775d));
                            light.Rail(prev,q,.037f,.034f,C(0x347967));
                    }
                    prev=q;
                }
            }
        }
        void Spray(Batch b,Vector3 p,float radius,int count,Color tip,Color bottom)
        {
            var phase=R()*tau;
            for(int k=0;k<count;k++)
            {
                float a=k*tau/count+phase+R(-.21f,.21f);
                var v=Axis(a)*radius;
                var side=Vector3.Cross(v,Vector3.up)*R(.067f,.165f);
                var mid=p+v*.45f+Up(radius*R(.31f,.75f));
                var x=p+v*R(.61f,1.01f)+Up(radius*R(.23f,.67f));
                var glint=Tint(tip,R(.68f,1.13f));
                if(OnWallSkirt(p))continue;
                b.Tri(p,mid-side,x,bottom,glint,tip);
                b.Tri(p,x,mid+side,bottom,tip,glint);
                b.Tri(p,x,mid-side,bottom,tip,glint);
                b.Tri(p,mid+side,x,bottom,glint,tip);
            }
        }
        void Bloom(Batch b,Vector3 p,float w,Color bright)
        {
            for(int j=0;j<6;j++)
            {
                var v=Axis(j*tau/6)*w;
                var side=Vector3.Cross(v,Vector3.up)*.38f;
                Vector3 outP=p+v+Up(R(.11f,.19f));
                b.Tri(p,outP+side,outP-side,C(0xb53816),bright,bright);
                b.Tri(p,outP-side,outP+side,C(0xb53816),bright,bright);
            }
        }
    }
}

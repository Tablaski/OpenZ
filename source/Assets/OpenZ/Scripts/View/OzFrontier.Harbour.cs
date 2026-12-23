using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        void QuayRemnant(Batch b,Batch slag,float x,float z,float inland,float area)
        {
            float h=inland<6?.9f+area*4.32f+R(-.26f,.8f):R(.45f,1.56f);
            var p=P(x,0,z);
            var c=Color.Lerp(C(0x443d37),C(0x635b51),area);
            b.Box(p+Up((h-1.6f)*.5f),2.00f,h+1.6f,2.01f,c);
            if(R()>.5f)
            {
                b.Box(p+Up(h-.015f),1.85f,.2f,1.89f,C(0x877967));
                if(R()<.25f)
                {
                    for(int i=0;i<5;i++)
                    {
                        var q=p+Up(h-.063f)+Axis(R()*tau)*.83f;
                        b.Rail(q,q+Up(R(.17f,.94f))+Axis(R()*tau)*.15f,.044f,.054f,C(0x503225));
                    }
                }
            }
            else Boulder(slag,p+Up(h-.13f),R(.51f,1.11f),R(.26f,.57f),C(0x81624c));
        }
        void Charred(string model,int tint)
        {
            var m=kit[model];var materials=(Material[])m.materials.Clone();
            for(int j=0;j<materials.Length;j++)
            {
                var old=materials[j];
                if(!old||!old.HasProperty("_BaseColor"))continue;
                var copy=Own(new Material(old){name=old.name+" L19 weathering"});
                copy.SetColor("_BaseColor",old.GetColor("_BaseColor")*C(tint));
                materials[j]=copy;
            }
            kit[model]=new Prop{name=m.name,mesh=m.mesh,rotation=m.rotation,factor=m.factor,
                offset=m.offset,bounds=m.bounds,materials=materials};
        }

        void Harbour()
        {
            Seed(37);
            // Isolate the ruined industrial district. L18 and the playable
            // factories continue to use their own original source materials.
            Charred("stumpA",0xb9a997);
            Charred("stumpB",0x8e8781);
            Charred("hall",0xb69b87);
            Charred("slab",0xaca8a7);
            var b=new Batch();var glows=new Batch();var worn=new Batch();
            // The neighboring quay may also carry a fire near the corner.
            // Wait for all four edges before placing the front row of cargo.
            var camps=new System.Collections.Generic.List<(Vector3 centre,float radius)>(32);
            var quays=new (Vector3 start,Vector3 along,Vector3 normal,float span,uint state)[4];
            for(int k=0;k<4;k++)
            {
                Vector3 n=Axis((1-k)*PI*.5f),u=Axis(-k*PI*.5f);
                Vector3 origin=k==0?Vector3.zero:k==1?P(W,0,0):k==2?P(W,0,-H):P(0,0,-H);
                float span=k%2==0?W:H;
                quays[k]=(origin,u,n,span,seed);
                Jetty(b,worn,origin,u,n,span,k);
                seed=quays[k].state;
                // A former freight line, with sections of the viaduct sheared away.
                // No windows or working machinery. Orange comes from fires at grade.
                for(float s=-5;s<span+5;s+=13.4f)
                {
                    Vector3 p=origin+u*s+n*5.36f;
                    float a=N(p.x*.052f,p.z*.046f);
                    if(a<.29f)continue;
                    float w=R();
                    // Set the arcade back past the rim, keeping the camp on
                    // the original quayside in front and room for sight lines.
                    var arch=p+n*20.8f;
                    Viaduct(b,worn,arch,u,n,w<.32f,w>.76f);
                    if(w>.60f)
                    {
                        var q=p-n*Lerp(1.71f,3.54f,a)+u*R(-2.7f,2.71f);
                        float size=.83f+.92f*Smooth(.38f,.76f,a);
                        camps.Add((q,size+.4f));
                        Camp(b,glows,q,size);
                        if(k%2==0 && w>.78f)
                            Plume(q+Up(1.35f),4.47f,3);
                    }
                    if(w<.18f)
                    {
                        var q=p-n*3.1f;
                        Model(w>.07f?"cargoA":"cargoB",q-Up(.21f),R(4.41f,6.11f),90*k+R(-15,15));
                    }
                    if(w>.57f&&w<.76f)Model("pipes",arch+Up(9.54f),R(5.1f,9.31f),k*90);
                }
                string lastShell=null;
                for(float s=-6;s<span+20;s+=R(11,21))
                {
                    var q=origin+u*s+n*R(17,26);
                    float sel=R();
                    string shell=sel<.29f?"stumpA":sel<.5f?"stumpB":sel<.72f?"hall":"slab";
                    if(shell==lastShell)shell=shell=="slab"?"hall":shell=="hall"?"stumpB":shell=="stumpB"?"stumpA":"slab";
                    lastShell=shell;
                    float drop=R(2.82f,5.21f),size=R(17,32),tilt=R(-9,9);
                    // The rear rank of half collapsed blocks still follows the wharf,
                    // but presents different faces along the sweep and never in pairs.
                    float corner=N(q.x*.159f+3.1f,q.z*.119f);
                    float spin=corner>.58f?180f:corner<.346f?90f:0f;
                    Model(shell,q-Up(drop+1.6f*(1-corner)),size*(.84f+.279f*corner),k*90+tilt+spin,false);
                    float h=R(15,57)*Lerp(.57f,1.29f,N(q.x*.026f,q.z*.031f));
                    Fracture(worn,q+n*R(32,59)+u*R(-7,7),u,n,h,R(9,18));
                }
                // Late light catches the bent top of the corrugated shed line. The long
                // run of roofless back walls under the viaduct hides the apron seam.
                uint state=seed;
                for(float s=-6;s<span+8;s+=R(11.9f,16.3f))
                {
                    var q=origin+u*s+n*R(12.1f,16.21f);
                    float height=R(2.4f,6.37f),width=R(5.11f,8.69f);
                    var charcoal=Tint(C(0x655a52),R(.46f,1.08f));
                    b.Box(q+Up(height*.5f-.24f),u*width,Up(height*.5f+.25f),n*1.53f,charcoal);
                    for(int e=-3;e<=3;e++)
                    {
                        var foot=q+u*(e*width*.311f)-n*1.61f;
                        b.Box(foot+Up(height*.52f),u*.14f,Up(.52f*height),n*.23f,C(0x453d37));
                        if(R()>.52f)
                        {
                            float lift=R(.67f,2.62f);
                            b.Box(foot+n*.26f+Up(height+lift*.5f-.09f),u*(width*.133f),Up(lift*.5f+.11f),n*.15f,C(0x464344));
                        }
                        else b.Rail(foot+Up(height),foot+Up(height+1.66f)+u*1.39f-n*.93f,.077f,.094f,C(0x59483c));
                    }
                    if(R()>.61f)Model(R()>.42f?"cargoA":"cargoB",q-n*3.47f-Up(.08f),R(5.62f,9.49f),k*90+R(-6f,6f));
                    if(R()>.68f)
                    {
                        float rise=R(14f,36f);
                        var a=q+n*20f-Up(2.5f);
                        rise=lookout.Works(a,2.38f,rise);
                        worn.Stack(a,rise,2.37f,1.19f,9,C(0x514139));
                        worn.Stack(a+Up(rise-.48f),.68f,1.36f,1.33f,9,C(0x746454));
                        worn.Stack(a+Up(rise+.22f),.02f,1.12f,1.12f,9,C(0x1e1e1e));
                    }
                }
                seed=state;
                var main=origin+u*span*.39f+n*14.8f;
                // Keep the abandoned dock at the scale of the quay. Scale a
                // sunken prop's depth with its hull, preserving the waterline.
                bool gantry=k%2==0;
                float length=gantry?24.8f:31.3f;
                Model(gantry?"crane":"wreck",main-Up(.24f),length,90*k+R(-11,11));
                Model("crash",main+u*41.42f,22.4f,90*k+R(-6,6));
                if(gantry)Model("barge",main-u*44.6f-Up(1.81f),30.9f,90*k+R(-8,8));
            }

            // Replay only the container row on its original independent seed.
            uint afterShore=seed;
            foreach(var quay in quays)
            {
                seed=quay.state;
                QuayCargo(b,worn,quay.start,quay.along,quay.normal,quay.span,camps);
            }
            seed=afterShore;

            // Follow every actual wet/dry edge. Do not repair a broken crossing
            // visually or draw a curb across an intact one.
            int posts=0;
            for(int j=1;j<map.height-1;j++)
            for(int i=1;i<map.width-1;i++)
            {
                float x=2*i+1,z=-2*j-1;
                if(Field(x,z)<.06f||Field(x,z,1)<0)continue;
                for(int k=0;k<4;k++)
                {
                    var down=Axis(k*PI*.5f);
                    if(Field(x+2*down.x,z+2*down.z)>-.49f)continue;
                    var tangent=Vector3.Cross(down,Vector3.up);
                    var p=P(x,.03f,z)+down*.91f;
                    if(UnderBridge(p,.44f))continue;
                    var tint=Tint(C(0x8e8070),R(.84f,1.13f));
                    b.Box(p-Up(.68f),tangent*1.001f,Up(.77f),down*.286f,tint);
                    b.Box(p+Up(.104f),tangent*.993f,Up(.051f),down*.32f,Tint(tint,1.26f));
                    var anchor=p+down*.27f;
                    b.Box(anchor-Up(.34f),tangent*.088f,Up(.52f),down*.125f,C(0x634737));
                    if((i+j)%3!=0)
                    {
                        Color stripe=C(0xb78b34);
                        b.Box(anchor-Up(.031f),tangent*.80f,Up(.082f),down*.052f,stripe);
                        b.Box(anchor+Up(.154f),tangent*.84f,Up(.008f),down*.081f,stripe);
                    }
                    else
                    {
                        var cleat=p+Up(.136f)-down*.056f;
                        b.Stack(cleat,.26f,.14f,.104f,8,C(0x423930));
                        b.Stack(cleat+Up(.23f),.074f,.167f,.162f,8,C(0xb38a2c));
                        if(R()>.53f)Rubber(b,p+down*.40f-Up(.073f),tangent,down);
                    }
                    if((x+z)%8==0 && ClearNear(p,12.41f)&& !Road(x,z) && !UnderBridge(p,4f) && Field(x,z,3)>1)
                    {
                        posts++;Beacon(b,glows,p-down*.53f,1.35f,true);
                        if(posts%3!=0)
                        {
                            float yaw=Atan2(tangent.z,tangent.x);
                            var a=p-tangent*R(.25f,.76f);
                            for(int t=0;t<3;t++)
                            {
                                var q=a+tangent*(t*.97f);
                                if(Field(q.x,q.z)>.65f||Field(q.x,q.z)<-.25f)break;
                                b.Rail(q,q+Up(.75f),.097f,.097f,C(0x8e622a));
                                if(t==0)continue;
                                b.Rail(q+Up(.65f),q+Up(.65f)-tangent*.97f,.067f,.065f,C(0xe4b137));
                            }
                        }
                    }
                }
            }

            Gates((p,d,u)=>{
                for(int i=-1;i<=1;i++)
                {
                    var q=p+d*.39f+u*(i*.51f);
                    b.Stack(q-Up(.5f),1.21f,.113f,.1f,6,C(0x3e3836));
                    b.Stack(q+Up(.4f),.21f,.117f,.113f,6,C(0xe3aa38));
                }
                Beacon(b,glows,p-u*.16f-d*.74f,1.67f,true);
            });
            for(int j=0;j<6000;j++)
            {
                var p=P(R(3,W-3),0,R(-H+3,-3));
                if(Field(p.x,p.z,2)>1.49f||!Dry(p.x,p.z,.124f)||Field(p.x,p.z,3)<1.12f)continue;
                float angle=R(0,tau);
                for(int v=0;v<6;v++)
                {
                    Vector3 u=Axis(angle+R(-.18f,.18f));
                    Vector3 q=p+Axis(R(0,tau))*R(.07f,.92f);
                    float a=R(.075f,.4f);
                    worn.Box(q+Up(a*.11f),u*a,Up(a*.29f),Vector3.Cross(u,Vector3.up)*(a*.49f),Tint(C(v%2==0?0x865036:0x89765a),R(.51f,1.16f)));
                }
            }
            Wreckage(b,worn,glows);
            FlushScenery(b,"Wharf concrete and moorings",trim);
            FlushScenery(worn,"Spalled courses",cliff,false);
            FlushScenery(glows,"Brazier embers",lamp,false);
        }
        bool UnderBridge(Vector3 p,float margin)
        {
            foreach(var o in map.objects)
            {
                if(!o.kind.StartsWith("building:bridge_",System.StringComparison.Ordinal))continue;
                bool across=o.kind=="building:bridge_horz";
                int span=10+2*o.extra_links;
                float dx=p.x-2*o.x,dz=-p.z-2*o.y;
                if(dx>-margin&&dx<(across?span:8)+margin&&dz>-margin&&dz<(across?8:span)+margin)return true;
            }
            return false;
        }
        void Rubber(Batch b,Vector3 p,Vector3 u,Vector3 front)
        {
            for(int i=0;i<12;i++)
            {
                float a=i*tau/12f;
                Vector3 spoke=u*Cos(a)+Up(Sin(a)),rim=u*Sin(a)-Up(Cos(a));
                b.Box(p+spoke*.37f,rim*.106f,spoke*.11f,front*.115f,C(0x262727));
            }
        }
        void Viaduct(Batch b,Batch brick,Vector3 p,Vector3 u,Vector3 n,bool torn,bool breach)
        {
            var dim=C(0x412d26);var ash=C(0x786355);
            for(int side=-1;side<=1;side+=2)
            {
                var a=p+u*(side*5.9f);
                var h=torn&&side==1?R(1.4f,3.8f):4.5f;
                b.Box(a+Up((h-2.7f)*.5f),u*.795f,Up((h+2.7f)*.5f),n*1.97f,ash);
                b.Box(a+Up(h-.15f),u*.87f,Up(.16f),n*2.15f,C(0x9a8673));
                for(int j=0;j<3;j++)
                {
                    float d=R(.19f,.52f);
                    b.Box(a-n*2.05f+Up(h*.47f)+u*(j-1)*.52f,u*d*.28f,Up(h*.47f),n*.11f,C(0x51483e));
                }
            }
            float radius=5.1f,head=4.4f;
            for(int i=0;i<21;i++)
            {
                float a=PI*i/21,bend=PI*(i+1)/21;
                if((torn&&i<13)||(breach&&i>8&&i<14))continue;
                Vector3 Foot(float angle,float r)=>p+u*(Cos(angle)*r)+Up(head+Sin(angle)*r*.811f);
                var low=Foot(a,radius);var right=Foot(bend,radius);
                var q=Foot(a,radius+.67f);var t=Foot(bend,radius+.67f);
                var step=n*1.94f;var lip=n*2.17f;
                var red=Tint(C(0x965333),R(.57f,1.12f));
                b.Quad(low-step,low+step,right+step,right-step,dim);
                brick.Quad(low-lip,right-lip,t-lip,q-lip,red);
                brick.Quad(low-lip,q-lip,t-lip,right-lip,red);
                b.Quad(q-lip,t-lip,t+step,q+step,ash);
                b.Quad(q+step,t+step,t-lip,q-lip,ash);
                var top=(low+right)*.5f;
                float high=9.74f-top.y-R(.031f,.34f);
                float w=Abs(DotFlat(low-right,u));
                if(high>0)b.Box(top+Up(high*.5f),u*(w*.501f),Up(high*.5f),n*1.95f,ash);
            }
            if(!breach&&!torn)
            {
                b.Box(p+Up(9.58f),u*6.66f,Up(.32f),n*2.16f,C(0x716757));
                for(int t=0;t<11;t++)b.Rail(p+Up(9.85f)-n*1.78f+u*(1.12f*t-6),p+Up(R(10,11.02f))-n*1.78f+u*(1.12f*t-6),.084f,.09f,dim);
            }
            for(int k=0;k<16;k++)
            {
                var q=p+u*R(-6.3f,6.3f)-n*R(1.9f,4.18f);
                Boulder(brick,q-Up(.41f),R(.47f,1.48f),R(.55f,1.67f),Tint(ash,R(.55f,1.25f)));
            }
        }
        static float DotFlat(Vector3 a,Vector3 b)=>a.x*b.x+a.z*b.z;
        void Fracture(Batch b,Vector3 p,Vector3 u,Vector3 n,float h,float w)
        {
            // Keep the original rhythm of the warehouse sites independent of
            // how many collapsed beams survive on each individual building.
            uint saved=seed;
            for(int j=0;j<6;j++)
            {
                float rise=h*R(.41f,1.12f);
                for(float y=0;y<rise-3;y+=3.26f)R();
            }
            uint after=seed;seed=saved;
            h=lookout.Works(p,w*.86f,h+3.26f)-3.26f;
            var basalt=Tint(C(0x352f2d),R(.68f,1.21f));
            var slab=Tint(C(0x65594e),R(.59f,.93f));
            var steel=C(0x3e3027);
            float slope=R(-.182f,.182f),depth=w*R(.394f,.64f);
            float lean=R(-.052f,.052f),sway=R(-.07f,.06f);
            float step=R(3.21f,4.76f),split=R(-.43f,.16f),wound=R(2.8f,9f);
            int floors=Clamp(FloorToInt(h/step),2,18);
            var tilt=Up(1)+u*lean+n*sway;
            var along=u+Up(slope);
            int core=R()>.48f?1:3;
            int missing=R()>.5f?0:4;
            int end=0;
            for(int j=0;j<5;j++)
            {
                float frac=(j-2)*.215f,x=frac*w;
                float cut=Abs(frac-split);
                int max=Clamp(floors+RoundToInt(R(-2f,1.25f)-wound*Max(0,.445f-cut)),1,floors);
                if(j==missing)max=Max(1,max/3);
                float rise=max*step+R(1.43f,4.2f);
                var axis=p+along*x;
                var shaft=axis+tilt*(.5f*rise-3.54f);
                b.Box(shaft,u*(core==j?w*.125f:.47f),tilt*(rise*.5f+3.32f),n*(core==j?depth*.79f:.58f),basalt);
                // Interrupted facade columns sit at the slab ends. Opposite
                // faces stay open, with occasional snapped diagonals.
                float front=j%2==0?-.75f:.74f;
                b.Box(shaft+n*depth*front,u*.248f,tilt*(rise*.51f+3.32f),n*.27f,steel);
                for(int f=0;f<=max;f++)
                {
                    float y=step*f;
                    float halfWidth=w*R(.113f,.13f);
                    bool ragged=f==max||f==max-1||j==missing;
                    float reach=ragged?R(.72f,1.06f):R(.94f,1.07f);
                    var centre=axis+tilt*y;
                    var piece=along+Up(ragged?R(-.22f,.16f):0);
                    b.Box(centre,piece*halfWidth,Up(R(.18f,.33f)),n*(depth*reach),Tint(slab,R(.73f,1.03f)));
                    if(f<max&&R()<(core==j?.81f:.29f))
                        b.Box(centre+tilt*(step*.49f)-n*(depth*.67f),along*(.1f*w),tilt*(step*.5f),n*.32f,Tint(basalt,R(.88f,1.24f)));
                    else if(f<max&&j>0&&f<end&&R()<.177f)
                    {
                        var foot=centre-n*(.76f*depth);
                        b.Rail(foot,foot-along*(.215f*w)+tilt*step,.22f,.25f,steel);
                    }
                }
                end=max;
            }
            seed=after;
        }
        void LostFreight(Batch b,Vector3 p,bool lateral,int version)
        {
            float a=(lateral?0:PI*.5f)+.23f*Sin(p.z+p.x);
            var u=Axis(a);var n=Vector3.Cross(u,Vector3.up);
            var ochre=C(0x9a6641);var oxide=C(0x71381a);var steel=C(0x4c575c);
            var metal=C(0x362b26);var wood=C(0x725336);
            var tone=version==2?oxide:version==3?steel:ochre;
            GroundShade(p,2.37f,.89f);
            var o=p+Up(.17f);
            b.Box(o,u*1.75f,Up(.144f),n*.73f,metal);
            if(version==4)
            {
                // Broken flatbed with two rows of rusted tanks.
                for(int s=-1;s<2;s+=2)
                {
                    var q=o+n*(s*.38f);
                    for(int j=0;j<4;j++)
                    {
                        var r=q+u*(.779f*j-1.117f)+Up(.143f);
                        b.Stack(r,.94f,.348f,.314f,10,j==0?steel:oxide);
                        for(int k=0;k<3;k++)b.Stack(r+Up(.37f*k+.117f),.049f,.35f,.348f,10,metal);
                    }
                }
                b.Box(o+u*1.66f+Up(.46f),u*.106f,Up(.55f),n*.743f,wood);
                return;
            }
            var h=version==3?1.322f:1.04f;
            b.Box(o+Up(h*.5f),u*1.696f,Up(h*.5f),n*.687f,tone);
            for(int i=-7;i<=7;i++)
                b.Box(o+u*i*.224f+Up(h*.55f),u*.039f,Up(h*.465f),n*.746f,Tint(tone,.53f));
            b.Box(o+Up(h+.023f),u*1.731f,Up(.064f),n*.72f,Tint(tone,.67f));
            for(int s=-1;s<2;s+=2)
            {
                b.Box(o+Up(h*.49f)+n*s*.75f-u*.943f,u*.33f,Up(.134f),n*.019f,C(0x9c9371));
                var q=o+u*s*1.72f;
                b.Box(q+Up(h*.59f),u*.056f,Up(h*.443f),n*.69f,metal);
                for(int i=-1;i<=1;i+=2)
                    b.Box(q+Up(h*.59f)+u*s*.064f+n*i*.323f,u*.039f,Up(h*.407f),n*.297f,Tint(oxide,.78f));
            }
            if(version==2)
            {
                var q=o+Up(h+.21f)+u*.17f;
                for(int i=-2;i<=2;i++)
                    b.Rail(q+n*i*.279f-u*1.28f,q+n*i*.279f+u*(1.231f+.066f*i),.118f,.129f,steel);
                for(int i=-1;i<=1;i+=2)b.Box(q+u*(i*.852f)+Up(.135f),u*.061f,Up(.031f),n*.736f,metal);
            }
        }
        void Shelter(Batch b,Batch embers,Vector3 p)
        {
            // Three kinds of scavenged shelter. The footprint stays on the
            // original map-item socket, clear of the cargo and road segments.
            int ix=FloorToInt(p.x*.5f),iz=FloorToInt(-p.z*.5f);
            int kind=(ix+iz*7)%3;
            float a=R(-.25f,.25f)+(kind==2?.29f:kind==1?-.22f:.035f);
            var u=Axis(a);var n=Vector3.Cross(u,Vector3.up);
            var rust=Tint(C(R()>.54f?0x754533:0x5c665d),R(.8f,1.13f));
            var wood=C(0x655341);var iron=C(0x382d29);var ash=C(0x847461);
            if(kind==0)
            {
                b.Box(p+Up(.59f),u*1.25f,Up(.65f),n*.92f,rust);
                b.Box(p+Up(1.26f),u*1.33f,Up(.071f),n*1.04f,C(0x63574a));
                for(int i=0;i<13;i++)b.Box(p+u*(i-6)*.195f+Up(1.352f),u*.031f,Up(.035f),n*.971f,rust);
                b.Box(p-n*.93f+Up(.64f),u*.56f,Up(.55f),n*.037f,C(0x181516));
                b.Box(p-n*.87f+Up(.14f),u*.69f,Up(.052f),n*.32f,C(0x524033));
                b.Stack(p+n*.62f-u*.72f+Up(1.21f),.84f,.116f,.11f,7,iron);
            }
            else if(kind==1)
            {
                // Storage tarp, open at the burnt end.
                b.Box(p+Up(.69f)+n*.68f,u*1.32f,Up(.703f),n*.122f,iron);
                for(int i=-1;i<=1;i+=2)
                {
                    Vector3 q=p+u*(i*.597f)+Up(.983f);
                    b.Box(q,u*.674f-Up(i*.63f),Up(.037f)+u*(i*.034f),n*1.061f,wood);
                    b.Box(p+u*i*1.161f+Up(.183f),u*.101f,Up(.272f),n*.988f,ash);
                    for(int j=-1;j<2;j+=2)b.Rail(p+u*i*1.237f+n*j*.97f,p+Up(1.654f)+n*j*.97f,.073f,.073f,iron);
                }
                b.Rail(p+Up(1.65f)-n*1.17f,p+Up(1.65f)+n*1.17f,.046f,.06f,wood);
                b.Box(p+Up(.29f)-n*.57f+u*.284f,u*.32f,Up(.33f),n*.241f,rust);
            }
            else
            {
                b.Box(p+n*.828f+Up(.91f),u*1.296f,Up(.963f),n*.129f,wood);
                b.Box(p+u*.77f-n*.06f+Up(.52f),u*.46f,Up(.578f),n*.817f,rust);
                for(int i=-1;i<2;i+=2)
                {
                    var q=p+u*i*1.221f-n*.88f;
                    b.Rail(q,q+Up(1.334f),.06f,.055f,iron);
                    b.Rail(q+Up(1.31f),q+n*1.79f+Up(1.91f),.055f,.061f,iron);
                }
                var slope=n*1.09f+Up(.371f);
                for(int i=-4;i<=4;i++)b.Box(p+u*i*.31f+Up(1.61f),u*.15f,Up(.062f),slope,i%3==0?ash:rust);
                b.Stack(p-u*.86f-n*.21f+Up(.08f),.68f,.24f,.24f,9,iron);
            }
            GroundShade(p,1.81f,.81f);
            bool lit=R()<.59f;
            if(lit)
            {
                // The tent hearth must clear the eave from low angles.
                var spot=p-n*(kind==0?2.36f:2.86f)+u*(kind==1?-1.31f:1.04f)+Up(.128f);
                if(Road(spot.x,spot.z)||Field(spot.x,spot.z)<.83f||Field(spot.x,spot.z,1)<.47f)
                    spot=p-n*2.424f+u*(kind==1?1.051f:-.91f)+Up(.128f);
                Camp(b,embers,spot,kind==0?.539f:kind==1?.597f:.596f);
            }
        }
        void Camp(Batch b,Batch ember,Vector3 p,float size)
        {
            for(int t=0;t<8;t++)
            {
                var u=Axis(t*PI*.25f);
                Boulder(b,p+u*(size*.57f),size*.267f,size*.24f,C(0x423731));
                if(t%2==0)b.Rail(p+u*(size*.53f),p-u*(size*.21f)+Up(size*.38f),.135f,.16f,C(0x69371b));
                ember.Stack(p+u*(.21f*size),R(.21f,.41f)*size,.14f,.045f,5,C(0xff7617));
            }
            Flame(p+Up(size*.35f),size*1.28f);
        }
    }
}

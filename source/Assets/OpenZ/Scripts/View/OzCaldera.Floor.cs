using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        byte[] coast;
        internal bool RoundedBanks => !mill && !stratovolcano;

        // Signed metres into the basin, sampled at the same texel centres as
        // the thermal shelf in the floor shader. Does not feed back into Sim.
        float ShoreDist(float x,float y)
        {
            if(coast==null||x<0||y<0||x>W||y>H)return -6.5f;
            int w=W*4,h=H*4;
            float fx=Mathf.Clamp(4*x-.5f,0,w-1),fy=Mathf.Clamp(4*y-.5f,0,h-1);
            int i=(int)fx,j=(int)fy,k=i+j*w,right=k+(i<w-1?1:0),down=j<h-1?w:0;
            float t=fx-i;
            return Mathf.Lerp(Mathf.Lerp(coast[k],coast[right],t),
                Mathf.Lerp(coast[k+down],coast[right+down],t),fy-j)/25.5f-6.5f;
        }
        static float ShoreY(float d)
        {
            float u=Mathf.Clamp01((d+.42f)/.92f);
            return -.008f-.676f*(u*u*(3-2*u));
        }

        // Refine only the band crossed by the shoreline. An edge gets its
        // midpoint on BOTH adjacent faces or neither. No open T junctions.
        void ShoreFaces(Batch m,int stride,int rows,float[] sd)
        {
            int Half(int a,int b)
            {
                var p=(m.v[a]+m.v[b])*.5f;
                p.y=ShoreY(ShoreDist(p.x,-p.z));
                return m.Push(p,Vector3.up,Color.Lerp(m.c[a],m.c[b],.5f),new Vector2(p.x/W,-p.z/H));
            }
            void Edge(int a,int b,int mid)
            {
                m.indices.Add(mid);m.indices.Add(a);
                if(Mathf.Min(Mathf.Abs(sd[a]),Mathf.Abs(sd[b]))<.83f||sd[a]*sd[b]<0)
                {
                    int split=Half(a,b);
                    m.indices.Add(split);
                    m.indices.Add(mid);m.indices.Add(split);
                }
                m.indices.Add(b);
            }
            for(int j=1;j<rows;j++)for(int i=1;i<stride;i++)
            {
                int c=j*stride+i,b=c-stride,a=b-1,d=c-1;
                float lo=Mathf.Min(Mathf.Min(sd[a],sd[b]),Mathf.Min(sd[c],sd[d]));
                float hi=Mathf.Max(Mathf.Max(sd[a],sd[b]),Mathf.Max(sd[c],sd[d]));
                if(hi<=-.83f || lo>=.83f){m.QuadIds(a,b,c,d);continue;}
                int centre=Half(a,c);
                m.c[centre]=Color.Lerp(Color.Lerp(m.c[a],m.c[c],.5f),Color.Lerp(m.c[b],m.c[d],.5f),.5f);
                Edge(a,b,centre);Edge(b,c,centre);Edge(c,d,centre);Edge(d,a,centre);
            }
        }

        void Terrain()
        {
            // Metre samples. Keep ordinary travel and building foundations at y=0.
            // Road shoulders, heat and contact darkening follow the simulation tiles.
            int reach = 24;
            int stride = W + 1 + reach*2;
            int rows=H+1+reach*2;
            var sd=RoundedBanks ? new float[stride*rows]:null;
            var m = new Batch();
            for (int j = -reach; j <= H + reach; ++j)
            for (int i = -reach; i <= W + reach; ++i)
            {
                int a = i >> 1, b = j >> 1;
                float floor = -.008f, road = 0, melt = 0, shade = 0, apron = 0;
                for (int y = (j-1)>>1; y <= b; ++y)
                for (int x = (i-1)>>1; x <= a; ++x)
                {
                    if (Lava(x,y)) melt++;
                    else if (Cliff(x,y)) shade++;
                    else if (map.ClassAt(x,y) == ZClass.Road) road++;
                }
                float weight = 1f/((2-(i&1))*(2-(j&1)));
                road *= weight; melt *= weight; shade *= weight;
                if(sd!=null)
                {
                    float d0=ShoreDist(i,j);
                    sd[m.v.Count]=d0;
                    floor=ShoreY(d0);
                    melt=Mathf.Clamp01(.43f+d0*.84f);
                }
                else if (melt > 0) floor = -.04f - .86f*melt;
                if (shade > 0 && melt == 0) floor += .06f*shade;
                if (i%2 == 0 && j%2 == 0)
                {
                    for (int y=b-2;y<=b+1;y++) for (int x=a-2;x<=a+1;x++)
                        if (Lava(x,y)) apron = Mathf.Max(apron, .62f);
                }
                else if (Lava(a-1,b)||Lava(a+1,b)||Lava(a,b-1)||Lava(a,b+1)) apron = .76f;
                float d = Mathf.Max(Mathf.Max(-i,i-W),Mathf.Max(-j,j-H));
                if (d>0) floor += Mathf.Min(1,d*.08f)*(.7f*N(i*.12f,j*.12f)+2.4f*N(j*.028f,i*.035f));
                float px=i,pz=-j;
                int k=m.Push(P(px,floor,pz),Vector3.up,new Color(road,Mathf.Min(1,melt*1.72f),shade,Mathf.Max(apron,melt)),new Vector2(px/W, -pz/H));
                if (sd==null && i>-reach && j>-reach) m.QuadIds(k-stride-1,k-stride,k,k-1);
            }
            if(sd!=null) ShoreFaces(m,stride,rows,sd);
            Flush(m,"TER_Ground_"+level,ground,false,true);
            // Apron behind the ridge. Its inner lip stays underneath the play surface.
            void Outside(float x, float y, float w, float h)
            {
                m.Quad(P(x,-.35f,-y),P(x+w,-.35f,-y),P(x+w,-.35f,-y-h),P(x,-.35f,-y-h),new Color(.0f,0f,.26f,0));
            }
            Outside(-410,-410,W+820,392); Outside(-410,H+18,W+820,392);
            Outside(-410,-18,392,H+36); Outside(W+18,-18,392,H+36);
            Flush(m,"Apron",ground,false);
        }

        static readonly Color ironDark = C(0x302d38), iron = C(0x554958), steel = C(0x887779), yellow = C(0xffae33), hot = C(0xff701d), arc = C(0xffce73);
        static Color Gleam(Color tint,float a) { tint.a=a; return tint; }
        Color Dust => mill ? C(0x5d5064) : sulphur ? C(0xe4c595) : C(0x797178);

        void Pebble(Batch m, Vector3 o, float r, float h, Color tone)
        {
            var a=Axis(R()*tau)*r;
            var b=Vector3.Cross(a,Vector3.up)*R(.63f,1.41f);
            var aa=o+a; var ab=o+b; var ac=o-a*R(.65f,1.08f); var ad=o-b;
            var top=o+Up(h)+a*R(-.44f,.56f)+b*R(-.34f,.45f);
            if (r>.198f)
            {
                var north=Vector3.Lerp(aa,top,.54f)+a*.302f;
                var east=Vector3.Lerp(ab,top,.59f)+b*.441f;
                var south=Vector3.Lerp(ac,top,.89f)-a*.407f;
                var west=Vector3.Lerp(ad,top,.74f)-b*.267f;
                m.Quad(aa,north,east,ab,tone); m.Quad(ab,east,south,ac,Tint(tone,.96f));
                m.Quad(ac,south,west,ad,Tint(tone,.77f));m.Quad(ad,west,north,aa,Tint(tone,.93f));
                m.Tri(north,south,east,Tint(tone,1.03f)); m.Tri(south,north,west,Tint(tone,1.17f));
            }
            else
            {
                m.Tri(top,ab,aa,tone); m.Tri(top,ac,ab,Tint(tone,.98f));
                m.Tri(top,ad,ac,Tint(tone,.85f)); m.Tri(top,aa,ad,tone);
            }
        }
        // A broken tilted chimney with radial lava rivulets. Spatter is part
        // of the hot bed only, never on a walkable tile or a bridge ramp.
        void Vent(Batch m, Batch flare, Vector3 o)
        {
            int n=11;
            float radius=R(1.45f,2.38f), height=R(1.53f,2.49f), rot=R()*tau;
            var throat=o+Up(height)+Axis(rot)*(.272f*radius);
            for (int i=0;i<n;i++)
            {
                var a=Axis(rot+(i+R(-.215f,.215f))*tau/n);
                baseRing[i]=o+a*radius*R(.66f,1.27f);
                ringA[i]=Vector3.Lerp(o,throat,.41f)+a*radius*R(.294f,.61f)+Up(R(-.10f,.21f));
                ringB[i]=throat+a*R(.182f,.417f)+Up(R(-.224f,.19f)+.155f*Mathf.Sin(3.47f*i));
            }
            Color inner=C(0x371918),heel=C(0x411d19),side=C(0x231e25);
            var centre=throat-Up(.185f);
            Plume(throat,2.38f,4.4f,.42f,.48f);
            for(int i=0,j=n-1;i<n;j=i++)
            {
                float d=R(.68f,1.23f);
                var a=baseRing[j];var b=baseRing[i];
                var l=ringA[j];var q=ringA[i];
                var f=ringB[j];var g=ringB[i];
                var seam=Tint(side,d);
                m.Tri(a,l,q,heel,seam,seam);m.Tri(a,q,b,heel,seam,heel);
                m.Tri(l,f,g,seam,inner,inner);m.Tri(l,g,q,seam,inner,seam);
                var f2=Vector3.Lerp(centre,f,.66f);var g2=Vector3.Lerp(centre,g,.66f);
                m.Quad(f,f2,g2,g,C(0x472722),C(0x9f3510));
                flare.Tri(centre,g2,f2,hot,C(0xf43200),C(0xca2300));
                if (d<.782f && i%3!=0)
                {
                    flare.Rail(f,l,.026f,.036f,C(0xfd3605));
                    flare.Rail(l,a,.053f,.036f,C(0xff4900));
                }
                var baseLip=Vector3.Lerp(o,a,.833f);
                Pebble(m,baseLip,R(.29f,.72f),R(.57f,.95f),Tint(side,d));
                if (i%2==1) Pebble(m,baseLip+Up(.031f),R(.48f,1.065f),R(.35f,.545f),Tint(side,d*.73f));
            }
        }

        // Narrow L07 inlet. Keep the centre of the molten channel open.
        // Each tapered plate intersects the existing sloped FBX bank and
        // ends below the lava. The low crests cannot hide a walking robot.
        void CrustPlate(Batch m,float x,float south,float dx,float ds,float width,float height)
        {
            var centre=P(x,height,-south);
            var along=P(dx,0,-ds);
            var across=Vector3.Cross(along,Vector3.up).normalized*width;
            var peak=centre+along*R(-.26f,.21f)+across*R(-.19f,.25f);
            float phase=R(-.40f,.40f);
            var top=Tint(C(0x57483d),R(.85f,1.08f));
            var lip=Tint(top,.754f);
            var heel=C(0x52241a);
            Vector3 first=default,foot=default,prev=default,heelPrev=default;
            for(int j=0;j<=7;j++)
            {
                var rim=first;
                var bottom=foot;
                if(j<7)
                {
                    float a=phase+j*tau/7;
                    var r=(along*Mathf.Cos(a)+across*Mathf.Sin(a))*R(.89f,1.07f);
                    rim=centre+r*R(.74f,.945f)-Up(R(.062f,.134f));
                    bottom=P(x,-.52f,-south)+r;
                }
                if(j==0){first=rim;foot=bottom;}
                else
                {
                    m.Tri(peak,rim,prev,top,lip,lip);
                    m.Tri(heelPrev,prev,rim,heel,lip,lip);
                    m.Tri(rim,bottom,heelPrev,lip,heel,heel);
                }
                prev=rim;
                heelPrev=bottom;
            }
        }

        void InletCrust(Batch m)
        {
            uint prior=seed;
            Seed(701);
            CrustPlate(m,55.91f,74.18f,0.44f,-0.68f,0.54f,-0.055f);
            CrustPlate(m,56.82f,73.75f,0.95f,0.01f,0.41f,-0.091f);
            CrustPlate(m,57.94f,74.18f,0.56f,0.81f,0.56f,-0.088f);
            CrustPlate(m,58.33f,75.44f,0.35f,0.74f,0.57f,-0.024f);
            CrustPlate(m,58.95f,75.83f,0.83f,-0.12f,0.41f,-0.086f);
            CrustPlate(m,60.12f,76.4f,0.15f,0.78f,0.51f,-0.028f);
            CrustPlate(m,59.94f,77.97f,0.56f,-0.63f,0.5f,-0.054f);
            CrustPlate(m,57.47f,78.24f,1.31f,-0.07f,0.52f,-0.092f);
            CrustPlate(m,55.94f,77.63f,0.69f,0.97f,0.59f,-0.006f);
            CrustPlate(m,55.78f,76.8f,0.12f,0.43f,0.38f,-0.117f);
            CrustPlate(m,74.14f,74.12f,0.7f,-0.64f,0.59f,-0.065f);
            CrustPlate(m,73.91f,75.89f,0.51f,0.73f,0.6f,-0.082f);
            CrustPlate(m,74.96f,76.12f,0.89f,-0.3f,0.46f,-0.038f);
            CrustPlate(m,75.69f,76.22f,0.53f,0.06f,0.36f,-0.091f);
            CrustPlate(m,76.95f,73.81f,1.26f,0.19f,0.52f,-0.045f);
            CrustPlate(m,78.19f,73.83f,0.88f,-0.02f,0.58f,-0.069f);
            CrustPlate(m,79.7f,73.71f,0.57f,-0.27f,0.41f,-0.126f);
            CrustPlate(m,80.03f,72.12f,0.5f,-0.82f,0.56f,-0.015f);
            CrustPlate(m,81.29f,71.73f,1.02f,0.16f,0.51f,-0.068f);
            CrustPlate(m,83.8f,71.97f,0.86f,0.61f,0.56f,-0.059f);
            CrustPlate(m,78.86f,76.17f,0.72f,-0.16f,0.43f,-0.073f);
            CrustPlate(m,80.52f,76.04f,1.16f,0.19f,0.55f,-0.046f);
            CrustPlate(m,82.42f,76.17f,0.72f,-0.15f,0.49f,-0.11f);
            CrustPlate(m,83.69f,73.99f,0.82f,0.22f,0.53f,-0.048f);
            CrustPlate(m,84.82f,73.84f,0.85f,-0.13f,0.53f,-0.083f);
            CrustPlate(m,85.98f,73.83f,1.14f,-0.27f,0.49f,-0.051f);
            CrustPlate(m,85.83f,76.25f,0.88f,-0.1f,0.4f,-0.095f);
            CrustPlate(m,87.12f,76.03f,1.27f,-0.21f,0.59f,-0.041f);
            CrustPlate(m,88.36f,76.26f,0.68f,0.11f,0.44f,-0.1f);
            CrustPlate(m,89.51f,73.89f,1.34f,0.14f,0.52f,-0.059f);
            CrustPlate(m,90.42f,74f,0.67f,-0.23f,0.54f,-0.079f);
            CrustPlate(m,91.89f,73.86f,0.73f,0.11f,0.42f,-0.071f);
            CrustPlate(m,92.99f,76.16f,0.82f,-0.06f,0.43f,-0.08f);
            CrustPlate(m,94.49f,76.07f,1.42f,0.09f,0.62f,-0.01f);
            CrustPlate(m,95.61f,76.16f,0.69f,-0.21f,0.5f,-0.089f);
            CrustPlate(m,94.88f,73.77f,0.82f,-0.08f,0.44f,-0.071f);
            CrustPlate(m,96.97f,73.94f,1.24f,-0.27f,0.58f,-0.025f);
            CrustPlate(m,98.28f,73.79f,0.76f,0.21f,0.39f,-0.072f);
            CrustPlate(m,98.69f,76.13f,1.18f,0.23f,0.45f,-0.07f);
            CrustPlate(m,99.69f,76.52f,0.78f,0.68f,0.6f,-0.068f);
            CrustPlate(m,99.94f,77.32f,0.22f,0.82f,0.5f,-0.071f);
            CrustPlate(m,100.51f,73.8f,0.97f,0.16f,0.43f,-0.091f);
            seed=prior;
        }

        void Banks()
        {
            var m=new Batch(); var steelwork=new Batch(); var light=new Batch();
            var vents=new System.Collections.Generic.List<Vector3>();
            for (int by=0;by<map.height;by+=28)
            for (int bx=0;bx<map.width;bx+=28)
            {
                for (int y=by; y<Mathf.Min(by+28,map.height); y++)
                for (int x=bx; x<Mathf.Min(bx+28,map.width); x++)
                {
                    if (!Lava(x,y) || UnderSpan(x,y)) continue;
                    bool centre = true;
                    for (int face=0;face<4;face++)
                    {
                        int dx=face==0?1:face==1?-1:0, dy=face==2?1:face==3?-1:0;
                        if (Lava(x+dx,y+dy) || Deck(x+dx,y+dy)!=0) continue;
                        centre=false;
                        var outDir=P(dx,0,-dy);
                        var along=Vector3.Cross(outDir,Vector3.up);
                        var foot=P(x*2+1, 0, -y*2-1)+outDir;
                        if (mill)
                        {
                            var at=foot+outDir*.14f;
                            steelwork.Box(at-Up(.16f),along*.995f,Up(.50f),-outDir*.31f,Tint(ironDark,R(.9f,1.18f)));
                            steelwork.Box(at+Up(.345f),along*.946f,Up(.044f),-outDir*.315f,Tint(steel,R(.66f,.95f)));
                            steelwork.Box(at+Up(.095f)-outDir*.317f,along*.916f,Up(.20f),-outDir*.04f,Tint(C(0x814841),R(.85f,1.10f)));
                            if ((x+y+face)%5==0)
                            {
                                for (int k=-1;k<=1;k++)
                                {
                                    var t=at+Up(.393f)+along*k*.50f;
                                    var a=along*.122f; var b=outDir*.29f+along*.16f;
                                    steelwork.Quad(t-a-b,t+a-b,t+a+b,t-a+b,yellow);
                                }
                                light.Rail(at-along*.5f-Up(.145f)-outDir*.35f,at+along*.5f-Up(.145f)-outDir*.35f,.036f,.06f,hot);
                            }
                        }
                        else
                        {
                            if(NearRamp(x,y))continue;
                            float mass=N(foot.x*.245f+9.13f,foot.z*.251f+7.86f);
                            if(R()>.22f+.893f*mass)continue;
                            int count=1+(int)(mass*R(2,7));
                            float trail=R(-.78f,.78f);
                            for(int k=0;k<count;k++)
                            {
                                bool slab=k==0 && mass>.36f;
                                float radius=slab?R(.34f,.65f):R(.066f,.249f);
                                var q=foot+outDir*(slab?R(.03f,.25f):R(.08f,.75f))+along*(trail+R(-.58f,.58f));
                                float d=RoundedBanks?ShoreDist(q.x,-q.z):-.28f;
                                if(d>.14f || d<-.98f)continue;
                                q.y=RoundedBanks?ShoreY(d):-.137f;
                                q-=Up(radius*.35f+.028f);
                                Color t=Color.Lerp(C(0x342d32),sulphur?C(0xa48664):C(0x78605c),Mathf.Clamp01(.11f-d*.77f));
                                Pebble(m,q,radius,R(.74f,1.08f)*radius+.06f,Tint(t,R(.75f,1.19f)));
                            }
                        }
                    }
                    if (!centre || NearRamp(x,y) || map.LavaKind(x,y)<2 || R()>(mill?.021f:.033f))continue;
                    var o=P(x*2+1,-.614f,-y*2-1);
                    bool clear=true;
                    for(int i=0;i<vents.Count;i++)if((vents[i]-o).sqrMagnitude<121) {clear=false;break;}
                    if(clear){ vents.Add(o); Vent(m,light,o); }
                }
                string id=bx+"_"+by;
                if(stratovolcano && bx==28 && by==28) InletCrust(m);
                Flush(m,"Vent_"+id,stone);Flush(steelwork,"Race_"+id,metal);Flush(light,"Crucible_"+id,lamp,false);
            }
        }

        void Details()
        {
            var b=new Batch(); var markers=new Batch(); var fire=new Batch();
            for (int by=0;by<map.height;by+=32)
            for (int bx=0;bx<map.width;bx+=32)
            {
                for(int y=by;y<Mathf.Min(map.height,by+32);y++)
                for(int x=bx;x<Mathf.Min(map.width,bx+32);x++)
                {
                    if (map.ClassAt(x,y)!=ZClass.Ground) continue;
                    var p=P(2*x+1,0,-2*y-1);
                    if(Service(p)||Paving(p)>.43f)continue;
                    bool verge=map.ClassAt(x-1,y)==ZClass.Road || map.ClassAt(x+1,y)==ZClass.Road ||
                        map.ClassAt(x,y-1)==ZClass.Road || map.ClassAt(x,y+1)==ZClass.Road;
                    if (mill && verge && !NearRamp(x,y) && Channel(p,1)<.53f && ((x%7==3&&map.ClassAt(x,y-1)==ZClass.Road) || (y%7==4&&map.ClassAt(x-1,y)==ZClass.Road)))
                    {
                        var d=map.ClassAt(x,y-1)==ZClass.Road?Vector3.forward:Vector3.left;
                        p+=d*.58f;
                        if(!ClearLamp(p,false))continue;
                        streetLights.Add(p);
                        markers.Stack(p-Up(.08f),.28f,.42f,.29f,8,iron);
                        markers.Stack(p+Up(.19f),.18f,.255f,.215f,8,steel);
                        fire.Stack(p+Up(.366f),.55f,.152f,.136f,8,C(0xff9a47));
                        markers.Stack(p+Up(.91f),.136f,.204f,.163f,8,iron);
                    }
                    if (mill && !verge && Channel(p,2)>.555f && R()<.018f)
                    {
                        var o=p+Up(.018f);
                        markers.Box(o,1.55f,.062f,1.29f,iron);
                        markers.Box(o+Up(.037f),1.29f,.02f,1.08f,ironDark);
                        for (int k=-3;k<=3;k++) markers.Box(o+Up(.057f)+Vector3.right*(.15f*k),.08f,.041f,1.07f,steel);
                    }
                    if (R()>(mill?.036f:verge?.63f:.35f)) continue;
                    int count=(int)R(2,verge?8:6);
                    for(int i=0;i<count;i++)
                    {
                        float r=R(.055f,.22f)*(i==0?1.4f:.74f);
                        var o=p+P(R(-.85f,.85f),-.021f,R(-.85f,.85f));
                        var tint=sulphur && R()<.18f ? C(0xe1a135) : Dust;
                        Pebble(b,o,r,r*R(.45f,.97f),Tint(tint,R(.54f,1.28f)));
                    }
                }
                string id=bx+"_"+by;
                Flush(b,"Scree_"+id,stone,false); Flush(markers,"Covers_"+id,metal,false); Flush(fire,"CatsEyes_"+id,lamp,false);
            }
        }
    }
}

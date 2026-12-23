using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        void Terrace(Batch b,Batch leaves,Vector3 centre,Vector3 u,Vector3 n,float radius,float lower)
        {
            float depth=Max(.5f,centre.y-lower+.13f);
            var sepia=C(id==13?0x927547:0x70603f);
            var grey=C(0x53603a);
            b.Box(centre-Up(depth*.5f-.11f),u*radius,Up(depth*.51f),n*radius*.91f,Tint(sepia,.76f));
            b.Box(centre-Up(.081f),u*radius*1.04f,Up(.218f),n*radius,sepia);
            b.Box(centre-Up(.32f),u*radius*1.12f,Up(.129f),n*radius*1.04f,Tint(sepia,.91f));
            for(int j=0;j<4;j++)
            {
                var a=j%2==0?u:n;var d=j%2==0?n:u;
                float w=j%2==0?.968f:1.021f;
                var side=centre+d*(w*radius*(j<2?1:-1));
                for(int s=0;s<4;s++)
                {
                    var q=side+a*((s-1.5f)*radius*.5f);
                    float h=R(.28f,.47f);
                    b.Box(q-Up(.384f+h),a*radius*.244f,Up(h),d*.182f,Tint(sepia,R(.63f,1.15f)));
                    if(R()>.39f)
                    {
                        Boulder(b,q-Up(R(.64f,.94f)),Min(radius,3.8f)*R(.25f,.54f),R(.32f,.92f),grey);
                        Spray(leaves,q-Up(.041f),R(.35f,.86f),9,C(0x8dab48),C(0x224114));
                    }
                }
            }
        }
        // Keep both jambs on one masonry course. Broad pieces need a solid
        // area. The small heads can sit at the tops of isolated pillars.
        // The dais sits outside the playable border. A receding run of irregular
        // steps leads up from the ridge instead of presenting a sheer blank edge.
        void Processional(Batch b,Batch leaves,Vector3 o,Vector3 u,Vector3 n,float r)
        {
            uint state=seed;
            var edge=o-n*r;
            float w=r*.207f;
            for(int i=0;i<13;i++)
            {
                var h=i*.228f;
                var q=edge-n*(.354f*i+.08f)-Up(.185f+h);
                b.Box(q,u*(w+.034f*i),Up(.264f),n*.26f,Tint(C(0x93633d),R(.81f,1.16f)));
                for(int s=-1;s<2;s+=2)
                {
                    var p=q+u*(s*(w+.31f+.034f*i));
                    b.Box(p,u*.4f,Up(.659f),n*.282f,Tint(C(0x72583e),R(.81f,1.15f)));
                    if(i%3==0)Spray(leaves,p+u*s*.28f+Up(.58f),R(.4f,.91f),8,C(0x8da84d),C(0x224010));
                }
            }
            for(int s=-1;s<2;s+=2)for(float w0=w+.69f;w0<r*.98f;w0+=1.17f)
            {
                var p=edge+u*(w0*s)-n*.27f;
                b.Box(p-Up(1.46f),u*.564f,Up(1.505f),n*R(.39f,1.15f),Tint(C(0x685131),R(.71f,1.27f)));
                Spray(leaves,p+Up(.035f),R(.64f,1.37f),11,C(0x779538),C(0x1c3614));
            }
            seed=state;
        }
        void Totem(Batch b,Batch f,Vector3 p,float limit,string kind)
        {
            float space=-Field(p.x,p.z,1);
            float maxBase=Clamp(space*1.04f,.92f,3.4f);
            if(maxBase<1.53f && (kind=="arch"||kind=="swamp"))kind=R()>.43f?"idol":"broken";
            var size=kit[kind].bounds.size;
            float fraction=Max(size.x,size.z)/Max(.001f,Max(Max(size.x,size.z),size.y));
            float dimension=Min(limit,(2f*maxBase-.18f)/fraction);
            float a=R(0,tau);
            var u=Axis(a);var n=Vector3.Cross(u,Vector3.up);
            var o=p+Up(.27f);
            float radius=dimension*fraction*.515f;
            // A flared footing reaches the actual bank. Keep the carved ledge narrow.
            b.Stack(P(p.x,-.42f,p.z),p.y+.55f,radius*1.21f,radius*1.035f,7,C(0x564f35));
            Terrace(b,f,o,u,n,radius,-.17f);
            Model(kind,o,dimension,-a*Rad2Deg,true);
        }

        // A short set of white streams follows the actual riparian lip. Roots and
        // spume terminate in the real water surface, clear of the playable bridge.
        Material falls;
        void Spills(Batch b,Batch trimRoots,Batch plants)
        {
            var fall=new Batch();int count=0;
            var mark=new System.Collections.Generic.List<Vector3>();
            Seed(671);
            for(int y=1;y<map.height-1;y++)
            for(int x=1;x<map.width-1;x++)
            {
                float px=2*x+1,pz=-2*y-1,h=Lip(px,pz);
                if(h<1.94f||ReserveSpan(px,pz,4.2f)||Field(px,pz,3)<3.05f)continue;
                var from=P(px,h,pz);
                bool reserved=false;
                float interval=id==15?Lerp(30,52,N(px*.15f,pz*.18f)):18.7f;
                foreach(var q in mark)if((q-from).sqrMagnitude<interval*interval){reserved=true;break;}
                if(reserved)continue;
                for(int j=0;j<4;j++)
                {
                    var n=Axis(j*PI*.5f);var u=Vector3.Cross(n,Vector3.up);
                    var to=from+n*3.1f;
                    if(Field(to.x,to.z)>-.49f||Field(to.x,to.z,2)<.59f||Field(to.x,to.z,3)<3.61f)continue;
                    float breadth=Lerp(.365f,id==15?1.19f:.937f,Smooth(.17f,.83f,N(px*.27f,pz*.32f)));
                    // Test the whole falling sheet including the shoulder of neighbouring
                    // pillars. Centre-only tests could send the outer jets through rock.
                    bool clear=true;
                    for(int e=-1;e<2&&clear;e++)
                    {
                        var jet=to+u*e*(breadth+.08f);
                        var lip=from+n*2.05f+u*e*(breadth+.09f);
                        for(float band=1.51f;band<3.72f;band+=.29f)
                        {
                            var v=from+band*n+u*(e*(breadth+.453f));
                            if(Lip(v.x,v.z)>.41f||Field(v.x,v.z,2)<.22f)clear=false;
                        }
                        if(Field(jet.x,jet.z)>-.13f||Field(jet.x,jet.z,2)<.54f||Lip(lip.x,lip.z)>.41f||Field(lip.x,lip.z,2)<.16f)clear=false;
                    }
                    if(!clear)continue;
                    var centre=from+n*1.84f;
                    var mouth=centre+Up(.326f);
                    // A recessed spillway cut into a root-covered ledge.
                    // The first arc bends down .51m past centre. Stop the lip
                    // before that tangent or the slab cuts across the moving sheet.
                    b.Box(centre-Up(.105f)-n*.364f,u*(breadth+.03f),Up(.39f),n*.826f,C(0x314231));
                    for(int e=-1;e<2;e+=2)
                    {
                        var q=centre+u*(breadth+.57f)*e-n*.338f;
                        Boulder(b,q-Up(.15f),.541f,R(.44f,.98f),C(0x586042));
                        Spray(plants,q+Up(.36f),.841f,10,C(0x91bc51),C(0x23451f));
                        for(int g=0;g<4;g++)Root(trimRoots,q+n*.28f+u*R(-.12f,.18f),n,u,h*.76f);
                    }
                    int columns=Clamp(CeilToInt(12f*breadth),7,15);
                    float d=2*breadth/columns;
                    for(int strand=0;strand<columns;strand++)
                    {
                        var line=mouth+u*(d*(strand+.5f)-breadth);
                        float speed=R(.94f,1.14f);
                        Color tint=Tint(C(id==15?0x609791:0xabc8bf),R(.72f,1.14f));
                        var last=line-n*.829f;
                        float rand=R(0,tau);
                        for(int s=0;s<=11;s++)
                        {
                            float t=s/11f;
                            float hor=.53f+speed*t*.773f;
                            var p=line+n*hor+u*(Sin(rand+6*t)*.041f)-Up((line.y-Sea+.07f)*t*t);
                            float a=d*(.612f+.177f*t);
                            fall.Quad(last-a*u,last+a*u,p+a*u,p-a*u,tint);
                            fall.Quad(last+a*u,last-a*u,p-a*u,p+a*u,tint);
                            last=p;
                        }
                    }
                    to.y=Sea+.014f;
                    for(int t=0;t<57;t++)
                    {
                        var q=to+Axis(R(0,tau))*R(.041f,1.01f);
                        q.y+=R(-.038f,.04f);
                        if(Field(q.x,q.z)>-.084f)continue;
                        Boulder(fall,q,R(.087f,.218f),R(.048f,.203f),Tint(C(0xcae4d7),R(.61f,1.11f)));
                    }
                    mark.Add(from);count++;
                    break;
                }
            }
            Debug.Log($"[Frontier] {level} {count} clear falls");
            if(count>0)Flush(fall,"Falls",falls=Surface("Spill",8),false);
        }

        // A pad has a split facing the stem and a raised lip. Keep the centre
        // of a channel clear for the crocodile and its wake.
        void Pads(Batch brush)
        {
            uint state=seed;Seed(692);
            int count=0,target=id==13?25:id==14?58:65;
            var petals=C(id==13?0xf9dda8:id==14?0xffb5c3:0x9addd1);
            var bright=C(id==13?0x9db048:id==14?0x94a541:0x53a06c);
            for(int j=0;j<W*H/5 && count<target;j++)
            {
                float x=R(3,W-3),z=R(3-H,-3),s=Field(x,z);
                if(s>-.66f || s< -2.02f || Field(x,z,3)<2.06f || ReserveSpan(x,z,2.38f))continue;
                if(N(x*.178f,z*.141f)<.465f)continue;
                float theta=R()*tau;
                var origin=P(x,Sea+.029f,z);
                int pads=FloorToInt(R(4,11));
                for(int i=0;i<pads;i++)
                {
                    float size=i==0?R(.26f,.39f):R(.086f,.225f);
                    var p=origin+Axis(i*2.3999f+theta)*(.391f*Sqrt(i))+Up(i*.0023f);
                    float bank=Field(p.x,p.z);
                    if(bank>-.38f||bank< -2.61f)continue;
                    float a=R()*tau;
                    Color wax=Tint(bright,R(.68f,1.05f));
                    Color stem=Color.Lerp(C(0x263e1d),wax,.33f);
                    var end=p+size*Axis(a);
                    for(int k=1;k<=10;k++)
                    {
                        var v=p+size*Axis(a+k*.582f)*R(.89f,1.078f)+Up(R(.005f,.035f));
                        brush.Tri(p,v,end,stem,wax,Tint(wax,k%2==0?.76f:.88f));end=v;
                    }
                    if(i==0 && R()<.53f)
                    {
                        var bud=p+Up(.086f);
                        for(int k=0;k<8;k++)
                        {
                            var d=Axis(k*.7854f+a);var w=Vector3.Cross(d,Vector3.up)*.046f;
                            var mid=bud+d*.079f+Up(.045f);var tip=bud+d*.15f+Up(R(.085f,.14f));
                            brush.Quad(bud,mid-w,tip,mid+w,C(0xffbc41),petals);
                            brush.Quad(bud,mid+w,tip,mid-w,C(0xe59a50),petals);
                        }
                    }
                }
                count++;
            }
            seed=state;
        }
        void ReedsAndShallows(Batch rock,Batch brush)
        {
            Pads(brush);
            Seed(190);
            for(int j=0;j<W*H/3;j++)
            {
                float x=R(1.37f,W-1.37f),z=R(1.37f-H,-1.37f);
                float edge=Field(x,z);
                if(edge<-2.08f||edge>1.396f||Road(x,z)||Field(x,z,2)<0 || Field(x,z,3)<.84f ||ReserveSpan(x,z,.85f))continue;
                float strength=N(x*.14f,z*.14f)+.47f*N(x*.43f,z*.46f);
                var p=At(x,z,.04f);
                if(edge<-.19f)
                {
                    if(strength<.57f||R()>.47f)continue;
                    float r=R(.098f,.49f);
                    float baseY=Min(p.y,Sea-.044f);
                    p.y=baseY;
                    Boulder(rock,p,r,Max(r*.62f,(Sea-baseY)*R(.48f,1.28f)),C(0x475834));
                    continue;
                }
                if(strength<.75f)continue;
                var species=C(id==13?0xa9d541:id==14?0x89ae54:0x39ac7f);
                for(int i=0;i<5;i++)
                {
                    var v=p+Axis(R()*tau)*R(.015f,.58f);
                    if(Field(v.x,v.z)<.033f||Road(v.x,v.z))continue;
                    v=At(v.x,v.z,.052f);
                    Spray(brush,v,R(.19f,.55f),5,Tint(species,R(.74f,1.22f)),C(0x263e1d));
                }
            }
        }
    }
}

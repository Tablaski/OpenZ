using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        void LavaCascade(Vector3 o, Vector3 dir, float scale, bool split)
        {
            // Fumarole erupting through a broken shelf inside the molten footprint.
            // No rock colliders or gameplay objects. Sloping ribbons continue to the sheet.
            var cliff=new Batch();var flowing=new Batch();
            var across=Vector3.Cross(Vector3.up,dir);
            var red=C(0x7d1403);var gold=C(0xff9812);
            var tone=C(0x615c4c);
            Vector3 U(float f,float y,float s) => o+scale*(f*dir+y*Vector3.up+s*across);
            // The fissure starts between two leaning, eroded horns. Keep the
            // entire shelf in the heat field and leave a trough under both tongues.
            // Carve the tongues into a common sloped apron. Keeping all banks
            // outside the evaluated ribbon edges prevents stones covering the flow.
            for(int k=-5;k<=5;k++)
            {
                float j=Mathf.Abs(k);
                var heel=U(j<2?-1.57f:-.926f,-.89f,k*.71f);
                float rise=j<2?(k==0?4.95f:5.76f):R(6.39f,8.52f);
                Spire(cliff,heel,(j<2?1.12f:R(1.09f,1.34f))*scale,rise*scale,R(0,2.1f),dir*(-.51f*scale)+across*R(-.26f,.26f)*scale);
                if (j<2)continue;
                int side=k<0?-1:1;
                float z=side*(1.99f+(j-2)*.556f);
                for(int l=0;l<=4;l++)
                {
                    float f=-.27f+l*.907f+R(-.28f,.22f);
                    float high=5.54f-.942f*f+R(-.484f,.69f)+.28f*(j-2);
                    var foot=U(f,-.68f,z+(l>0?.31f:.02f)*side);
                    cliff.Stack(foot,high*scale,(j==2?.719f:1.04f)*scale,.545f*scale,6,Tint(tone,R(.59f,1.06f)),true,k*.31f+l);
                    if(l>2)Pebble(cliff,foot+dir*.56f*scale,R(.544f,.79f)*scale,R(1.04f,2.04f)*scale,Tint(tone,R(.56f,1.21f)));
                }
            }
                                                                             
                                                                       
                                                                                          
            float Descend(float a,float b,float at)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,at));
            float Ht(float t,float v)
            {
                float incline=.064f*Mathf.Sin(3.12f*v+1.15f)+.058f*v;
                float s=t+.012f*v;
                float l=Descend(.036f,.152f,s);
                float mid=Descend(.243f+incline,.364f+incline,s);
                float baseSlope=Descend(.51f-.38f*incline,.553f-.38f*incline,s);
                float toe=Descend(.707f,.94f,s+.05f*v);
                return 4.77f-.621f*s-.69f*l-2.02f*mid-1.11f*baseSlope-.684f*toe
                    +.094f*Mathf.Sin(28*s+.13f*v)+.072f*Mathf.Sin(7.23f*s+v)*Mathf.Cos(2*v);
            }
            float Along(float t,float v)=>4.86f*t-.33f+v*.154f*Mathf.Sin(6*t);
            float Tongue(float t)=>.054f+.142f*Mathf.Sin(10*t)-.24f*Mathf.Cos(3.81f*t)+.079f*Mathf.Sin(23*t);
            const int steps=71;
            // Shift the cool lava bed down a few cm. The two flows share its exact
            // profile so a rock rib can crop an edge without slicing up a hot core.
            const int acrossCount=34;
            Vector3[] now=new Vector3[acrossCount+1],last=new Vector3[acrossCount+1];
            for(int j=0;j<=steps;j++)
            {
                float t=j/(float)steps;
                for(int i=0;i<=acrossCount;i++)
                {
                    float v=-1.87f+i*3.74f/acrossCount;
                    float edge=Mathf.Abs(v);
                    float rib=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.11f,1.89f,edge));
                    float ledge=(.164f+.117f*Mathf.Sin(t*19+v*5))*rib;
                    float depth=.142f+R(-.024f,.024f);
                    now[i]=U(Along(t,v),Ht(t,v)-depth+ledge,v);
                    if(j>0&&i>0)
                        cliff.Quad(last[i-1],now[i-1],now[i],last[i],Tint(tone,.561f+.27f*Mathf.PerlinNoise(v*2+12,t*3)));
                }
                var swap=last;last=now;now=swap;
            }
            void Ribbon(bool side)
            {
                var prev=new Vector3[13];var cur=new Vector3[13];
                Color[] ink={C(0x711201),C(0xca2703),C(0xe44c04),C(0xf47905),C(0xff9a0a),C(0xffce44),
                    C(0xffb918),C(0xff9109),C(0xf86600),C(0xda4c01),C(0xd63700),C(0x8c1a01)};
                int start=side?33:0;
                for(int j=start;j<=steps;j++)
                {
                    float t=j/(float)steps;
                    float fork=Descend(.481f,.755f,t);
                    float apron=Descend(.727f,.986f,t);
                    float channel=Tongue(t)-(side?(.022f+.998f*fork+.109f*Mathf.Sin(16*t)*fork):0f);
                    float shelf=1f-Descend(.291f,.319f,t)+Descend(.398f,.495f,t)-Descend(.503f,.519f,t);
                    float radius=side?(.127f+.057f*fork+.043f*Mathf.Sin(28*t)+.168f*apron):(.291f+.137f*shelf+.053f*Mathf.Sin(38*t)+.51f*apron);
                    radius*=R(.903f,1.074f);
                    for(int i=0;i<13;i++)
                    {
                        float s=(i-6)*.16667f,d=Mathf.Abs(s);
                        float v=channel+s*radius+(.072f*Mathf.Sin(37*t+2*s)+R(-.058f,.047f))*d;
                        float crest=Ht(t,v)+.021f*Mathf.Sin(t*29+s*3)+.024f*Mathf.Cos(t*11+s*6);
                        float bevel=.123f*d*d*d*d;
                        float h=Mathf.Max(crest-bevel,-.104f-.076f*d);
                        cur[i]=U(Along(t,v),h+(side?.017f:0),v);
                    }
                    if(j>start)for(int i=0;i<12;i++)
                        {
                            Color s0=Color.Lerp(ink[i],ink[Mathf.Max(0,i-1)],.5f);
                            Color s1=Color.Lerp(ink[i],ink[Mathf.Min(11,i+1)],.5f);
                            flowing.Tri(prev[i],cur[i],cur[i+1],s0,s0,s1);
                            flowing.Tri(cur[i+1],prev[i+1],prev[i],s1,s1,s0);
                        }
                    var reuse=prev;prev=cur;cur=reuse;
                }
            }
            Ribbon(false);if(split)Ribbon(true);
            // Put a hot pool at each toe, offset the fans and fade them into crust.
            void Fan(float f,float v,float span,int n)
            {
                var heart=U(f,-.047f,v);
                Vector3 Petal(int k,float rad,float h)
                {
                    float t=tau*k/n;
                    float size=rad*span*(1+.217f*Mathf.Cos(5*t)+.157f*Mathf.Sin(9*t)+.089f*Mathf.Cos(t*17));
                    return U(f+size*Mathf.Cos(t),h,v+size*1.16f*Mathf.Sin(t));
                }
                for(int i=0;i<n;i++)
                {
                    var a0=Petal(i,.73f,-.131f);var b0=Petal(i+1,.73f,-.131f);
                    var tip=Petal(i,1.31f,-.43f);var far=Petal(i+1,1.31f,-.43f);
                    flowing.Tri(heart,a0,b0,C(0xffde58),gold,C(0xff9e12));
                    flowing.Quad(a0,tip,far,b0,i%5==1?gold:C(0xf03c04),red);
                    if(i%4==2)
                    {
                        var q=Petal(i,.414f,-.115f);
                        Pebble(flowing,q,R(.03f,.074f)*scale,R(.159f,.43f)*scale,C(0xffac20));
                    }
                }
            }
            Fan(4.32f,.16f,1.12f,39);
            if(split)Fan(4.308f,-.857f,.78f,31);
            Plume(U(.54f,4.6f,.02f),2.3f*scale,4.1f*scale,.38f,.37f);
            Plume(U(4.1f,.08f,-.13f),3.7f*scale,3.8f*scale,.32f,.42f);
            // Both streams penetrate the field. No flat emissive geometry at the waterline.
            for (int j=0;j<24;j++)
            {
                float depth=R(.047f,.195f);
                var p=U(R(3.54f,5.27f),-.423f,R(-1.33f,1.37f));
                if(j%4==0)p+=across*scale;
                Pebble(cliff,p,R(.066f,.208f)*scale,(.15f+depth)*scale,Tint(tone,R(.36f,.88f)));
            }
            Flush(cliff,"Dolerite outcrop",Surface("cliff outflow",1.3f));
            Flush(flowing,"Lava cascade",Surface("molten stream",6),false);
        }
    }
}

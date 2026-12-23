using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        // Distance to the footprint and ends of the original decks. In particular
        // there are no new props between either ferrybank and its entry lamps.
        bool ReserveSpan(float x,float z,float margin)
        {
            if(id==9 && OpenZ.Sim.ZIceRun.Near(x,z,margin))return true;
            foreach(var o in map.objects)
            {
                if(o.kind!="building:bridge_vert"&&o.kind!="building:bridge_horz")continue;
                bool v=o.kind=="building:bridge_vert";
                float u=x-2*o.x,w=-z-2*o.y;
                float along=v?w:u,across=v?u:w;
                if(across>=-margin&&across<8+margin&&along>=-margin-1&&along<11+o.extra_links*2+margin)return true;
            }
            return false;
        }
        // Collect real heights as the border mesh is created. Cold tree trunks
        // embed below each sloping cap. No ferns or conifers on guessed elevations.
        float[] ridgeHeight;
        float Lip(float x,float z)
        {
            if(ridgeHeight==null)return -20;
            int u=(int)Floor(x*.5f),w=(int)Floor(-z*.5f);
            if(u<0||w<0||u>=map.width||w>=map.height)return -20;
            return ridgeHeight[u+w*map.width];
        }

        // Keep the command target visible under ordinary oblique cameras.
        // Match the random sequence so moving one tree won't reshuffle a level.
        float TreeScreen(Vector3 p,float height)
        {
            foreach(var o in map.objects)
            {
                if(!o.kind.StartsWith("vehicle:",System.StringComparison.Ordinal)
                   && !o.kind.StartsWith("cannon:",System.StringComparison.Ordinal))continue;
                float dx=p.x-2*o.x-1.93f,dz=p.z+2*o.y+1.93f;
                float d=dx*dx+dz*dz;
                if(d>179)continue;
                height=Min(height,Max(1.41f,.447f*(Sqrt(d)-1.04f)));
            }
            return height;
        }
        void ShoulderForests(Batch banks,Batch twigs,Batch detail)
        {
            int trees=0;
            bool spring=id==12;
            int attempts=wall?259:stationNorth?245:319;
            int ceiling=wall?33:stationNorth?51:spring?98:71;
            // Group plants around cove mouths and the cold side of a cliff.
            for(int j=0;j<attempts&&trees<ceiling;j++)
            {
                float x=R(7,W-7),z=R(7-H,-7);
                if(Min(Field(x,z),Field(x,z,2))>(wall?5.7f:spring?4.8f:3.72f))continue;
                if(Field(x,z,3)<3.2f||ReserveSpan(x,z,4.35f))continue;
                int count=(int)R(2,spring?6:5);
                var axis=Axis(R()*tau);
                var p=P(x,0,z);
                int local=0;
                for(int k=0;k<count;k++)
                {
                    Vector3 q=p+axis*(k-(count-1)*.5f)*R(2.03f,3.8f)+Axis(R()*tau)*R(.01f,1.96f);
                    if(!Dry(q.x,q.z,1.08f)||Field(q.x,q.z,3)<3.9f||ReserveSpan(q.x,q.z,4.58f)||!Quiet(q,spring?4.6f:4.89f))continue;
                    q=At(q.x,q.z,.23f);
                    float h=R(3.35f,spring?7.46f:7.08f);
                    if(!ClearNear(q,2.66f))continue;
                    h=TreeScreen(q,h);
                    Model((k&1)==0?"pineA":"pineB",q,h,R(-180,180),true,true);
                    trees++;local++;
                    for(int i=0;i<5;i++)
                    {
                        var loc=q+Axis(R()*tau)*R(.22f,1.47f);
                        if(Field(loc.x,loc.z)<.38f||Road(loc.x,loc.z)||Drive(loc.x,loc.z,.46f))continue;
                        loc=At(loc.x,loc.z,.078f);
                        Boulder(banks,loc,R(.21f,.54f),R(.19f,.43f),C(spring?0x664c39:0x9ca5c3));
                        Spray(detail,loc,R(.43f,1.23f),7,C(spring?0xf9aa2f:0xf5f8ff),C(spring?0x764527:0x364554));
                    }
                }
                if(local>0&&spring)
                {
                    for(int k=0;k<57;k++)
                    {
                        var q2=p+axis*R(-4,4)+Axis(tau*R())*R(.31f,2.3f);
                        if(!Dry(q2.x,q2.z,.31f)) continue;
                        q2=At(q2.x,q2.z,-.042f);
                        var dir=Axis(R()*tau)*R(.071f,.238f);
                        var side=Vector3.Cross(Vector3.up,dir)*.53f;
                        detail.Tri(q2-dir,q2+side,q2+dir,C(k%2==0?0xf29a16:0xb3550f));
                    }
                }
            }
        }
        bool stationNorth=>id==11;
        bool Quiet(Vector3 point,float radius)
        {
            foreach(var o in map.objects)
            {
                if(o.kind=="map_item:rock"||o.kind.StartsWith("building:"))continue;
                var d=P(2*o.x+1,0,-2*o.y-1)-point;
                if(d.x*d.x+d.z*d.z<radius*radius)return false;
            }
            return true;
        }

        // A marker line sets the height of the station ledges. Fixed scenery only
        // so shots can still knock the caps off every destructible wall segment.
        void SnowFences(Batch posts,Batch glints)
        {
            int n=0;
            for(int edge=0;edge<4;edge++)
            {
                bool north=edge<2; float side=edge%2==0?1:-1;
                float max=north?W:H;
                float depth=north?H:W;
                Vector3 Dir(float u,float d)=>north?P(u,0,-d):P(d,0,-u);
                for(int i=10;i<max-8;i+=2)
                {
                    float d=side>0?5:depth-5;
                    var a=Dir(i+1,d);
                    if(Lip(a.x,a.z)<2.05f)continue;
                    int run=0;
                    while(run<9&&i+run*2<max-6)
                    {
                        var b=Dir(i+1+2*run,d);
                        if(Lip(b.x,b.z)<1.9f)break;
                        run++;
                    }
                    if(run<5)continue;
                    Vector3 last=Vector3.zero;
                    for(int k=0;k<run;k+=2)
                    {
                        var p=Dir(i+2*k+1,d);
                        p.y=Lip(p.x,p.z)-.41f;
                        var top=p+Up(1.71f);
                        posts.Stack(p,1.89f,.089f,.07f,5,C(0x5c4641));
                        if(k!=0)
                        {
                            posts.Rail(last,top,.09f,.089f,C(0x553735));
                            posts.Rail(last-Up(.48f),top-Up(.48f),.059f,.061f,C(0x766050));
                        }
                        if(k==0||k>=run-2)Beacon(posts,glints,p,1.97f,true);
                        if(k==2&&n%2==0)Sock(posts,p,north?Vector3.right:Vector3.forward);
                        last=top;
                    }
                    i+=2*run+4;
                    if(++n>=14)return;
                }
            }
        }

        // Opaque snow in contact with stone. Breaking one pillar also removes
        // its cap and icicles because this mesh is parented to the actual pillar.
        void Cap(Batch b,Vector3 lid,Vector3 half)
        {
            float depth=Min(.30f,.11f*half.y+.094f);
            var peak=lid+Up(depth);
            float a=R()*tau;
            float size=Min(half.x,half.z);
            Vector3 U(int i)
            {
                float k=tau*i/10f;
                return lid+Axis(k)*((.82f+.069f*Sin(3*k+a)+.051f*Cos(5*k))*size);
            }
            var crest=C(id==12?0xfde5c8:0xe9f3ff);
            var shade=C(id==12?0xe8c69b:0x8db6ce);
            for(int j=0;j<10;j++)
            {
                var a0=U(j);var a1=U(j+1);
                var e0=Vector3.Lerp(a0,peak,.25f)+Up(depth*.46f);
                var e1=Vector3.Lerp(a1,peak,.25f)+Up(depth*.46f);
                b.Tri(peak,e1,e0,crest);
                b.Quad(a0,e0,e1,a1,shade,crest);
                b.Quad(a0-Up(.264f),a0,a1,a1-Up(.264f),shade);
            }
        }
    }
}

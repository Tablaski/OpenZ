using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        Batch trunks,needles;
        // A second broken snow line. Use the existing textured alpine
        // meshes, fitted at the foot before they are drawn. Do not disturb
        // the deterministic pine, bank and ice placement stream.
        void ForeRange()
        {
            uint saved=seed; Seed(378);
            for (int face=0; face<4; face++)
            {
                Vector3 along=Axis(-face*PI*.5f),outward=Axis((1-face)*PI*.5f);
                Vector3 edge=face==0?Vector3.zero:face==1?P(W,0,0):face==2?P(W,0,-H):P(0,0,-H);
                float length=face%2==0?W:H;
                float phase=R(0,tau);
                for(float at=R(-27f,0f);at<length+19f;at+=R(24,43))
                {
                    float reach=49f+10*Sin(at*.086f+phase)+R(-5,5);
                    Vector3 foot=edge+along*at+outward*reach-Up(R(2.6f,5.75f));
                    Model(R()<.46f?"massifA":"massifB",foot,R(62f,105f),R(0,360),false);
                }
            }
            seed=saved;
        }
        void North()
        {
            Seed(70);
            var frozen=new Batch();
            trunks??=new Batch();needles??=new Batch();
            var rubble=new Batch();var glints=new Batch();
            bool autumn=id==12;
            bool station=id==11;
            if(!wall)
            {
                foreach(var k in new[]{0,1,2,3})
                {
                    Vector3 axis=Axis(-k*PI*.5f);
                    Vector3 outDir=Axis((1-k)*PI*.5f);
                    Vector3 start=k==0?Vector3.zero:k==1?P(W,0,0):k==2?P(W,0,-H):P(0,0,-H);
                    float length=k%2==0?W:H;
                    for(float i=-75;i<length+75;i+=R(69,113))
                    {
                        Vector3 baseP=start+axis*i+outDir*R(70,113)-Up(R(4.6f,9f));
                        Model(R()<.5f?"massifA":"massifB",baseP,R(146,208),R(0,360),false);
                    }
                    for(float i=-4;i<length;i+=R(17,34))
                    {
                        var loc=start+axis*i+outDir*R(18,33);
                        Model(i<length*.5f?"ridge":"blueIce",loc-Up(R(2.4f,5.72f)),R(21,46),R(0,360),false);
                    }
                    for(float i=2;i<length;i+=R(5,14))
                    {
                        var p=start+axis*i-outDir*R(5.2f,9.3f);
                        if(Field(p.x,p.z,1)>-.6f||Field(p.x,p.z,3)<3)continue;
                        float ground=Lip(p.x,p.z); if(ground<=0)continue;
                        var q=P(Floor(p.x*.5f)*2+1,ground-.509f,1-Floor(-p.z*.5f)*2-2);
                        if(autumn)continue;
                        else Model(i%8<3?"pineA":"pineB",q,R(4.5f,8.5f),R(0,360),true,true);
                    }
                }
            }

            // Place ice only in water. Frost is densest on the sheltered side of
            // inlets. During the thaw, use earth, sedge and small warm springs.
            for(int j=0;j<W*H/3;j++)
            {
                float x=R(.36f,W-.36f),z=R(-H+.36f,-.36f);
                float shore=Field(x,z);
                if(shore>4.5f||ReserveSpan(x,z,2.7f)||Field(x,z,3)<1.17f||Field(x,z,1)<.13f||Road(x,z))continue;
                float patch=N(x*.22f,z*.22f);
                if(shore<-.48f)
                {
                    if(shore< -1.42f && patch>.64f && R()<(station?.026f:.125f) && !autumn)
                    {
                        Vector3 q=P(x,wall?-.24f:Sea-.14f,z);
                        if(!ClearNear(q,4.76f))continue;
                        Model(R()>.52f?"floe":"shelf",q,Min(4,-shore*1.21f)*R(.69f,1.08f),R(0,360),false);
                    }
                    else if(shore> -2.37f && patch>.41f && R()<(autumn?.33f:.71f))
                    {
                        for(int k=0;k<6;k++)
                        {
                            float t=k==0?R(.34f,.78f):R(.062f,.27f);
                            var q=P(x,Sea-.067f,z)+Axis(R()*tau)*R(.22f,.81f);
                            Boulder(autumn?rubble:frozen,q,t,.08f+t*R(.12f,.44f),Tint(C(autumn?0x655445:wall?0xa9bbc0:0xaed4df),R(.84f,1.13f)));
                        }
                    }
                    continue;
                }
                if(shore<.2f||Field(x,z,2)<.3f)continue;
                if(patch>.61f&&R()<.10f&&shore>1.3f&&Field(x,z,3)>4)
                {
                    var q=At(x,z,.12f);
                    if(Drive(x,z,1.08f)||!Quiet(q,4.76f)||!ClearNear(q,6.25f))continue;
                    if(!autumn&&!wall)Model(R()>.37f?"pineA":"small",q,TreeScreen(q,R(2.34f,4.09f)),R(0,360),true,true);
                }
                if(patch>.44f&&shore<1.6f&&!Drive(x,z,.44f))
                {
                    Vector3 p=At(x,z,.043f);
                    if(R()>.78f)Boulder(rubble,p,R(.12f,.51f),R(.15f,.42f),C(autumn?0x967153:0xa6a7af));
                    else Spray(needles,p,R(.21f,.54f),7,C(autumn?0xb0862e:0xf1f6fc),C(autumn?0x594129:0x70849b));
                }
            }
            if(wall)Moraine(rubble,needles,frozen);
            int accents=wall?3274:autumn?2475:886;
            for(int j=0;j<accents;j++)
            {
                float x=R(5,W-5),z=R(5-H,-5);
                if(!Dry(x,z,.47f)||ReserveSpan(x,z,2.48f)||Field(x,z,3)<1.75f) continue;
                float density=N(x*.1f,z*.1f);
                if(Field(x,z,2)>2.17f&&density<.64f)continue;
                Vector3 p=At(x,z,.044f);
                {
                    if(R()<.075f) Model("berries",p,R(.98f,1.75f),R(0,359),false);
                    for(int t=0;t<3;t++)
                    {
                        var a=p+Axis(R(0,tau))*R(.04f,1.00f);
                        Spray(needles,a,R(.16f,.69f),8,C(autumn?0xcc883a:0xebf4ff),C(autumn?0x65402d:0x768598));
                    }
                }
            }

            if(autumn)
            {
                // Warm water and drifting steam mark the only unfrozen pocket.
                for(int j=0;j<8304;j++)
                {
                    float x=R(0,W),z=R(-H,0);
                    if(Field(x,z)>-.92f||Field(x,z,1)<1.28f)continue;
                    Vector3 source=P(x,Sea+.41f,z);
                    if(!ClearNear(source,7.63f))continue;
                    Plume(source,R(1.54f,2.98f),1);
                }
            }
            else if(station)
            {
                // Low snow stakes alternate sides of each clear run. Switchbacks
                // remain open so units, rally markers and blast damage read cleanly.
                for(int y=3;y<map.height-2;y++)for(int x=3;x<map.width-2;x++)
                {
                    float a=2*x+1,b=-2*y-1;
                    if(!Road(a,b)||R()>.23f)continue;
                    var dir=Road(a-2,b)&&Road(a+2,b)?Vector3.forward:Vector3.right;
                    var q=P(a,0,b)+dir*(R()<.5f?1:-1)*3.11f;
                    if(ReserveSpan(q.x,q.z,4.49f)||!Dry(q.x,q.z,.6f)||!Quiet(q,2.63f)||!ClearNear(q,15.75f))continue;
                    Beacon(trunks,glints,At(q.x,q.z),1.37f,true);
                }
                Gates((p,d,u)=>{
                    Beacon(trunks,glints,p,1.81f,true);
                    if(Vector3.Dot(d,Vector3.right+Vector3.back)>0)
                    {
                        var at=p+u*.36f-d*2.35f;
                        if(Dry(at.x,at.z,.27f))Sock(trunks,at,d);
                    }
                });
            }
            if(!wall&&!autumn)
            {
                for(int i=1;i<290;i++)
                {
                    float x=R(8,W-8),z=R(-H+8,-8);
                    if(!Dry(x,z,1.13f)||ReserveSpan(x,z,3.98f)||Field(x,z,2)>2.12f)continue;
                    if(!ClearNear(P(x,0,z),13.3f))continue;
                    Model(R()>.56f?"boulders":"drift",At(x,z,.12f),R(1.37f,2.37f),R(0,360));
                }
            }
            Seed(73);
            if(autumn)AutumnGrove(needles,rubble);else ShoulderForests(rubble,trunks,needles);
            if(station)SnowFences(trunks,glints);
            if(id==9)CrossingRails(trunks,frozen);
            Cornices(frozen,rubble);
            WindCornices(rubble);
            if(wall){RockGarden(rubble,needles);ReplaceLobes(rubble,frozen);TidalShelves(rubble,frozen);}
            if(station||id==9)ThawHoles(frozen,rubble);
            if (!wall) ForeRange();
            FlushScenery(rubble,"Terminal moraine",cliff,false);
            FlushScenery(frozen,"Drift ice",ice,false);
            FlushScenery(trunks,"Watch markers",trim);
            FlushScenery(needles,"Windbreak",leaf,autumn);
            FlushScenery(glints,"Path lights",lamp,false);
            trunks=needles=null;
        }
        Vector3 RailIn(int x,int y)
        {
            if(x<1||y<1||x>=map.width-1||y>=map.height-1||
                map.ClassAt(x,y)!=OpenZ.Sim.ZClass.Impassable)return Vector3.zero;
            if(map.ClassAt(x+1,y)==OpenZ.Sim.ZClass.Road)return Vector3.right;
            if(map.ClassAt(x-1,y)==OpenZ.Sim.ZClass.Road)return Vector3.left;
            if(map.ClassAt(x,y+1)==OpenZ.Sim.ZClass.Road)return Vector3.back;
            if(map.ClassAt(x,y-1)==OpenZ.Sim.ZClass.Road)return Vector3.forward;
            return Vector3.zero;
        }
        // Only fixed campaign shoulders that face a road. Short weathered
        // girder spans with a continuous, wind-scoured, hand-width snow lip.
        // Cliffs, breakable rocks, collision and the traffic lane stay separate.
        void CrossingRails(Batch steel,Batch snow)
        {
            Color baseTone=C(0x485867),edge=C(0x708997),iron=C(0x293d4b),marker=C(0xf7a838);
            for(int y=1;y<map.height-1;y++)for(int x=1;x<map.width-1;x++)
            {
                var face=RailIn(x,y);
                if(face==Vector3.zero)continue;
                var along=Vector3.Cross(Vector3.up,face);
                int dx=(int)along.x,dy=-(int)along.z;
                if(RailIn(x-dx,y-dy)==face)continue;
                int cells=1;
                while(RailIn(x+cells*dx,y+cells*dy)==face)cells++;
                var start=P(2*x+1,0,-2*y-1)+face*.31f-along*.98f;
                float length=cells*2-.04f;
                var mid=start+along*(length*.5f);
                // Return the sill down into the ice so there is no row of
                // individual hexagonal snow plinths in front of the girder.
                steel.Box(mid-Up(.181f)-face*.146f,along*(length*.5f),Up(.294f),face*.477f,iron);
                steel.Box(mid+Up(.114f)-face*.145f,along*(length*.5f),Up(.049f),face*.501f,edge);
                steel.Box(mid+Up(.278f),along*(length*.5f),Up(.225f),face*.304f,baseTone);
                steel.Box(mid+Up(.839f),along*(length*.5f),Up(.089f),face*.189f,iron);
                steel.Box(mid+Up(.908f),along*(length*.5f),Up(.047f),face*.213f,edge);
                int bays=CeilToInt(length/3.6f);
                for(int j=0;j<=bays;j++)
                {
                    bool end=j==0||j==bays;
                    var centre=start+along*Lerp(.15f,length-.15f,(float)j/bays);
                    steel.Box(centre+Up(.638f),along*(end?.145f:.105f),Up(.317f),face*.244f,baseTone);
                    steel.Box(centre+Up(.516f),along*.156f,Up(.058f),face*.272f,edge);
                    if(!end)continue;
                    steel.Box(centre+Up(.722f),along*.152f,Up(.083f),face*.254f,marker);
                    steel.Box(centre+Up(.968f),along*.172f,Up(.042f),face*.261f,iron);
                }
                int steps=cells*7;
                int ix=snow.v.Count;
                for(int k=0;k<=steps;k++)
                {
                    var p=start+along*(length*k/steps);
                    float dust=N(p.x*.716f,p.z*.716f);
                    float wide=.173f+.053f*dust;
                    float h=Smooth(0,2,Min(k,steps-k))*(.044f+.146f*dust);
                    for(int j=-2;j<=2;j++)
                    {
                        float w=j*.5f;
                        var normal=(Vector3.up+face*(w*w*w*1.52f)).normalized;
                        var at=p+face*(w*wide+.019f*Sin(k*.61f));
                        float lift=.951f+h*(1-w*w*.71f)-.061f*w*w*w*w;
                        snow.Push(at+Up(lift),normal,Color.Lerp(C(0xe9f5ff),C(0x88afcb),w*w*w*w),new Vector2(0,1-.28f*w*w));
                        if(j==-2||k==0)continue;
                        int t=ix+5*k+j-4;
                        snow.QuadIds(t,t+1,t+6,t+5);
                    }
                }
            }
        }
        void Sock(Batch bars,Vector3 p,Vector3 axis)
        {
            bars.Rail(p-Up(.3f),p+Up(3.74f),.09f,.09f,C(0x505969));
            var h=p+Up(3.58f);
            var cloth=new Batch();
            for(int j=0;j<7;j++)
            {
                float t=j/7f;
                Color c=C(j%2==0?0xff650e:0xfff0cc);
                for(int i=0;i<8;i++)
                {
                    Vector3 Edge(int index,float s)=> new Vector3(s*1.65f,-.61f*s*s+Cos(index*PI*.25f)*(.34f-s*.18f),Sin(index*PI*.25f)*(.34f-s*.18f));
                    cloth.Quad(Edge(i,t),Edge(i+1,t),Edge(i+1,t+1f/7),Edge(i,t+1f/7),c);
                }
            }
            var go=Flush(cloth,"Air sock",trim,false);
            go.transform.position=h;pendants.Add(go.transform);
        }
        void Fringe(Batch b,Vector3 lid,Vector3 radius)
        {
            float angle=R(0,tau);
            int n=(int)R(8,16);
            for(int j=0;j<n;j++)
            {
                var outDir=Axis(angle+j*.151f);
                var p=lid+new Vector3(radius.x*outDir.x,0,radius.z*outDir.z)*.866f-Up(R(.065f,.249f));
                float h=R(.44f,1.624f)*Min(1,radius.y);
                var foot=p+outDir*.138f;
                b.Rail(p-outDir*.46f,foot,.208f,.15f,C(0x76b8ce));
                b.Stack(foot-Up(h),h,.018f,R(.068f,.157f),5,Tint(C(0x60b5e3),R(.69f,1.13f)),true,angle);
            }
        }
    }
}

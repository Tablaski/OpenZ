using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    public sealed partial class OzFrontier
    {
        void Jetty(Batch work,Batch concrete,Vector3 start,Vector3 u,Vector3 n,float span,int k)
        {
            // These aprons support the entire ruin including the fires at its feet.
            // Rack bays stop at the edge of the real field and never block navigable land.
            var middle=start+u*(span*.5f);
            work.Box(middle+n*13.9f-Up(1.37f),u*(span*.5f+6),Up(1.34f),n*13.91f,C(0x443d35));
            // The ring of ruins used to run beyond the physical quay. Tie each
            // silhouette to the same rubble berm all the way around the port.
            uint saved=seed;
            // No straight shelf can show behind the final row of broken towers.
            // Overlapping runs of collapsed floor end at different depths.
            for(float s=-66;s<span+66;s+=R(6.6f,12.41f))
            {
                var slab=start+u*s;
                float breadth=R(8.39f,14.31f);
                float lip=R(86.1f,96.7f);
                var hue=Tint(C(0x1b1d21),R(.53f,.814f));
                var longAxis=u*breadth+n*R(-4.3f,3.8f)+Up(R(-.38f,.26f));
                concrete.Box(slab+n*((lip+21)*.5f)-Up(3.4f),longAxis,Up(3.47f),n*((lip-21)*.5f),hue);
                for(int j=0;j<4;j++)
                {
                    float reach=R(52,lip);
                    var foot=slab+u*R(-breadth,breadth)+n*reach;
                    var cross=u*R(2.6f,7.36f)+n*R(-1.48f,1.11f)+Up(R(-2.01f,2.0f));
                    float half=R(.9f,4.73f);
                    concrete.Box(foot+Up(half-2.14f),cross,Up(half+1.72f),n*R(3.91f,7.48f),Tint(hue,R(.66f,1.28f)));
                }
            }
            seed=saved;
            for(float i=-36;i<span+42;i+=R(6.6f,13.3f))
            {
                var basePos=start+u*i+n*R(44,55);
                var dir=u*R(7.84f,12.33f);
                var r=R(5.1f,11.38f);
                var tone=Tint(C(0x493b33),R(.68f,1.14f));
                concrete.Box(basePos+Up(.49f*r-1.6f),dir,Up(.5f*r+1),n*R(7.86f,14.4f),tone);
                for(int j=0;j<3;j++)
                {
                    float height=r*R(.31f,1.16f);
                    var centre=basePos+dir*(j-1)*.68f-n*R(5,11);
                    var axis=u*R(3.08f,5.08f)+Up(R(-.62f,.72f));
                    concrete.Box(centre+Up(height*.5f-1.16f),axis,Up(height*.5f+.63f),n*R(4.01f,7.77f),Tint(tone,R(.75f,1.27f)));
                }
            }
        }
        void QuayCargo(Batch work,Batch concrete,Vector3 start,Vector3 u,Vector3 n,float span,
            System.Collections.Generic.List<(Vector3 centre,float radius)> camps)
        {
            for(float i=2;i<span-2;i+=R(11.6f,19.7f))
            {
                if(R()>.77f)continue;
                var anchor=start+u*i+n*2.08f;
                int count=(int)R(1,3.87f);
                for(int q=0;q<count;q++)
                {
                    var c=anchor+u*(q*4.18f-1.6f);
                    var a=R(-.12f,.12f);
                    var t=u*Cos(a)+n*Sin(a);var l=-u*Sin(a)+n*Cos(a);
                    // Test the rotated lid and front trim against each hearth.
                    // Move a conflicting bay, including trim and loose masonry,
                    // into the clear strip between the stacks and shed line.
                    foreach(var camp in camps)
                    {
                        var d=camp.centre-c;
                        float dx=Max(0f,Abs(DotFlat(d,t))-2.04f);
                        float dz=Max(0f,Abs(DotFlat(d,l))-.95f);
                        if(dx*dx+dz*dz>=camp.radius*camp.radius)continue;
                        c+=n*3.9f;
                        break;
                    }
                    var oxide=C(q%3==0?0x8c4129:q%3==1?0x536768:0x857453);
                    float h=R(1.37f,2.53f);
                    work.Box(c+Up(h*.5f-.031f),t*1.99f,Up(.5f*h),l*.893f,oxide);
                    work.Box(c+Up(h-.08f),t*2.04f,Up(.059f),l*.927f,Tint(oxide,.67f));
                    for(int j=0;j<17;j++)
                        work.Box(c+t*(j*.229f-1.831f)-l*.9f+Up(h*.51f),t*.037f,Up(h*.41f),l*.036f,Tint(oxide,.632f));
                    work.Box(c+t*.66f-l*.916f+Up(h*.58f),t*.32f,Up(.124f),l*.034f,C(0xcbc3ab));
                    if(q!=0)continue;
                    for(int j=0;j<3;j++)
                    {
                        var a0=c+t*R(-1.26f,1.26f)-l*1.24f;
                        concrete.Box(a0+Up(.058f),t*.21f,Up(.107f),l*.16f,C(0x5c4d43));
                    }
                }
            }
        }

        void Wreckage(Batch b,Batch burnt,Batch lampFire)
        {
            Seed(719);
            int stacks=0;
            // Piles of broken tile and edge beacons at existing impassable corners.
            // The dark rubble leaves clean, contrasting room for the original units.
            for(int j=0;j<W*H/5;j++)
            {
                float x=R(5,W-5),z=R(5-H,-5);
                float coast=Field(x,z);
                float voids=Field(x,z,2);
                if(coast<1.38f||Field(x,z,3)<1.9f || voids<.78f || Road(x,z) || ReserveSpan(x,z,1.92f))continue;
                bool backing=voids<2.74f;
                float field=N(x*.17f,z*.17f);
                var p=At(x,z);
                if(field>.64f&&R()<.21f)
                {
                    var u=Axis(PI*.5f*Round(R(0,4))+R(-.45f,.45f));var n=Vector3.Cross(u,Vector3.up);
                    for(int i=0;i<5;i++)
                    {
                        float size=R(.082f,.37f);
                        var chip=p+Axis(R(0,tau))*R(.07f,.54f);
                        burnt.Box(chip+Up(.012f),u*size,Up(.022f+size*.14f),n*size*.43f,C(R()>.64f?0x93492b:0x69625a));
                    }
                }
                if(stacks>=28||!(backing||coast<3.19f)||R()>.29f||!Quiet(p,4)||!ClearNear(p,12f))continue;
                stacks++;
                float orientation=R(-.16f,.16f)+PI*.5f*Round(R(0,4));
                var along=Axis(orientation);var depth=Vector3.Cross(along,Vector3.up);
                if(stacks%5==1 && field>.41f)
                {
                    Camp(b,lampFire,p,.78f);
                    for(int t=0;t<3;t++)
                    {
                        var beam=p-along*.82f+depth*(.08f+.23f*t);
                        b.Box(beam+Up(.12f),along*.12f,Up(.12f),depth*.47f,C(0x493a30));
                    }
                    continue;
                }
                // A crushed container, stopped short of all road, route and spawn margins.
                var probe=along*1.97f;
                bool room=backing && stacks%3==1 && !Road(p.x+probe.x,p.z+probe.z)&&!Road(p.x-probe.x,p.z-probe.z);
                if(room&&Dry(p.x-probe.x,p.z-probe.z,.55f)&&Dry(p.x+probe.x,p.z+probe.z,.55f))
                {
                    Color rust=C(stacks%2==0?0xa35b37:0x516366);
                    b.Box(p+Up(.31f),along*1.95f,Up(.36f),depth*.668f,rust);
                    for(int rib=0;rib<15;rib++)
                        b.Box(p+Up(.668f)+along*(rib-7)*.247f,along*.029f,Up(.044f),depth*.62f,Tint(rust,.61f));
                    b.Box(p+depth*.676f+Up(.371f),along*.427f,Up(.126f),depth*.036f,C(0xb49861));
                    continue;
                }
                // Rusting service bundles and timber skids below infantry shoulder height.
                for(int t=-1;t<=1;t++)
                {
                    b.Box(p+along*t*.634f+Up(.04f),along*.11f,Up(.069f),depth*.57f,C(0x44322a));
                    for(int e=0;e<2;e++)
                        b.Box(p+depth*(t*.376f+e*.182f)+Up(.143f),along*.785f,Up(.031f),depth*.076f,C(0x8e6d50));
                }
                for(int t=0;t<4;t++)
                {
                    var a=p+depth*(t*.246f-.38f)+Up(.276f);
                    b.Rail(a-along*.907f,a+along*.898f,.211f,.217f,C(t%2==0?0x94452c:0x6a4c38));
                }
                for(int t=-1;t<=1;t+=2)
                    b.Box(p+along*(t*.47f)+Up(.381f),along*.045f,Up(.019f),depth*.503f,C(0x282624));
            }
        }
    }
}

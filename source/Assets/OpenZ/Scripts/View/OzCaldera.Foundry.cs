using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzCaldera
    {
        static readonly Color girders=C(0x443446), machined=C(0x735460), trim=C(0xa48671);
        struct Bucket
        {
            public Transform hanger;
            public Vector3 a, b;
            public float t, yaw, atStart, atEnd;
        }
        readonly List<Bucket> trolleys = new List<Bucket>();
        static Vector3 Wire(Vector3 a, Vector3 b, float t)
        {
            return Vector3.LerpUnclamped(a,b,t)-Up(t*(1f-t)*9.4f);
        }
        public void RunCable(float seconds)
        {
            for(int i=0;i<trolleys.Count;i++)
            {
                var car=trolleys[i];
                // Every span covers the same time and has the same phase at its pulleys.
                // Its outgoing ladle therefore arrives on the next span at the same point.
                float t=Mathf.Repeat(car.t+seconds*.035f,1f);
                car.hanger.localPosition=Wire(car.a,car.b,t);
                if (car.atStart!=0 && t<.055f)
                    car.hanger.localRotation=Quaternion.Euler(0,car.yaw+car.atStart*(1-t/.055f),0);
                else if (car.atEnd!=0 && t>.945f)
                    car.hanger.localRotation=Quaternion.Euler(0,car.yaw+car.atEnd*((t-.945f)/.055f),0);
                else if(car.atStart!=0 || car.atEnd!=0)
                    car.hanger.localRotation=Quaternion.Euler(0,car.yaw,0);
            }
        }

        GameObject BucketMaster()
        {
            var b=new Batch();
            b.Box(Up(-.11f),1.2f,.36f,.51f,iron);
            b.Box(Up(-.88f),.21f,1.66f,.32f,steel);
            b.Box(Up(-1.63f),3.38f,.17f,.29f,iron);
            for(int k=-1;k<=1;k+=2)
            {
                b.Box(P(k*1.52f,-2.36f,0),.28f,1.58f,.33f,iron);
                b.Box(P(k*1.58f,-3f,0),.56f,.62f,.72f,machined);
            }
            b.Stack(Up(-3.85f),1.36f,1.24f,1.61f,10,iron,false);
            b.Stack(Up(-3.88f),.23f,1.32f,1.36f,10,steel,false);
            b.Stack(Up(-2.61f),.18f,1.68f,1.68f,10,trim,true);
            b.Stack(Up(-2.45f),.061f,1.45f,1.21f,10,Gleam(C(0xff7310),.12f));
            b.Stack(Up(-4f),.36f,1.24f,1.31f,10,Gleam(C(0xff5711),.2f));
            for (int k=0;k<8;k++)
            {
                var n=Axis(k*tau/8);
                b.Rail(n*1.29f-Up(3.72f),n*1.6f-Up(2.57f),.075f,.094f,steel);
            }
            return Flush(b,"Ladle",metal,false);
        }

        void Kiln(Batch b, Batch fire, Vector3 p, Vector3 right, Vector3 outDir, float ht, float s)
        {
            void Pillar(float y,float height,float r,float r1,Color tint,bool top=true) =>
                b.Stack(p+Up(ht*y),height*ht,s*r,s*r1,12,tint,top);
            Pillar(0,.27f,1.17f,1f,ironDark);
            Pillar(.25f,.095f,1.09f,1.08f,machined);
            Pillar(.37f,.327f,.82f,.47f,ironDark);
            fire.Stack(p+Up(ht*.337f),ht*.345f,s*1.04f,s*.590f,16,C(0xff5907),false);
            for(int i=0;i<12;i++)
            {
                var n=Axis(i*tau/12);var t=Vector3.Cross(n,Vector3.up);
                var a=p+n*s*1.099f+Up(ht*.325f);var z=p+n*s*.66f+Up(ht*.695f);
                var u=(z-a).normalized;
                b.Box((a+z)*.5f,t*s*.107f,(z-a)*.5f,Vector3.Cross(t,u)*s*.083f,iron);
            }
            Pillar(.32f,.048f,1.18f,1.18f,steel);
            Pillar(.68f,.08f,.73f,.72f,iron);
            Pillar(.76f,.136f,.58f,.51f,girders);
            Pillar(.885f,.022f,.76f,.76f,machined);
            Pillar(.904f,.06f,.46f,.28f,iron);
            Pillar(.96f,.075f,.27f,.27f,ironDark);
            Plume(p+Up(ht*1.028f),14.9f,21.8f,.77f,.94f);
            Plume(p-outDir*(s*1.022f)+Up(ht*.397f),s*3.82f,ht*.664f,1,.577f);
            fire.Stack(p+Up(ht*1.034f),.12f,s*.204f,s*.235f,12,hot);
            b.Stack(p+Up(.898f*ht),1.34f,.78f*s,.78f*s,12,iron,false);
            for(int k=0;k<12;k++)
            {
                var n=Axis((k+.5f)*tau/12);var t=Vector3.Cross(n,Vector3.up);
                var a=p+.556f*s*n+Up(.816f*ht);
                fire.Box(a,n*.32f,Up(.0174f*ht),t*s*.074f,k%3==0?C(0xff4910):C(0xe66115));
                for (int q=0;q<2;q++)
                {
                    float alt=q==0?.287f:.725f;
                    var pt=p+Up(alt*ht)+n*s*(q==0?1.09f:.73f);
                    fire.Box(pt,n*.22f,Up(.21f),t*s*.065f,C(0xfd4f12));
                }
            }
            for (int i=-1;i<=1;i+=2)
            {
                var d=right*i;
                for (int j=-1;j<=1;j+=2)
                {
                    var q=p+(d+outDir*.68f*j)*s;
                    b.Rail(q,q-d*s*.32f+Up(ht*.90f),1.33f,1.25f,girders);
                    b.Rail(q+Up(ht*.363f),q-outDir*s*1.36f*j-d*s*.32f+Up(ht*.68f),.45f,.46f,metalTint);
                }
                var pipe=p+outDir*s*.27f+d*s*1.48f;
                float high=ht*R(.73f,1.12f);
                b.Stack(pipe,high,s*.188f,s*.149f,8,iron);
                b.Stack(pipe+Up(high-2.04f),1.2f,s*.174f,s*.173f,8,machined,true);
                fire.Stack(pipe+Up(high-1.6f),.46f,s*.179f,s*.179f,8,hot,false);
                Plume(pipe+Up(high-.67f),10f,16f,.74f,.64f);
                var q2=pipe+Up(ht*.66f);
                b.Rail(q2,q2-d*s*.94f,1.66f,1.73f,iron);
                for(int k=1;k<=4;k++) b.Stack(pipe+Up(high*k*.187f),.55f,s*.203f,s*.205f,8,machined);
                var pl=p+d*.87f*s+Up(ht*.885f);
                b.Box(pl,right*3.1f,Up(1.12f),Vector3.Cross(right,Vector3.up)*3.1f,iron);
                fire.Box(pl-outDir*3.11f,right*1.95f,Up(.16f),Vector3.Cross(right,Vector3.up)*.08f,hot);
            }
        }
        static readonly Color metalTint=C(0x675263);

        void Gantry(Batch b, Batch fire, Vector3 a, Vector3 z)
        {
            var d=(z-a).normalized;
            var side=Vector3.Cross(d,Vector3.up).normalized;
            var roof=Up(3.35f);
            b.Rail(a,z,6,1.22f,iron);
            b.Rail(a+roof,z+roof,5.6f,.51f,ironDark);
            int k=Mathf.Max(1,Mathf.RoundToInt((z-a).magnitude/4.2f));
            for(int j=0;j<k;j++)
            {
                var p0=Vector3.Lerp(a,z,(float)j/k);
                var p1=Vector3.Lerp(a,z,(float)(j+1)/k);
                for (int i=-1;i<=1;i+=2)
                {
                    var s=side*2.56f*i;
                    b.Rail(p0+s,p0+s+roof,.4f,.42f,iron);
                    b.Rail(p0+s+(j%2==0?roof:Vector3.zero),p1+s+(j%2==1?roof:Vector3.zero),.33f,.34f,steel);
                    fire.Box(p0+s+Up(2.7f)+d*1.5f,d*.68f,Up(.116f),side*.085f,hot);
                }
            }
        }

        // A shared 12.5k-triangle, vertex-painted furnace. Its normalized silhouette
        // places the exhaust on the offset duct, and a pipe links to the lower gantry.
        void Smelter(Batch b, Batch fire, Vector3 p, Vector3 right, Vector3 outDir, Material surface, float h)
        {
            var go = new GameObject("Crucible") { hideFlags=HideFlags.DontSave };
            go.transform.SetParent(scenery.transform,false);
            var rot=Quaternion.LookRotation(outDir, Vector3.up);
            go.transform.localRotation=rot;
            go.transform.localPosition=p;
            go.transform.localScale=Vector3.one*h;
            go.AddComponent<MeshFilter>().sharedMesh=blastFurnace;
            var mr=go.AddComponent<MeshRenderer>();
            mr.sharedMaterial=surface;
            mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            Draws++; Tris+=(int)blastFurnace.GetIndexCount(0)/3; VertexCount+=blastFurnace.vertexCount;
            var stack=p+rot*P(.179f,.995f,.03f)*h;
            Plume(stack,14,24,.79f,.97f);
            Plume(p+rot*P(0,.962f,-.017f)*h,12,17,.76f,.61f);
            fire.Stack(stack-Up(.82f),.34f,.0268f*h,.0268f*h,12,hot,false);
            var belt=p+Up(.34f*h);
            b.Rail(belt-right*h*.2f,belt+right*h*.2f,9f,.93f,girders);
            for (int k=-1;k<=1;k+=2)
            {
                var joint=p+right*(k*.196f*h);
                b.Rail(joint,joint+Up(h*.34f),.91f,.86f,iron);
                b.Rail(joint+Up(h*.34f),p+right*(k*.115f*h)+Up(h*.487f),.82f,.92f,machined);
                for (int j=0;j<3;j++)
                {
                    var q=belt+right*(k*(.131f+j*.022f)*h)-outDir*4.54f;
                    fire.Box(q,right*.34f,Up(.16f),outDir*.11f,hot);
                }
            }
        }

        void Foundry()
        {
            var b=new Batch(); var fire=new Batch();
            var master=BucketMaster();
            var furnaceMetal=Surface("cast steel",5);
            for(int side=0;side<4;side++)
            {
                float length=side%2==0?W:H;
                Vector3 sideDir=Side(side,1,0)-Side(side,0,0);
                Vector3 outDir=Side(side,0,1)-Side(side,0,0);
                Vector3 last=default;
                int sequence=0;
                for(float t=-54;t<length+100;t+=R(55f,78f))
                {
                    float ht=R(30f,46.6f);
                    var p=Side(side,t,R(44,63),-.62f);
                    float width=R(5.4f,9.06f);
                    if (blastFurnace && (++sequence==2 || sequence==4))
                    {
                        // Keep the mill's fixed layout stable, including the two stack-height rolls.
                        R();R();
                        ht=43.7f+(ht-30f)*.51f;
                        ht=lookout.Works(p,10.6f,ht*1.04f)/1.04f;
                        Smelter(b,fire,p,sideDir,outDir,furnaceMetal,ht);
                    }
                    else
                    {
                        float original=ht;
                        ht=lookout.Works(p,width*1.55f,ht*1.12f)/1.12f;
                        Kiln(b,fire,p,sideDir,outDir,ht,width*UnityEngine.Mathf.Sqrt(ht/original));
                    }
                    if (last!=default) Gantry(b,fire,last,p+Up(ht*.51f));
                    last=p+Up(ht*.51f);
                    for(int i=0;i<7;i++)
                    {
                        var o=p+outDir*R(10f,23f)+sideDir*R(-31,31);
                        float h=R(14,26);
                        float widthYard=R(7.5f,19f),depthYard=R(9f,17f);
                        h=UnityEngine.Mathf.Max(4f,lookout.Works(o,depthYard*.5f,h+9)-9);
                        b.Box(o+Up(h/2),sideDir*(widthYard*.5f),Up(h*.5f),outDir*(depthYard*.5f),Tint(ironDark,R(.94f,1.42f)));
                        b.Stack(o+Up(h),R(3f,9f),1.69f,1.6f,8,girders);
                        for (int j=0;j<5;j++)
                            fire.Box(o-outDir*(depthYard*.5f+.018f)+sideDir*(j*1.45f-2.9f)+Up(h-.92f),sideDir*.49f,Up(.18f),Vector3.Cross(sideDir,Vector3.up)*.56f,hot);
                    }
                }
                Flush(b,"Ironworks_"+side,metal,false);Flush(fire,"Furnaces_"+side,lamp,false);
                // Keep cars, sagging cables, marker lights and their support
                // frames together. Leave a clear approach to both fort gates.
                float cableHeight=(side%2==0?15.6f:18.75f);
                float from=-22f,to=length+22f;
                int spans=Mathf.CeilToInt((to-from)/74);
                for(int k=0;k<=spans;k++)
                {
                    float t=Mathf.Lerp(from,to,(float)k/spans);
                    var p=Side(side,t,side%2==0?55f:49f,0);
                    var q=p+Up(cableHeight);
                    for(int i=-1;i<=1;i+=2)
                    {
                        b.Rail(p+sideDir*(i*2.3f),q+sideDir*(i*.62f),.77f,.87f,iron);
                        for(int j=0;j<7;j++)
                        {
                            float f=j/7f,g=(j+1)/7f;
                            b.Rail(p+sideDir*(i*Mathf.Lerp(2.3f,.62f,f))+Up(f*cableHeight),p-sideDir*(i*Mathf.Lerp(2.3f,.62f,g))+Up(g*cableHeight),.28f,.22f,steel);
                        }
                    }
                    b.Rail(q-outDir*3.2f,q+outDir*3.2f,2.4f,1.2f,iron);
                    b.Box(q+Up(1f),1,1.32f,1,girders);
                    fire.Box(q+Up(1.76f),.5f,.48f,.5f,hot);
                    if (k==0) { last=q; continue; }
                    for(int i=-1;i<=1;i+=2)
                    {
                        // Intersect the two offset rails at a common pulley instead of
                        // ending both conveyors at right angles to their own support.
                        float lateral=2.68f*i;
                        var left=last+(outDir-(k==1?sideDir:Vector3.zero))*lateral;
                        var right=q+(outDir+(k==spans?sideDir:Vector3.zero))*lateral;
                        if(k==1)
                        {
                            b.Rail(last+Up(.68f),left+Up(.68f),.42f,.38f,iron);
                            b.Stack(left+Up(.12f),.68f,.84f,.84f,8,steel);
                        }
                        var start=i==1 ? left:right;
                        var end=i==1 ? right:left;
                        for(int j=0;j<9;j++)
                            b.Rail(Wire(start,end,j/9f),Wire(start,end,(j+1)/9f),.16f,.166f,ironDark);
                        for(int j=0;j<3;j++)
                        {
                            var go=trolleys.Count==0?master:Instantiate(master,scenery.transform);
                            go.transform.localRotation=Quaternion.LookRotation(outDir);
                            trolleys.Add(new Bucket{a=start,b=end,hanger=go.transform,t=(j+(i==1?.17f:.66f))/3f,
                                yaw=side*90f,atStart=i==1?(k==1?-45:0):(k==spans?45:0),
                                atEnd=i==1?(k==spans?45:0):(k==1?-45:0)});
                        }
                    }
                    last=q;
                }
                Flush(b,"Cableway_"+side,metal,false);Flush(fire,"Markers_"+side,lamp,false);
            }
            RunCable(0);
        }
    }
}

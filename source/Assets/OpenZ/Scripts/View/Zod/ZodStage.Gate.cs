// OpenZ (GPL-3.0). RL5: The front door. The damaged gate, cast and lens
// are all evaluated from the recorded voices' clock, even on a skipped frame.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        static readonly Vector3 GateOrigin = new Vector3(0,0,11.3f);
        const float PostX=-1.162f, PostZ=-2.46f, PostY=.232f;
        const float GeneralX=.463f, WatchX=6.2f;
        Transform gateSet,gateLeaf,gateStud,gateLatch;
        Light gateRim,gateSignal;
        ParticleSystem gateMist;
        readonly ParticleSystem.Particle[] gateCloud = new ParticleSystem.Particle[126];
        readonly List<UnityEngine.Object> gateOwned = new List<UnityEngine.Object>(26);
        float gateTalk,gateStill;
        Material gateNeutral,gatePale,gateMetal,gateDark,gateCrimson,gateAmber,gateIvory,gateLit,gateHot,gateBlue;

        bool BeginGate()
        {
            if(winLines.Length!=4||!cam||!FrontReady)return false;
            gateTalk=ClipLen(alanB,"Talk");
            gateStill=ClipLen(bradB,"ArmsCrossed");
            if(gateTalk<=.01f||gateStill<=.01f)return false;
            WinCast(GateOrigin+new Vector3(GeneralX,0,0),-7f,
                GateOrigin+new Vector3(WatchX+.531f,0,.088f),-16,
                GateOrigin+new Vector3(WatchX-.534f,0,-.045f),14,false);
            gateSet=DiscoNode(transform,"Breach report");
            gateSet.localPosition=GateOrigin;
            BuildGateHouse();
            BuildGateDoor();
            BuildGateSmoke();
            return gateLeaf&&gateMist;
        }

        void EndGate()
        {
            if(gateSet)
            {
                gateSet.gameObject.SetActive(false);
                Destroy(gateSet.gameObject);
            }
            foreach(var item in gateOwned)
            {
                if(!item)continue;
                if(item is Material material)madeMats.Remove(material);
                Destroy(item);
            }
            gateOwned.Clear();gateSet=gateLeaf=gateStud=gateLatch=null;
            gateRim=gateSignal=null;gateMist=null;
        }

        Material KeepGate(Material material)
        {
            gateOwned.Add(material);return material;
        }

        Transform FinishGate(DiscoMesh shape,string label)
        {
            // Share the stage's bevelled mesh builder. Move only this newly
            // created mesh into this performance's explicit disposal list.
            var tr=shape.Finish(gateSet,label);
            var mesh=tr.GetComponent<MeshFilter>().sharedMesh;
            discoOwned.Remove(mesh);gateOwned.Add(mesh);
            return tr;
        }

        Light GateLamp(string label,Vector3 position,Vector3 target,Color tint,float power,float range,float angle=68)
        {
            var l=AddLight(label,LightType.Spot,GateOrigin+position,GateOrigin+target,tint,power,range,angle);
            l.transform.SetParent(gateSet,true);
            return l;
        }

        void BuildGateHouse()
        {
            gateDark=KeepGate(Lit(new Color32(32,34,41,255),.28f,.24f));
            gateNeutral=KeepGate(Lit(new Color32(78,83,91,255),.42f,.38f));
            gatePale=KeepGate(Lit(new Color32(173,164,141,255),.29f,.22f));
            gateMetal=KeepGate(Lit(new Color32(168,175,177,255),.56f,.71f));
            gateCrimson=KeepGate(Lit(new Color32(164,29,25,255),.35f,.2f));
            gateAmber=KeepGate(Lit(new Color32(248,170,36,255),.28f,.13f));
            gateIvory=KeepGate(Lit(new Color32(233,219,179,255),.24f,.1f));
            gateLit=KeepGate(Glow(new Color32(226,177,92,255),new Color(1f,.42f,.075f),1.53f));
            gateHot=KeepGate(Glow(new Color32(236,44,17,255),new Color(1f,.067f,.018f),1.83f));
            gateBlue=KeepGate(Glow(new Color32(101,179,192,255),new Color(.31f,.68f,.84f),.68f));

            var rack=new DiscoMesh(this);
            rack.Block(gateDark,3,-.17f,-.5f,24,.34f,18);
            rack.Block(gateNeutral,-4.75f,1.6f,-2.84f,5.55f,7,.28f);
            rack.Block(gateNeutral,5.21f,1.6f,-2.84f,11.022f,7,.28f);
            rack.Block(gateDark,PostX,3.8f,-2.89f,2.4f,2.49f,.31f);
            for(int j=0;j<2;j++)
            {
                float s=j==0?-1:1;
                float x=PostX+s*.997f;
                rack.Block(gateDark,x,1.38f,-2.63f,.317f,2.79f,.25f,.082f);
                rack.Block(gatePale,x,1.39f,-2.51f,.272f,2.72f,.28f,.091f);
                rack.Block(gateCrimson,x,1.705f,-2.341f,.278f,.268f,.079f,.036f);
                rack.Block(gateDark,x,.54f,-2.37f,.238f,.95f,.141f,.08f);
                rack.Block(gateNeutral,x,.54f,-2.278f,.151f,.77f,.103f,.04f);
                rack.Block(gateDark,x,2.19f,-2.354f,.108f,.322f,.061f,.037f);
                rack.Block(j==0?gateHot:gateLit,x,2.19f,-2.315f,.054f,.218f,.037f,.024f);
                for(int k=0;k<4;k++)rack.Dial(gateMetal,x,.198f+k*.773f,-2.23f,.028f,.018f,8);
                rack.Block(gateDark,PostX+2.51f*s,1.57f,-2.623f,2.67f,3.28f,.266f,.18f);
                rack.Block(gateNeutral,PostX+2.51f*s,1.57f,-2.487f,2.54f,3.18f,.169f,.13f);
                rack.Block(gateCrimson,PostX+2.51f*s,1.705f,-2.393f,2.539f,.232f,.066f);
                for(int k=0;k<7;k++)rack.Block(gateDark,PostX+2f*s,2.008f+k*.089f,-2.368f,.94f,.054f,.103f,.018f);
            }
            rack.Block(gatePale,PostX,2.741f,-2.60f,2.274f,.324f,.414f,.098f);
            rack.Block(gateDark,PostX,2.751f,-2.349f,1.48f,.226f,.091f,.081f);
            for(int k=-3;k<=3;k++)
                rack.Block(k==1||k==2?gateNeutral:gateLit,PostX+k*.191f,2.748f,-2.287f,.161f,.063f,.037f,.024f);
            rack.Block(gateDark,PostX,.081f,-2.348f,1.894f,.164f,.637f,.061f);
            rack.Block(gateMetal,PostX,.181f,-2.342f,1.697f,.071f,.228f,.031f);

            // The broad blue opening, ruined parapet and a hint of fire read
            // behind the scarlet slab as it pivots free of the pale uprights.
            var sky=KeepGate(Glow(new Color32(28,38,53,255),new Color(.133f,.235f,.318f),.82f));
            rack.Block(sky,PostX,2.9f,-6.61f,11,8,.08f);
            // A blasted silhouette and embers seen through the moving gap.
            var haze=KeepGate(Glow(new Color32(32,43,59,255),new Color(.07f,.093f,.122f),.87f));
            var sill=KeepGate(Glow(new Color32(43,38,33,255),new Color(.168f,.088f,.037f),.45f));
            for(int i=0;i<17;i++)
            {
                float x=PostX+(i-9)*.39f, h=1.585f+.181f*Mathf.Cos(i*1.6f)+.115f*Mathf.Sin(i*.73f);
                rack.Block(haze,x,h*.5f,-6.11f,.428f,h,.189f,.095f);
                if(i%2==0)rack.Block(haze,x-.082f,h+.127f,-6.05f,.046f,.425f,.051f,.012f);
                if(i%3==0)rack.Block(haze,x-.031f,h+.146f,-6.019f,.299f,.043f,.052f,.01f);
                float a=.29f+.19f*Mathf.Sin(i*2.15f),b=.35f+.083f*Mathf.Cos(i*3.23f);
                rack.Face(sill,new Vector3(x-.36f,-.2f,-4.41f),new Vector3(x+.225f,-.2f,-4.41f),
                    new Vector3(x+.168f,a,-4.41f),new Vector3(x-.161f,b,-4.41f));
                if(i%2==0)rack.Block(gateLit,x+.085f,.115f,-4.37f,.066f+.058f*(i%3),.038f,.032f,.012f);
                if(i%3==0)rack.Block(gateHot,x-.117f,.146f,-4.36f,.076f,.058f,.031f,.016f);
            }
            rack.Block(gateDark,PostX,.004f,-1.386f,2.787f,.01f,3.588f);
            for(int s=-1;s<=1;s+=2)
            {
                float x=PostX+s*.927f;
                rack.Block(gateNeutral,x,.012f,-1.186f,.139f,.018f,2.449f);
                for(int j=0;j<7;j++)rack.Block(gateAmber,x,.024f,-.137f-.343f*j,.116f,.009f,.164f);
            }
            // A second section of the same gatehouse, opposite the General.
            // Keep the detail outside the silhouettes in the reverse angle.
            rack.Block(gateDark,WatchX,1.6f,-1.778f,6.32f,4.81f,.24f,.084f);
            for(int i=-2;i<=2;i++)
            {
                float x=WatchX+i*1.04f;
                rack.Block(gateNeutral,x,1.64f,-1.613f,.991f,3.04f,.17f,.13f);
                rack.Block(gateDark,x,1.78f,-1.512f,.876f,1.83f,.136f,.12f);
                rack.Block(gateNeutral,x,2.595f,-1.437f,.764f,.62f,.046f,.06f);
                for(int k=0;k<5;k++)rack.Block(gateDark,x,2.368f+.115f*k,-1.405f,.662f,.074f,.057f,.02f);
                rack.Block(i==0?gateBlue:gateLit,x,1.146f,-1.431f,.54f,.03f,.054f,.012f);
                rack.Block(gateCrimson,x,.87f,-1.483f,.989f,.21f,.171f,.022f);
            }
            FinishGate(rack,"Armoured gatehouse and far wall");

            var warm=new Color(1f,.859f,.708f);var cold=new Color(.564f,.738f,1f);
            GateLamp("Desk light",new Vector3(1.52f,2.49f,2.57f),new Vector3(.369f,1.823f,0),warm,15.1f,5.64f,60f);
            GateLamp("Return",new Vector3(-1.286f,1.861f,2.33f),new Vector3(.41f,1.83f,0),cold,6.4f,4.94f);
            gateRim=GateLamp("Open air",new Vector3(-.69f,2.854f,-1.715f),new Vector3(.482f,1.863f,.015f),cold,9f,4.67f,78f);
            gateSignal=GateLamp("Breach",new Vector3(-1.766f,1.907f,-.13f),new Vector3(-1.21f,1.4f,-2.49f),
                new Color(1f,.653f,.385f),7.4f,5.35f,82f);
            var w=new Vector3(WatchX,0,0);
            GateLamp("Watch light",w+new Vector3(1.636f,2.49f,2.94f),w+Vector3.up*1.61f,warm,17,6.25f,71);
            GateLamp("Watch fill",w+new Vector3(-1.61f,1.944f,2.062f),w+Vector3.up*1.665f,cold,6.5f,4.95f);
            GateLamp("Blue rim",w+new Vector3(.11f,2.85f,-1.197f),w+Vector3.up*1.74f,cold,7.1f,3.23f,86);
        }

        void BuildGateDoor()
        {
            var m=new DiscoMesh(this);
            m.Block(gateDark,0,1.127f,0,1.622f,2.251f,.149f,.116f);
            m.Block(gatePale,0,1.135f,.054f,1.523f,2.136f,.093f,.122f);
            m.Block(gateNeutral,0,1.119f,.104f,1.328f,1.817f,.056f,.083f);
            for(int i=0;i<8;i++)
            {
                float y=.411f+i*.198f;
                m.Block(gateDark,0,y,.131f,1.229f,.179f,.05f,.042f);
                m.Block(gateMetal,0,y+.024f,.159f,1.12f,.053f,.023f,.019f);
            }
            // Double hazard rails, hand-trimmed at each end.
            for(int j=0;j<2;j++)
            {
                float y=j==0?.225f:2.022f;
                m.Block(gateDark,0,y,.142f,1.525f,.192f,.069f,.034f);
                for(int i=0;i<8;i++)
                {
                    float x=-.688f+i*.177f, z=.18f;
                    m.Face(gateAmber,new Vector3(x-.021f,y-.073f,z),new Vector3(x+.059f,y-.073f,z),
                        new Vector3(x+.148f,y+.073f,z),new Vector3(x+.068f,y+.073f,z));
                }
                float side=2*j-1;
                for(int k=0;k<8;k++)
                    m.Dial(gateMetal,side*.72f,.41f+k*.2f,.104f,.024f,.025f,8);
                for(int k=0;k<2;k++)
                    m.Block(gateNeutral,side*.721f,.729f+k*.836f,.112f,.185f,.229f,.061f,.037f);
                m.Block(gateCrimson,side*.582f,1.137f,.173f,.078f,1.449f,.038f,.032f);
            }
            m.Block(gateDark,0,1.162f,.173f,.988f,.87f,.034f,.171f);
            m.Block(gateCrimson,0,1.162f,.193f,.907f,.787f,.037f,.144f);
            var centre=new Vector3(0,1.162f,.217f);
            Vector3 Point(int i)
            {
                float angle=i*Mathf.PI/5;
                float r=i%2==0?.329f:.146f;
                return centre+new Vector3(-Mathf.Sin(angle)*r,Mathf.Cos(angle)*r,0);
            }
            for(int i=0;i<10;i++)m.Wedge(gateIvory,centre,Point(i),Point(i+1));
            // The inner cross braces become the upper face when the slab hits.
            m.Block(gateNeutral,0,1.128f,-.086f,1.437f,2.092f,.063f,.088f);
            for(int j=-1;j<=1;j+=2)
                m.Block(gateDark,j*.503f,1.128f,-.129f,.141f,1.935f,.035f,.043f);
            for(int i=0;i<3;i++)
            {
                m.Block(gatePale,0,.402f+.715f*i,-.143f,1.458f,.087f,.055f,.036f);
                m.Block(gateDark,0,.402f+.715f*i,-.178f,.702f,.051f,.028f,.018f);
            }
            gateLeaf=FinishGate(m,"Front door");
            var plate=new DiscoMesh(this);
            plate.Block(gateNeutral,0,0,0,.273f,.193f,.153f,.052f);
            plate.Block(gateAmber,0,0,.074f,.259f,.054f,.045f,.021f);
            for(int j=-1;j<2;j+=2)plate.Dial(gateMetal,.086f*j,0,.093f,.025f,.021f,8);
            gateLatch=FinishGate(plate,"Broken catch");
            var stud=new DiscoMesh(this);
            stud.Dial(gateDark,0,0,-.102f,.071f,.146f,8);
            stud.Dial(gateMetal,0,0,.015f,.091f,.091f,6);
            gateStud=FinishGate(stud,"Torn pin");
        }

        void BuildGateSmoke()
        {
            var anchor=DiscoNode(gateSet,"Dust and smoke");
            gateMist=anchor.gameObject.AddComponent<ParticleSystem>();
            gateMist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=gateMist.main;
            main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.maxParticles=gateCloud.Length;
            var emission=gateMist.emission;emission.enabled=false;
            var shape=gateMist.shape;shape.enabled=false;
            var pr=gateMist.GetComponent<ParticleSystemRenderer>();
            pr.renderingLayerMask=1u<<LightLayerBit;
            pr.sharedMaterial=SmokeMaterial();
            pr.lightProbeUsage=LightProbeUsage.Off;
            pr.shadowCastingMode=ShadowCastingMode.Off;
            pr.receiveShadows=false;pr.sortMode=ParticleSystemSortMode.Distance;
            gateMist.Play();gateMist.Pause();
        }

        void GateFall(float t,float drop)
        {
            float crash=drop-.66f;
            float loose=Rise34(drop,.032f,.275f);
            float f=Mathf.InverseLerp(.30f,.66f,drop);
            float bounce=Beat34(crash,.076f,.076f,.092f)*3.81f+Beat34(crash,.218f,.05f,.058f)*.8f;
            float rotation=1.39f+.85f*loose+87.76f*f*(.12f+.88f*f)-bounce;
            gateLeaf.SetLocalPositionAndRotation(new Vector3(PostX,PostY,PostZ),
                Quaternion.Euler(rotation,-1.05f+.79f*f,-.61f+.47f*loose+.14f*f));
            float buckle=Mathf.InverseLerp(.145f,.699f,drop);
            float tap=Beat34(drop,.793f,.094f,.119f);
            gateLatch.SetLocalPositionAndRotation(new Vector3(PostX+.771f+.418f*buckle,
                1.793f-1.651f*buckle*buckle+.12f*tap,PostZ+.234f+1.164f*buckle),
                Quaternion.Euler(222f*buckle,13f+146f*buckle,32f*loose+158*buckle));
            float h=Mathf.InverseLerp(.025f,.587f,drop);
            gateStud.SetLocalPositionAndRotation(new Vector3(PostX-.748f-.373f*h,
                1.814f+.712f*h-2.407f*h*h+.147f*Beat34(drop,.693f,.106f,.114f),PostZ+.343f+1.888f*h),
                Quaternion.Euler(208f*h,27f+273f*h,-51f*h));
            gateSignal.intensity=8.91f+1.14f*Mathf.Sin(3.128f*t)+3.6f*Beat34(drop,.157f,.028f,.067f);
            gateSignal.transform.localRotation=Quaternion.LookRotation(Vector3.Lerp(
                new Vector3(.556f,-.507f,-2.36f),new Vector3(.59f,-1.67f,-1.16f),f));
            gateRim.intensity=7.626f+4.308f*f;
            // Seekable particles, including the burst and its two shallow
            // ground bounces. They do not sample the world RNG or time scale.
            int count=0;
            void Puff(float x,float y,float z,float radius,float angle,Color tint)
            {
                gateCloud[count++]=new ParticleSystem.Particle{position=new Vector3(x,y,z),startColor=tint,
                    startSize=radius,rotation=angle,remainingLifetime=1,startLifetime=1};
            }
            for(int i=0;i<28;i++)
            {
                float phase=i*.6823f;
                float a=Mathf.Repeat(.282f*t+phase,1f);
                float s=(i%2==0?-1f:1f);
                float x=PostX+s*(.682f-.228f*a)+.154f*Mathf.Sin(11*a+i);
                Puff(x,.41f+a*2.844f,-2.088f+.073f*Mathf.Sin(phase),.231f+.782f*a,phase*128f+s*a*135f,
                    new Color(.573f,.539f,.489f,(.164f+.16f*f)*Mathf.Sin(a*Mathf.PI)));
            }
            for(int i=0;i<39;i++)
            {
                float k=Mathf.Repeat(i*.618034f,1),v=Mathf.Repeat(i*.137141f+.231f,1);
                float age=crash+.032f-.174f*v*v;
                if(age<0f||age>=1.73f)continue;
                float a=age/1.73f;
                float stride=1f-Mathf.Pow(1f-a,6);
                float side=(i%2==0?-1f:1f);
                float cloudHeight=.159f+(.073f+.96f*v*v)*stride+a*(1.16f-.38f*k);
                float x=PostX+(.58f+.296f*Mathf.Sin(3.21f*i))*side+(.231f+.855f*k)*side*stride;
                if(i%4==0)x=PostX+(-.789f+1.571f*k)*(.93f+stride*.239f);
                Puff(x,cloudHeight,-.268f-1.355f*k+(i%4==0?.433f:0)*stride,
                    .312f+(.471f+.828f*k)*stride+1.064f*a,275*k+104*side*a,
                    new Color(.746f,.681f,.598f,.536f*Rise34(age,0,.061f)*(1-Rise34(a,.087f,1f))));
            }
            // Cool silhouette, warm drifting smoke, one or two embers at a time.
            for(int i=0;i<24;i++)
            {
                float a=Mathf.Repeat(.251f*t+i*.381966f,1);
                float x=PostX-.53f+1.42f*Mathf.Sin(3.171f*i)+.425f*a;
                bool spark=i%5==1;
                Puff(x+.114f*Mathf.Sin(5.41f*a+i),.16f+2.69f*a,-3.96f+.134f*Mathf.Sin(i),
                    spark?.041f:.573f+1.69f*a,i*57+74*a,spark?new Color(1f,.396f,.059f,.965f):
                    new Color(.56f-.32f*a,.267f+.031f*a,.116f+.263f*a,.27f*Mathf.Sin(Mathf.PI*a)));
            }
            if(cigarTip&&t>winLines[3].end-.27f)
            {
                // A wisp tracing the tip is the only movement during the stare.
                var tip=gateSet.InverseTransformPoint(cigarTip.position);
                float hush=Rise34(t-winLines[3].end,-.26f,.29f);
                for(int i=0;i<35;i++)
                {
                    float a=Mathf.Repeat(i/35f+t*.517f,1);
                    float dx=a*(-.178f+.057f*Mathf.Sin(10*a-3.1f*t)-.039f*Mathf.Cos(21*a-t));
                    Puff(tip.x+dx,tip.y+.644f*a,tip.z+.043f*a,.029f+a*(.104f+.147f*a),104*a+111*i,
                        new Color(.759f,.78f,.802f,hush*.26f*Rise34(a,0,.089f)*(1-Rise34(a,.073f,.935f))));
                }
            }
            gateMist.SetParticles(gateCloud,count);
        }

        void TickGate(float t,int line,float jaw)
        {
            if(!gateSet)return;
            var first=winLines[0];var brad=winLines[1];var second=winLines[2];var alan=winLines[3];
            float anger=t-first.start,drop=t-first.end,crash=drop-.66f;
            float answer=t-brad.start,accuse=t-second.start,excuse=t-alan.start,after=t-alan.end;
            float aSpan=alan.end-alan.start,bSpan=brad.end-brad.start;
            float firstSpan=first.end-first.start,secondSpan=second.end-second.start;
            float still=Rise34(after,-.217f,.325f);
            float motion=OzMotion.Reduced?.13f:1;


            // He heard the noise. His gaze never strays from the two on watch.
            float bark=Beat34(anger,firstSpan*.246f,.232f,.484f);
            float slam=Beat34(drop,-.191f,.309f,.394f);
            float where=Beat34(accuse,secondSpan*.291f,.276f,.413f);
            float you=Beat34(accuse,secondSpan*.741f,.231f,.362f);
            float point=Shape34(accuse,-.125f,.263f,secondSpan-.15f,secondSpan+.37f);
            float glance=Rise34(accuse,secondSpan*.574f,secondSpan*.907f);
            float squint=Rise34(after,-.127f,.315f);
            float breath=Mathf.Sin(t*2.35f)*(1f-.93f*still);
            rig.headBob=.626f-.591f*still;
            rig.gazeYaw=-6.38f+3.174f*bark+7.86f*glance+1.79f*where+.427f*breath+4.18f*squint;
            rig.gazePitch=1.43f+1.72f*bark+2.67f*slam+2.08f*you-4.21f*squint+.258f*breath;
            float lift=Shape34(anger,-.16f,.34f,firstSpan-.23f,firstSpan+.32f);
            Vector3 right=new Vector3(.414f+.152f*lift,.996f+.487f*lift+.174f*bark,.257f+.17f*lift);
            right=Vector3.Lerp(right,new Vector3(.292f,1.554f+.091f*you,.578f),point);
            Vector3 left=new Vector3(-.442f-.092f*where,1.211f+.143f*where+.144f*lift,.158f+.226f*where);
            WinArms(2.34f+2.6f*bark+2.9f*slam+2.18f*point+3.47f*you+1.93f*squint+.188f*breath,
                -2.13f-.89f*bark-4.21f*point+1.725f*glance,right,left);

            GateFall(t,drop);

            // Brad gives a straight answer, Alan backs him up with misplaced
            // pride. Only Brad turns to Alan as the last word lands.
            float bradBeat=Beat34(answer,bSpan*.46f,.174f,.307f);
            float sir=Beat34(answer,bSpan*.845f,.137f,.183f);
            float wince=Beat34(crash,.117f,.114f,.388f);
            float side=Shape34(answer,-.162f,.168f,bSpan-.07f,bSpan+.271f);
            float volunteer=Shape34(excuse,-.266f,.213f,aSpan-.061f,aSpan+.48f);
            float answerBeat=Beat34(excuse,.688f*aSpan,.217f,.351f);
            float wait=Rise34(excuse,.418f*aSpan,.898f*aSpan);
            WinTake(alanB,"Talk",.151f+.084f*Mathf.Sin(1.812f*t)+.31f*volunteer+.175f*answerBeat,gateTalk);
            WinTake(bradB,"ArmsCrossed",.557f+.126f*Mathf.Sin(1.516f*t)+.21f*bradBeat,gateStill);
            WinPose(alanB,-4.75f+7.1f*wince+3.5f*side-4.71f*volunteer+8.13f*answerBeat,
                17.4f-31.3f*side+5.34f*volunteer,2.4f-6.88f*side+2.34f*volunteer,1.29f+4.42f*volunteer+1.24f*answerBeat);
            WinPose(bradB,-4.18f+6.68f*bradBeat+3.88f*sir+4.087f*wait,-7.5f-3f*bradBeat+31.86f*wait,
                -2.36f+4.38f*bradBeat-4.82f*wait,1.29f+3.12f*sir-3.81f*wait+3.426f*bradBeat);

            void Frame(Vector3 eye,Vector3 target,float fov,float shift,float roll,float aperture,float focal)
            {
                if(dof!=null){dof.aperture.value=aperture;dof.focalLength.value=focal;}
                WinLens(GateOrigin+eye,GateOrigin+target,fov,shift,roll*motion);
            }
            if(t<Mathf.Max(first.end+.861f,brad.start-.087f))
            {
                // Pull back while he speaks. Leave the entire right half of the
                // frame open until the latch gives way and the door hits.
                float reveal=Rise34(anger,-.29f,firstSpan*.856f);
                float shudder=crash<0?0:Mathf.Sin(crash*65f)*Mathf.Exp(-16.43f*crash);
                float shake=shudder*motion;
                var eye=Vector3.Lerp(new Vector3(.405f,1.894f,1.479f),new Vector3(.165f,2.021f,3.151f),reveal);
                var target=Vector3.Lerp(new Vector3(.498f,1.907f,.156f),new Vector3(-.087f,1.419f,.101f),reveal);
                target.y+=.043f*shake;target.x-=.012f*shake;
                Frame(eye,target,34.98f+5.48f*reveal,.044f,.122f-.21f*reveal+1.116f*shudder,5.45f+4.55f*reveal,53f-16f*reveal);
            }
            else if(accuse<-.084f)
            {
                float u=Rise34(answer,-.084f,bSpan);
                Frame(new Vector3(WatchX+.109f-.262f*u,1.803f,2.441f-.245f*u),
                    new Vector3(WatchX-.056f-.114f*u,1.622f+.097f*u,.152f),
                    32.24f-.601f*u,.079f,-.2f+.38f*u,4.01f,59f);
            }
            else if(excuse<-.141f)
            {
                float u=Rise34(accuse,.126f*secondSpan,.817f*secondSpan);
                float snap=you*motion;
                Frame(new Vector3(.134f+.177f*u,1.731f+.079f*u,1.933f-.281f*u-.097f*snap),
                    new Vector3(.473f+.067f*u,1.764f+.113f*u,.198f),
                    36.87f-2.69f*u-.56f*snap,.019f,.374f-.73f*u,5.9f,49f);
            }
            else if(after<.127f)
            {
                float u=Rise34(excuse,-.144f,.937f*aSpan);
                Frame(new Vector3(WatchX+.066f+.208f*u,1.681f-.115f*u,2.316f-.083f*u),
                    new Vector3(WatchX+.052f+.095f*u,1.631f+.054f*u,.147f),
                    32.64f-.38f*u,.018f,.151f-.477f*u,4.01f,58f);
            }
            else
            {
                // Hold. The billowing smoke and the ember supply the movement.
                float u=motion*Rise34(after,.227f,1.357f);
                Frame(new Vector3(.437f,1.941f,1.389f-.132f*u),
                    new Vector3(.493f,1.971f,.193f),33.68f-1.312f*u,.013f,0f,5.58f,58f);
            }
        }
    }
}

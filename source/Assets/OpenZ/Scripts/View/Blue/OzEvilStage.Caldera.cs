using UnityEngine;
using OpenZ.View;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        float walked, followed;
        bool atCounter, sentAway;
        static readonly Vector3 GeneralSpot=new Vector3(.316f,0f,-.152f);
        static readonly Vector3 AssistantSpot=new Vector3(2.396f,0f,.73f);
        internal void SetSecurity(bool leaving)
        {
            BeginDeparture(new OzBlueScene { id=leaving?"recheck":"screening", preroll=0f });
            ResetEvilZod(GeneralSpot);
            ResetSidekick(leaving ? AssistantSpot : new Vector3(2.619f,0,-.353f),true);
            skMood=SkMood.Confused;
            if(eyeL!=null) eyeL.cur=Preset(skMood,true);
            if(eyeR!=null) eyeR.cur=Preset(skMood,false);
            skNextBlink=99f;
            ez.Rig.WalkRate=sk.Rig.WalkRate=1;
            if(!leaving) ez.Rig.StartWalkCut();
            walked=followed=0;
        }

        #if UNITY_EDITOR
        internal string ReadBaggage(float t)
        {
            if(!caseGrip || t>21.54f || scanning && t>3.18f) return null;
            var hand=transform.InverseTransformPoint(ez.Rig.HandPoint(true));
            var h=caseGrip.localPosition;
            float b=100,z=-100,x=-100,overlap=0;
            // Each primitive is in its own local basis, including the hinged lid.
            // Test real extrema, not a projected screen rectangle.
            foreach(var m in caseGrip.GetComponentsInChildren<MeshFilter>(false))
            {
                if(!m.sharedMesh) continue;
                var bb=m.sharedMesh.bounds;
                var mat=transform.worldToLocalMatrix*m.transform.localToWorldMatrix;
                float ymin=100,zmax=-100,xmin=100,xmax=-100;
                for(int n=0;n<8;n++)
                {
                    var p=mat.MultiplyPoint3x4(bb.center+Vector3.Scale(bb.extents,
                        new Vector3((n&1)>0?1:-1,(n&2)>0?1:-1,(n&4)>0?1:-1)));
                    ymin=Mathf.Min(ymin,p.y); zmax=Mathf.Max(zmax,p.z);
                    xmin=Mathf.Min(xmin,p.x);xmax=Mathf.Max(xmax,p.x);
                }
                z=Mathf.Max(z,zmax);b=Mathf.Min(b,ymin);x=Mathf.Max(x,xmax);
                if(scanning) overlap=Mathf.Max(overlap,Belt-ymin);
                else if(zmax>TableBack && xmax>BeltX-.691f && xmin<BeltX+.691f)
                    overlap=Mathf.Max(overlap,Mathf.Min(zmax-TableBack,Top-ymin));
            }
            return System.FormattableString.Invariant($"bag,{t:F4},{h.x:F5},{h.y:F5},{h.z:F5},{b:F5},{z:F5},{Vector3.Distance(h,hand):F5},{overlap:F5},{x:F4}");
        }
        #endif

        void HoldBaggage(Vector3 handle, float release)
        {
            // Solve directly to the grasp, not to an iteratively offset wrist.
            // Close to the shoulder a wrist-only solve flips the elbow.
            var r=ez.Rig;
            var socket=r.SocketR ? r.SocketR : r.HandR;
            r.Fingers(true,"Fist");
            r.Fingers(true,"HandsOpen",.04f+.524f*release);
            r.IkChain(r.ArmR,r.ForeArmR,socket,handle,r.Right*.83f-Vector3.up*.71f-r.Fwd*.32f);
        }

        void ThroughDoor(float t,float dt)
        {
            var r=ez.Rig;
            float u=Mathf.Clamp01((t+.32f)/2.72f);
            float steps=3.724f*(1-(1-u)*(1-u)*(.83f*u+1f));
            var delta=Mathf.Max(0,steps-walked);
            walked=steps;
            ez.Root.localPosition=GeneralSpot+new Vector3(0,-.135f*r.Scale-.002f,steps-3.724f-.42f);
            ezYaw=ezYawGoal=-32f*Rise34(t,1.739f,2.4f);
            ApplyYaw(ez,ezYaw);
            if(!r.TickWalk(delta/Mathf.Max(.76f,r.WalkSpeed))) r.ResetToRest();
            else PlantPassengerBoots(NorthGate);
            float hit=Beat34(t,1.63f,1.732f,1.838f,2.19f);
            r.Lean(6.32f-6f*hit,1.2f*hit,-4.7f*hit);
            r.LookAt(Vector3.Lerp(r.Local(.072f,2.124f,2f),ClerkEyes,Rise34(t,1.48f,2.3f)),1f,38f,19f,.42f);
            r.HeadAdd(-6.3f*hit,1.3f,1.2f*hit);
            TickJawAndEyes(dt);
            float swing=Mathf.Sin(r.WalkPhase*2f*Mathf.PI);
            var grip=r.Local(.717f,1.24f+.013f*swing*swing,.11f+.093f*swing);
            HoldBaggage(KeepBehindBench(grip),0f);
            caseGrip.position=r.HandPoint(true);
            caseGrip.localRotation=Quaternion.Euler(1.86f,79f,.49f-4.61f*swing);
            r.FinishWalkBlend();
        }

        Vector3 KeepBehindBench(Vector3 world)
        {
            var p=transform.InverseTransformPoint(world);
            p.z=Mathf.Min(p.z,TableBack-.81f);
            return transform.TransformPoint(p);
        }

        void AdvanceScreening(float t,float dt)
        {
            var general=ez.Rig;
            var aide=sk.Rig;
            if(!sentAway)
            {
                sentAway=true;walked=followed=0f;
                general.StartWalkCut();aide.StartWalkCut();
            }
            float p=Mathf.Max(0,t-12.14f);
            float z=p*p/(.51f+p)*1.764f;
            float sa=Mathf.Max(0,p-.345f);
            float run=sa*sa/(.49f+sa)*1.828f;
            float look=1-Rise34(t,12.15f,12.9f);
            ez.Root.localPosition=GeneralSpot+new Vector3(-.171f,-.135f*general.Scale-.002f,z);
            ezYaw=ezYawGoal=-42f*look;
            ApplyYaw(ez,ezYaw);
            if(!general.TickWalk(Mathf.Max(0,z-walked)/Mathf.Max(.71f,general.WalkSpeed))) general.ResetToRest();
            else PlantPassengerBoots(NorthGate);
            walked=z;
            general.Lean(7.21f,0f,1.77f);
            general.LookAt(general.Local(-1.67f*look,1.53f,2.14f),1f,42f,25f,.42f);
            TickJawAndEyes(dt);
            general.FinishWalkBlend();
            sk.Root.localPosition=AssistantSpot+new Vector3(-1.7f*Rise34(t,12.99f,14.84f),0,run);
            skYaw=skYawGoal=-63f+34f*Rise34(t,12.68f,14f);
            ApplyYaw(sk,skYaw);
            if(!aide.TickWalk(Mathf.Max(0,run-followed)/Mathf.Max(.66f,aide.WalkSpeed))) aide.ResetToRest();
            followed=run;
            aide.Lean(9.4f,0f,1.74f);
            aide.LookAt(general.Head.position,1f,49f,22f,.33f);
            if(eyeL!=null && eyeR!=null){ApplyEye(eyeL,dt,0f);ApplyEye(eyeR,dt,0f);}
            aide.FinishWalkBlend();
        }

        internal void SecurityFrame(float t,float dt,string role,float jaw)
        {
            clock=t+.07f;
            bool x=scanning;
            ezMouthSmooth=ezMouth=role=="EvilZod"?jaw:0f;
            var r=ez.Rig;
            var aide=sk.Rig;
            var from=x?1.116f:5.86f; // relative to the 9.55 s cut, contact at 15.41 s.
            float present=Rise34(t,x?.083f:4.942f,from);
            float roll=x?Rise34(t,1.47f,3.124f):0f;
            float snap=x?0: Rise34(t,10.36f,11.115f);
            float check=x?Beat34(t,1.207f,2.07f,3.98f,4.52f):Beat34(t,9.82f,10.34f,12.35f,13.16f);
            float reply=x?Beat34(t,8.77f,9.18f,9.48f,10.52f):Beat34(t,7.108f,7.59f,8.02f,8.87f);
            float despair=x?Rise34(t,10.64f,11.54f):Rise34(t,14.89f,15.77f);
            float side=x?Rise34(t,11.83f,12.16f):0;
            float chirp=t-(x?2.94f:1.494f);
            bool alarm=chirp>=0f && chirp<(x?.482f:.735f) && chirp%.245f<.149f;
            alarmRail.sharedMaterial=alarm?signalRed:(chirp>=0f?signalAmber:signalGreen);
            OzPassportClerk.Pose(officer,clock,role=="Clerk"?jaw:0f,0f);
            if(clerkHead) clerkHead.localRotation*=Quaternion.Euler(-2.2f+16.9f*check,2.56f-14.27f*check,3f);
            var grip=Receipt+Vector3.back*2.013f*roll;
            if(x)
            {
                for(int i=0;i<rollers.Length;i++)
                    rollers[i].localRotation=Quaternion.Euler(0,0,90f)*Quaternion.Euler(0,-roll*1631f,0f);
                // The desk stays dressed through the follow shot. Frame the officer beyond the display.
                terminal.localRotation=Quaternion.Euler(0,8f-50f*Rise34(t,4.06f,4.48f),0);
                thermalImage.gameObject.SetActive(t>2.18f);
                float opened=Rise34(t,2.183f,3.54f);
                visor.localPosition=new Vector3(.476f*opened,0,.142f);
                visor.localScale=new Vector3(.956f*(1-opened),.594f,.007f);
                visor.gameObject.SetActive(t<3.54f);
                scanHead.localPosition=new Vector3(Mathf.Lerp(-.475f,.475f,Rise34(t,2.183f,3.54f)),0,.154f);
                scanHead.gameObject.SetActive(t>1.68f && t<3.54f);
            }

            bool walking=!x && t<2.39f, departing=x && t>=12.14f;
            if(walking) ThroughDoor(t,dt);
            else if(departing) AdvanceScreening(t,dt);
            else
            {
                if(!atCounter) {atCounter=true;if(!x)r.StopWalk(.149f);}
                ez.Root.localPosition=GeneralSpot+Vector3.left*.171f*side;
                if(!x) ez.Root.localPosition+=Vector3.back*.42f*(1-Rise34(t,3.54f,5.013f));
                var push=Beat34(t,from-.89f,from-.064f,from+.082f,from+.641f);
                float lean=x?0:Beat34(t,9.12f,10f,10.789f,11.551f);
                ez.Root.localPosition+=new Vector3(.164f*push+.03f*lean,0f,.17f*push+.132f*lean);
                var glance=Vector3.Lerp(ClerkEyes,transform.TransformPoint(grip),check);
                float point=Beat34(t,8.029f,8.51f,9.08f,9.78f);
                float turn=Beat34(t,from-1.11f,from-.307f,from+.161f,from+.959f);
                float operate=x?0:Beat34(t,9.025f,9.892f,10.644f,11.685f);
                float rise=Beat34(t,from-.82f,from-.343f,from-.171f,from+.05f);
                float sag=Beat34(t,x?9.02f:14.5f,x?9.74f:14.91f,x?10.24f:15.16f,x?11f:15.7f);
                General34(t,dt,-37.3f+45f*check+69f*turn+18f*side+33.5f*operate,
                    3.74f+13.32f*turn+10.41f*check+16.537f*operate-7.76f*reply+6.46f*despair,
                    -2.72f*reply+3.89f*check,5.51f*turn-7.91f*reply,
                    2.43f+5.23f*reply+6.33f*sag,.026f+.072f*turn+.044f*check+.132f*push+.175f*operate,glance,
                    9.16f*despair+5.83f*check-7.721f*reply,4.721f*reply-5.67f*sag);
                var handStart=x?transform.TransformPoint(new Vector3(1.224f,1.857f,.068f)):r.Local(.731f,1.199f,.18f);
                var palm=Vector3.Lerp(handStart,transform.TransformPoint(Receipt),present);
                if(x)
                {
                    float liftCase=Rise34(t,.156f,.808f);
                    float drop=Mathf.Clamp01((t-.816f)/.300f);
                    palm=Vector3.Lerp(handStart,transform.TransformPoint(Receipt+Vector3.up*.385f),liftCase)
                        -Vector3.up*(.385f*drop*drop);
                }
                else
                {
                    // Lift the long edge behind the table, rotate the case flat
                    // above the edge, then set it down with a short, heavy drop.
                    float liftUp=Rise34(t,4.78f,5.21f);
                    float across=Rise34(t,5.16f,5.72f);
                    float fall=Mathf.Clamp01((t-5.585f)/.275f);
                    var handle=transform.InverseTransformPoint(KeepBehindBench(handStart));
                    var high=new Vector3(BeltX+.069f,1.981f,TableBack-.717f);
                    var over=TrayHandle+Vector3.up*.489f;
                    handle=Vector3.Lerp(Vector3.Lerp(handle,high,liftUp),over,across);
                    handle=Vector3.Lerp(handle,TrayHandle,fall*fall);
                    palm=transform.TransformPoint(handle);
                }
                
                float unlock=Rise34(t,x?from+.037f:from-.116f,from+.37f);
                Vector3 free=r.Local(.598f,1.2f,.22f);
                var indicate=Vector3.Lerp(free,r.Local(.602f,1.64f,.545f),point);
                float reach=x?0f:Beat34(t,9.51f,10.142f,10.694f,11.251f);
                luggageLid.localRotation=Quaternion.Euler(-107.62f*snap,0,0);
                if(present>=.999f)
                {
                    caseGrip.localPosition=grip;
                    caseGrip.localRotation=Quaternion.Euler(-90,0,0);
                }
                // Pop the side catch, then clear the hinge's swept volume.
                float withdraw=Rise34(t,10.268f,10.519f);
                var lift=caseGrip.TransformPoint(new Vector3(-.589f-.196f*withdraw,-.319f,.16f+.096f*withdraw));
                if(x)
                {
                    var elbowRoom=transform.TransformPoint(new Vector3(.802f,1.563f,-.118f));
                    float loose=Rise34(t,1.135f,1.477f);
                    var arc=Vector3.Lerp(transform.TransformPoint(Receipt),elbowRoom,loose);
                    arc+=Vector3.up*(.157f*4f*loose*(1f-loose));
                    if(t>from) palm=Vector3.Lerp(arc,
                        Vector3.Lerp(elbowRoom,indicate,Rise34(t,1.86f,2.426f)),
                        Rise34(t,1.502f,1.816f));
                }
                else palm=Vector3.Lerp(palm,Vector3.Lerp(indicate,lift,reach),unlock);
                if(t<from+.441f) HoldBaggage(palm,Rise34(t,from-.175f,from-.048f));
                else Hand34(true,palm,.051f+.51f*unlock*(1-reach)+.32f*reach,x?0:point,ClerkEyes);
                var left=r.Local(-.544f,1.219f,.177f);
                left=Vector3.Lerp(left,r.Local(-.365f,1.784f,.439f),reply);
                left=Vector3.Lerp(left,r.Local(-.581f,1.518f,.481f),sag);
                Hand34(false,left,.172f+.82f*(reply+sag));
                if(present<.999f)
                {
                    caseGrip.position=x ? Vector3.Lerp(r.HandPoint(true),palm,Rise34(t,.938f,from-.036f)) :
                        Vector3.Lerp(r.HandPoint(true),transform.TransformPoint(TrayHandle+Vector3.up*
                            (.489f*(1-Mathf.Pow(Mathf.Clamp01((t-5.585f)/.275f),2f)))),Rise34(t,5.705f,from-.048f));
                    caseGrip.localRotation=x?Quaternion.Euler(Mathf.Lerp(-33f,-90f,Rise34(t,.154f,.743f)),0,0):
                        Quaternion.Slerp(Quaternion.Euler(0f,79f,0f),Quaternion.Euler(-90f,0f,0f),Rise34(t,5.074f,5.548f));
                }
            }

            if(!departing)
            {
                float stare=check+Mathf.Max(0f,despair-.27f);
                var look=Vector3.Lerp(r.Head.position,caseGrip.position,stare);
                float blink=Beat34(t,2.311f,2.409f,2.461f,2.535f)+Beat34(t,7.043f,7.128f,7.181f,7.253f);
                Corporal34(t,dt,-71f+7f*stare,3.29f+12.64f*stare,-3.86f*stare,3.71f*stare,.034f*stare,look,
                    t>(x?2.8f:10.72f)?SkMood.Worried:SkMood.Confused,blink);
                for(int j=0;j<2;j++)
                {
                    bool right=j==1; int sign=right?1:-1;
                    aide.IkArm(right,aide.Local(sign*.341f,.406f,.07f),aide.Right*sign-Vector3.up*.35f-aide.Fwd*.46f);
                }
            }
            PlaceFloorShadows();
            SecurityLens(t);
        }

        void SecurityLens(float t)
        {
            void Take(string name,float a,float b,Vector3 eye,Vector3 end,Vector3 focus,float angle)
                =>BorderLens(name,Vector3.Lerp(eye,end,Glide34(t,a,b)),focus,angle);
            void Booth(float a,float b) =>Take("passport_desk",a,b,new Vector3(.005f,1.831f,.457f),
                new Vector3(-.198f,1.995f,.344f),AlertOfficer,50.61f);
            void Grumble(float a,float b) =>Take("general",a,b,new Vector3(-.716f,1.711f,1.73f),
                new Vector3(-.592f,1.865f,1.426f),GeneralSpot+new Vector3(-.039f,1.946f,.075f),37.47f);
            if(scanning)
            {
                if(t<2.176f) Take("Belt",0,2.176f,new Vector3(3.88f,2.751f,3.022f),
                    new Vector3(3.194f,2.83f,3.288f),new Vector3(.908f,1.345f,-.021f),43.48f);
                else if(t<4.06f) Take("Screen",2.176f,4.06f,new Vector3(-.05f,1.964f,2.882f),
                    new Vector3(-.346f,1.636f,2.407f),new Vector3(-.699f,1.514f,.883f),31.47f);
                else if(t<8.671f) Booth(4.06f,8.671f);
                else if(t<12.036f) Take("Refused",8.67f,12.036f,new Vector3(.182f,2.159f,1.523f),
                    new Vector3(.075f,2.083f,1.291f),GeneralSpot+new Vector3(-.052f,1.935f,.07f),38.88f);
                else Take("Follow",12.036f,14.13f,new Vector3(-.145f,2.272f,4.597f),
                    new Vector3(-.546f,1.623f,5.183f),new Vector3(.876f,1.188f,1.14f),52.75f);
                return;
            }
            if(t<2.35f) Take("Detector",0f,2.35f,new Vector3(4.594f,2.48f,2.689f),
                new Vector3(4.374f,2.333f,1.186f),new Vector3(.713f,1.258f,-.66f),43.219f);
            else if(t<5.048f) Booth(2.35f,5.048f);
            else if(t<6.914f) Take("Luggage",5.04f,6.917f,new Vector3(2.492f,2.701f,4.343f),
                new Vector3(1.972f,2.6f,4.22f),new Vector3(.837f,1.366f,.201f),39.7f);
            else if(t<9.896f) Grumble(6.914f,9.9f);
            else if(t<11.984f) Take("Inspection",9.896f,11.985f,new Vector3(.143f,2.79f,2.489f),
                new Vector3(.887f,2.61f,2.536f),new Vector3(BeltX,1.192f,.817f),38.23f);
            else if(t<14.359f) Booth(11.98f,14.359f);
            else if(t<16.961f) Grumble(14.36f,16.96f);
            else Take("Seized",16.961f,18.55f,new Vector3(.126f,2.326f,3.626f),
                new Vector3(-.068f,2.581f,4.017f),new Vector3(.646f,1.363f,.038f),41.013f);
        }
    }
}

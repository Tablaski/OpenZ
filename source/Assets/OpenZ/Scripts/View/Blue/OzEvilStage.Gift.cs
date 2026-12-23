// OpenZ (GPL-3.0). Both passengers and the announcer use the same audio clock.
using UnityEngine;
using OpenZ.View;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        const float Run8=13.276f;
        void BeginGift(OzBlueScene sc)
        {
            BeginDeparture(sc);
            ResetEvilZod(Traveller8);
            ResetSidekick(Porter8,true);
            skMood=SkMood.Confused;
            if(eyeL!=null) eyeL.cur=Preset(skMood,true);
            if(eyeR!=null) eyeR.cur=Preset(skMood,false);
            skNextBlink=99f;
            caseGrip.localPosition=Luggage8;
            caseGrip.localRotation=Quaternion.Euler(0,79f,0f);
            souvenir8.localPosition=Display8;
        }

        void EndGift()
        {
            if(ez?.Rig!=null) ez.Rig.StopWalk(.12f);
            if(sk?.Rig!=null) sk.Rig.StopWalk(.12f);
        }

        void FrameGift(float t,float dt)
        {
            float clerk=Cue34(1),globe=Cue34(2),pa=Cue34(3),call=Cue34(4),cold=Cue34(5);
            OzPassportClerk.Pose(officer,clock,DepartureMouth,0f);
            float glance=Beat34(t,2.38f,3.07f,clerk-.42f,clerk+.16f);
            float drop=Rise34(t,globe+.82f,globe+1.57f);
            if(clerkHead) clerkHead.localRotation*=Quaternion.Euler(-5f+14f*glance+13f*drop,3f-16f*glance+18f*drop,2f);
            MoveGate(Rise34(t,16.908f,17.889f));
            planet8.localRotation=Quaternion.Euler(-3f,94f+25f*t,-18f);
            if(t<Run8) AtTheTill8(t,dt,clerk,globe,pa);
            else GateDash8(t,dt,cold);
            PlaceFloorShadows();
            GiftCamera8(t,clerk,globe,pa,call,cold);
        }

        void AtTheTill8(float t,float dt,float clerk,float globe,float pa)
        {
            float point=Beat34(t,1.91f,2.93f,clerk-.33f,clerk+.24f);
            float mine=Beat34(t,globe+.49f,globe+1.37f,8.48f,9.026f);
            float no=Beat34(t,globe-.19f,globe+.08f,globe+.19f,globe+.526f);
            float ear=Rise34(t,8.537f,9.081f);
            float turn=Rise34(t,pa+.86f,pa+2.69f);
            float snatch=Rise34(t,11.242f,11.829f);
            float lift=Rise34(t,11.829f,12.487f);
            var view=Vector3.Lerp(ClerkEyes,transform.TransformPoint(Display8),point);
            view=Vector3.Lerp(view,transform.TransformPoint(new Vector3(-.112f,2.259f,3.164f)),mine);
            view=Vector3.Lerp(view,transform.TransformPoint(new Vector3(1.642f,3.572f,6.109f)),ear);
            General34(t,dt,(-55f+31f*point+14f*mine)*(1f-turn),4.2f+5.9f*point-8f*mine+3f*snatch,
                1.4f*point-1.6f*mine+3.7f*snatch,5f*mine+8f*point+2.4f*snatch,
                1.4f+3.91f*mine+2.8f*ear,.025f+.067f*point+.047f*snatch,view,
                4f*point-3.69f*mine-6f*ear,-3f*point+2f*mine-5f*ear+7f*no);
            var r=ez.Rig;
            var hand=Vector3.Lerp(r.Local(.598f,1.348f,.212f),r.Local(.347f,1.519f,.731f),point);
            hand=Vector3.Lerp(hand,r.Local(.34f,1.94f,.388f),mine);
            hand=Vector3.Lerp(hand,r.Local(.756f,1.936f,.348f),ear*(1f-snatch));
            hand=Vector3.Lerp(hand,transform.TransformPoint(Luggage8)+.145f*lift*Vector3.up,snatch);
            Hand34(false,r.Local(-.529f,1.284f,.096f),.12f+.51f*no);
            Hand34(true,hand,.106f+.674f*ear*(1f-snatch),point,transform.TransformPoint(Display8));
            // Close fingers before lifting the case off the rest.
            var catchAt=Rise34(t,11.744f,11.913f);
            caseGrip.position=Vector3.Lerp(transform.TransformPoint(Luggage8),r.HandPoint(true),catchAt);
            caseGrip.localRotation=Quaternion.Euler(1.8f*lift,79f,-3.15f*lift);

            var aide=sk.Rig;
            float hold=Rise34(t,10.837f,11.55f);
            float up=Rise34(t,11.553f,12.176f);
            float away=Rise34(t,12.123f,Run8);
            float study=Beat34(t,1.713f,2.462f,4.35f,4.817f)+Beat34(t,10.3f,10.859f,11.8f,12.365f);
            var look=Vector3.Lerp(r.Head.position,transform.TransformPoint(Display8),study);
            look=Vector3.Lerp(look,transform.TransformPoint(new Vector3(.889f,2.984f,6.49f)),Mathf.Max(away,ear*(1f-study)));
            float blink=Beat34(t,4.417f,4.49f,4.552f,4.638f)+Beat34(t,9.394f,9.474f,9.531f,9.626f);
            float yaw=(-82f+17f*(1f-hold))*(1f-away);
            Corporal34(t,dt,yaw,2.913f+6f*study+3f*away,-4f+4f*up,2.1f*study,.033f*study,look,
                ear>.5f?SkMood.Worried:mine>.5f?SkMood.Confused:SkMood.Neutral,blink);
            var c=Vector3.Lerp(transform.TransformPoint(Display8),aide.Local(.003f,.585f,.373f),up);
            CarryWorld8(c,Mathf.Lerp(-82f,yaw,up),hold);
        }

        void CarryWorld8(Vector3 center,float angle,float grip)
        {
            var a=sk.Rig;
            souvenir8.position=center;
            souvenir8.localRotation=Quaternion.Euler(0,angle,0);
            for(int i=0;i<2;i++)
            {
                bool rhs=i==1;
                float s=rhs?1f:-1f;
                Vector3 side=s*souvenir8.right;
                var wrist=center+side*.279f-.077f*Vector3.up-.097f*souvenir8.forward;
                var rest=a.Local(s*.327f,.425f,.115f);
                a.IkArm(rhs,Vector3.Lerp(rest,wrist,grip),a.Right*s-Vector3.up*.45f-a.Fwd*.31f);
                var desired=Quaternion.LookRotation(.8f*souvenir8.forward-.57f*side,.86f*side+.46f*souvenir8.forward)*
                    (rhs?passBindR:passBindL);
                a.TwistSpread(rhs,desired,.94f*grip);
            }
        }

        void GateDash8(float t,float dt,float cold)
        {
            var r=ez.Rig;
            var a=sk.Rig;
            if(!gateStarted)
            {
                gateStarted=true;
                a.WalkRate=r.WalkRate=1f;
                sk.Root.localScale=Vector3.one*SkScale;
                r.StartWalkCut();
                a.StartWalkCut();
            }
            // Accelerate for the first two steps, then keep the stride distance
            // of each source take. The Corporal is already one pace ahead.
            float sec=Mathf.Max(t-Run8,0);
            const float launch=.414f;
            float run=(sec<launch ? sec*sec/(2f*launch) : sec-launch*.5f)*2.438f;
            float delta=Mathf.Max(0,run-gateRun);
            gateRun=run;
            float aside=Beat34(t,cold-.033f,cold+.44f,End34(5)-.49f,End34(5)+.164f);
            float appeal=Beat34(t,cold+.575f,cold+1.286f,End34(5)-.116f,End34(5)+.281f);

            ez.Root.localPosition=Traveller8+new Vector3(.149f*Rise34(t,13.43f,15.632f),-.135f*r.Scale-.002f,run);
            ezYaw=ezYawGoal=1.47f;
            ApplyYaw(ez,ezYaw);
            float stride=r.WalkSpeed>.7f && r.WalkSpeed<2.8f?r.WalkSpeed:1.93f*r.Scale;
            if(!r.TickWalk(delta/stride)) r.ResetToRest();
            else PlantPassengerBoots(NorthGate);
            r.Lean(8.7f-4f*aside,1.87f*aside,-8.7f*aside);
            r.LookAt(r.Local(-1.61f*aside,2.12f-.71f*aside,1.64f),1f,38f,17f,.42f);
            r.HeadAdd(-1.73f*ezMouthSmooth,-4f*aside,0f);
            TickJawAndEyes(dt);
            float swing=Mathf.Sin(2f*Mathf.PI*r.WalkPhase);
            CarryCase(swing,1f,1f-Rise34(t,Run8,13.826f));
            if(appeal>0f)
            {
                Hand34(false,Vector3.Lerp(r.HandPoint(false),r.Local(-.573f,1.669f,.575f),appeal),.17f+.761f*appeal);
                r.PalmTo(false,Vector3.up,.71f*appeal);
            }
            r.FinishWalkBlend();

            float answer=Beat34(t,14.791f,15.534f,16.836f,17.38f);
            float threshold=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.21f,.45f,Mathf.Abs(Porter8.z+run-NorthGate+.288f)));
            sk.Root.localPosition=Porter8+new Vector3(-.127f*Rise34(t,Run8,15.276f),.047f*threshold,run);
            skYaw=skYawGoal=-2f+11f*answer;
            ApplyYaw(sk,skYaw);
            if(!a.TickWalk(delta/Mathf.Max(.60f,a.WalkSpeed))) a.ResetToRest();
            a.Lean(10.47f,0,9f*answer);
            a.LookAt(a.Local(2f*answer,1.349f+.6f*answer,2f-2.37f*answer),1f,53f,19f,.357f);
            a.HeadAdd(-2.87f*skMouthSmooth,3f*answer,0);
            skMood=answer>.33f?SkMood.Scared:SkMood.Worried;
            skGazeX=-.655f*answer;
            float blink=Beat34(t,15.783f,15.886f,15.954f,16.021f);
            if(eyeL!=null && eyeR!=null){ApplyEye(eyeL,dt,blink);ApplyEye(eyeR,dt,blink);}
            float bob=Mathf.Cos(a.WalkPhase*4f*Mathf.PI);
            CarryWorld8(a.Local(0,.58f+.018f*bob,.381f),skYaw,1f);
            a.FinishWalkBlend();
        }

        void GiftCamera8(float t,float clerk,float globe,float pa,float call,float cold)
        {
            void Take(string name,float start,float end,Vector3 from,Vector3 to,Vector3 at,float fov)
                => BorderLens(name,Vector3.Lerp(from,to,Glide34(t,start,end)),at,fov);
            var me=Traveller8+new Vector3(-.097f,1.994f,.054f);
            if(t<2.46f)
                Take("Volcano gifts",-.39f,2.46f,new Vector3(2.37f,2.711f,4.741f),new Vector3(1.69f,2.301f,4.433f),
                    new Vector3(-.214f,1.51f,-.243f),40.52f);
            else if(t<clerk-.127f)
                Take("One globe",2.46f,clerk,new Vector3(-1.655f,1.317f,1.919f),new Vector3(-1.525f,1.213f,1.716f),
                    new Vector3(.044f,.80f,1.015f),34.541f);
            else if(t<globe-.127f)
                Take("Gift wrap",clerk,globe,new Vector3(.26f,1.842f,1.452f),new Vector3(.187f,1.874f,1.242f),
                    new Vector3(-1.214f,1.81f,-.452f),29.526f);
            else if(t<pa-.24f)
                Take("Mine",globe,pa,new Vector3(-.577f,1.75f,1.686f),new Vector3(-.439f,1.828f,1.545f),me+Vector3.up*.039f,38.78f);
            else if(t<11.326f)
                Take("Gate Z",pa-.24f,11.326f,new Vector3(.057f,2.717f,6.162f),new Vector3(.847f,3.063f,6.789f),
                    new Vector3(.637f,3.162f,NorthGate-.167f),44.219f);
            else if(t<call-.127f)
                Take("No receipt",11.326f,call,new Vector3(1.02f,1.637f,4.597f),new Vector3(.77f,1.206f,4.437f),
                    new Vector3(.51f,1.242f,.329f),36.4f);
            else if(t<cold-.127f)
                BorderLens("Off we go",new Vector3(-.598f,1.218f,3.024f+gateRun),new Vector3(.234f,.826f,1.081f+gateRun),35f);
            else if(t<16.96f)
            {
                float u=Glide34(t,cold,16.96f);
                var eye=new Vector3(-1.885f+.364f*u,1.691f-.421f*u,2.184f+gateRun);
                BorderLens("Long johns",eye,new Vector3(.478f,1.453f,.136f+gateRun),44.1f);
            }
            else
            {
                float u=Glide34(t,16.96f,18.64f);
                BorderLens("Final call",new Vector3(1.303f-1.002f*u,1.26f+.114f*u,4.183f+u*1.215f),
                    new Vector3(.54f,1.925f,NorthGate-.24f),40.4f);
            }
        }
    }
}

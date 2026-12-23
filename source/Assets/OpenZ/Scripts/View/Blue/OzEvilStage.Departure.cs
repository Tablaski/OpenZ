// OpenZ, GPL-3.0
// L04 Blue customs. Same cast and counter as the arrival. This time the
// reader admits the passenger to the next planet's boarding tunnel.
using OpenZ.View;
using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        internal float DepartureMouth { private get; set; }
        static readonly Vector3 EZPassenger = new Vector3(.523f,0f,-.176f);
        const float GateCall = .62f, GateStride = .518f;
        const float GateZ = 4.097f;
        float gateRun;
        bool gateStarted;
        int gateStep;

        void BeginDeparture(OzBlueScene sc)
        {
            scene = sc;
            field34 = false;
            reportLive = reportWon = true;
            reportSetup = reportB = false;
            previous34 = -sc.preroll - .01f;
            pointer34 = new[] { ez.Rig.Find("mixamorigRightHandIndex1"), ez.Rig.Find("mixamorigRightHandIndex2"),
                ez.Rig.Find("mixamorigRightHandIndex3") };
            ResetEvilZod(EZPassenger);
            ResetSidekick(SKReport,false);
            gateStarted=false;
            gateStep=1;
            gateRun=0f;
        }

        void FrameDeparture(float t,float dt,bool silent)
        {
            float yes=Cue34(1), contact=End34(1)+GateCall;
            float since=t-contact;
            float phase=Rise34(t,-1.591f,-1.115f);
            float settle=Beat34(t,-1.135f,-1.086f,-1.044f,-.934f);
            departureFlap.localRotation=Quaternion.Euler(180f*phase+2.6f*settle,0,0);
            float gate=Rise34(since,1.492f,2.669f);
            MoveGate(gate);
            float hop=since>0 && since<.254f ? .025f*Mathf.Sin(Mathf.PI*since/.254f) : 0f;
            inkTray.localPosition=new Vector3(-.628f,CounterY+hop,.054f);
            inkTray.localRotation=Quaternion.Euler(142f*hop,-11f,-98f*hop);
            if(seal.activeSelf!=(since>=0)) seal.SetActive(since>=0);
            OzPassportClerk.Pose(officer,clock,DepartureMouth,Mathf.InverseLerp(-.43f,.43f,since));
            // Look at the case, back to the customer, then down at his passport.
            float glance=Beat34(t,.069f,End34(0)*.449f,End34(0)*.56f,End34(0));
            float die=Beat34(since,-.675f,-.23f,.25f,.862f);
            float next=Rise34(since,.49f,1.526f);
            float call=Beat34(t,Cue34(2)-.112f,Cue34(2)+.18f,Cue34(2)+.39f,End34(2));
            if(clerkHead)
                clerkHead.localRotation*=Quaternion.Euler(-7.3f+13.3f*glance+16f*die+3.1f*next-5.7f*call,
                    -9.85f*glance+8.54f*die+21.4f*next,2.16f*glance-.715f*next);
            if(since<GateStride) PassportAnswer(t,dt,yes,since);
            else BoardFlight(since,scene.length+scene.tail-contact,silent);

            if(dt>0f) for(int i=0;i<queue.Length;i++)
            {
                var anim=queue[i];
                anim.speed=.55f+.076f*i;
                anim.Update(dt);
                anim.speed=0f;
            }
            GateCoverage(t,yes,contact);
            PlaceFloorShadows();
            if(silent) return;
            Accent34(t,-1.687f,"Sfx/oz_arrivals_chime",-9.5f,.98f,"gate tone");
            Accent34(t,-1.129f,"Sfx/sd_ui_click_b",-15.8f,.77f,"flap",true);
            Accent34(t,contact-.394f,"Sfx/SoundV3/s3_ui_paper_slide_a",-19.1f,.96f,"passport",true);
            Accent34(t,contact,"Sfx/sd_ui_stamp",-3.6f,.915f,"departed");
            Accent34(t,contact+1.236f,"Sfx/sd_ui_click_a",-14.7f,1.196f,"admitted");
            Accent34(t,contact+1.505f,"Sfx/sd_door_heavy_open_a",-19.4f,1.178f,"airlock");
        }

        void PassportAnswer(float t,float dt,float yes,float since)
        {
            float consider=Beat34(t,.125f,End34(0)*.48f,End34(0)*.563f,yes-.21f);
            float lean=Beat34(t,yes-.326f,yes+.25f,yes+.649f,yes+1.217f);
            float nod=Beat34(t,yes+.055f,yes+.311f,yes+.38f,yes+.678f);
            float turn=Rise34(since,-.22f,GateStride);
            var r=ez.Rig;
            var gaze=Vector3.Lerp(ClerkEyes,transform.TransformPoint(new Vector3(.016f,1.661f,1.274f)),consider);
            gaze=Vector3.Lerp(gaze,transform.TransformPoint(new Vector3(.889f,2.122f,3.719f)),turn);
            General34(t,dt,Mathf.Lerp(-34f-7.57f*lean,3f,turn),1.38f+12.61f*lean,
                -2.184f*lean,1.217f-4.1f*consider,2.19f-1.715f*lean,.009f+.054f*lean,gaze,
                -.873f+4.582f*nod,-2.14f*consider);
            Hand34(false,r.Local(-.491f,1.254f+.082f*lean,.202f),.15f);
            CarryCase(0f,turn,consider);
        }

        // Match the step distance to the feet measured from this actor's
        // real take. A frame during the insert absorbs the turn to the gate.
        void BoardFlight(float since,float finish,bool silent)
        {
            var r=ez.Rig;
            if(!gateStarted)
            {
                gateStarted=true;
                r.WalkRate=1f;
                r.StartWalkCut();
            }
            float u=Mathf.InverseLerp(GateStride,finish,since);
            const float launch=.147f;
            float travel=u<launch ? u*u/(2f*launch) : u-.5f*launch;
            float run=5.939f*travel/(1f-.5f*launch);
            float delta=Mathf.Max(0,run-gateRun);
            gateRun=run;
            var dir=new Vector3(.045f,0,.998987f);
            ez.Root.localPosition=EZPassenger+dir*run-Vector3.up*(.135f*r.Scale+.002f);
            ezYaw=ezYawGoal=2.579f;
            ApplyYaw(ez,ezYaw);
            float pace=r.WalkSpeed>.7f && r.WalkSpeed<2.8f ? r.WalkSpeed : 1.93f*r.Scale;
            if(!r.TickWalk(delta/pace)) r.ResetToRest();
            else PlantPassengerBoots();
            r.Lean(2.236f,0f,0f);
            r.LookAt(transform.TransformPoint(ez.Root.localPosition+new Vector3(.127f,2.193f,3.277f)),1f,19f,11f,.316f);
            r.HeadAdd(-1.37f,1.917f,0f);
            TickJawAndEyes(0f);
            float wave=Mathf.Sin(2f*Mathf.PI*r.WalkPhase);
            CarryCase(wave,1f,0f);
            // The heel lands before the ankle reaches its lowest point.
            int parity=Mathf.Repeat(r.WalkPhase-.245f,1f)<.5f ? 0 : 1;
            if(!silent && parity!=gateStep && run>.083f)
                Sfx(LightSteps[parity+2],-15.15f-2f*u,.766f+.042f*parity,"boarding",sfxB);
            gateStep=parity;
        }

        // Left/right ankle rise in mm. Sampled through the actual skinned
        // EvilZod walk at half-frame intervals, after lowering the pelvis.
        // This keeps the original foot roll and clears the high gate sill.
        static readonly byte[] BoardingLiftMm =
        {
            76,19,90,19,91,17,97,16,90,15,97,13,102,11,103,10,99,7,93,6,85,4,82,2,
            81,1,83,1,85,1,86,1,86,3,80,6,72,5,65,3,55,1,49,1,44,1,40,1,
            35,1,33,1,31,1,30,1,28,1,27,12,25,20,24,27,22,25,22,22,20,11,19,13,
            18,8,17,17,14,33,11,55,8,71,6,84,2,96,1,94,1,93,1,87,1,82,4,72,
            6,59,7,50,1,40,1,33,1,29,1,29,1,27,1,26,1,25,1,24,11,22,35,22,
            49,20,68,21,
        };

        void PlantPassengerBoots(float sill=GateZ)
        {
            var r=ez.Rig;
            if(!r.HasLegs)return;
            float p=Mathf.Repeat(r.WalkPhase,1f)*(BoardingLiftMm.Length/2);
            int i=(int)p;
            int lo=i*2, hi=(lo+2)%BoardingLiftMm.Length;
            void Boot(int side,Transform up,Transform knee,Transform ankle)
            {
                float lift=.001f*r.Scale*Mathf.Lerp(BoardingLiftMm[lo+side],BoardingLiftMm[hi+side],p-i);
                float fromGate=Mathf.Abs(transform.InverseTransformPoint(ankle.position).z-(sill-.288f));
                lift+=.042f*(1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.2f,.37f,fromGate)));
                var bend=Vector3.ProjectOnPlane(knee.position-up.position,ankle.position-up.position);
                var pole=r.Fwd+r.Right*(side==0 ? -.12f : .12f);
                if(bend.sqrMagnitude>.0001f*r.Scale*r.Scale && Vector3.Dot(bend.normalized,pole)>.4f)
                    pole=Vector3.Lerp(bend.normalized,pole,.2f);
                var rot=ankle.rotation;
                r.IkChain(up,knee,ankle,ankle.position+Vector3.up*lift,pole);
                ankle.rotation=rot;
            }
            Boot(0,r.UpLegL,r.LegL,r.FootL);
            Boot(1,r.UpLegR,r.LegR,r.FootR);
        }

        void CarryCase(float swing,float turn,float lift)
        {
            var r=ez.Rig;
            var hand=r.Local(.661f+.067f*lift+.032f*turn,1.204f+.135f*lift+.013f*swing*swing,
                .149f+.051f*lift+.132f*swing);
            Hand34(true,hand,.043f);
            caseGrip.position=r.HandPoint(true);
            caseGrip.localRotation=Quaternion.Euler(1.48f+1.41f*lift,5f+74f*turn,1.95f*lift-6.427f*swing);
        }
    }
}

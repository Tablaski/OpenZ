// OpenZ (GPL-3.0). Dot. Shared support contact, sprinting feet keep
// planted on contact. The two robots have different stride lengths and timing.
using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        const float DotChaseRate=2.868f;
        const float DotCycle=2.521f;
        const float DotOffset=39f;
        static readonly string[] DotFoot={"Sfx/sd_step_robot_sand_02","Sfx/sd_step_robot_sand_04",
            "Sfx/sd_step_robot_sand_01","Sfx/sd_step_robot_sand_03"};

        static void DotLeg(OzPoseRig body,bool left,float phase,bool general)
        {
            float side=left ? -1f : 1f;
            float cycle=Mathf.Repeat(phase+(left?.5f:0f),1f);
            var thigh=left ? body.UpLegL : body.UpLegR;
            var shin=left ? body.LegL : body.LegR;
            var boot=left ? body.FootL : body.FootR;
            if(!thigh || !shin || !boot) return;
            Vector3 at, pole=body.Fwd+body.Right*(side*.208f);
            float pitch;
            if(general)
            {
                const float touch=.347f;
                float stride=DotChaseRate/(DotCycle*.783f)*touch;
                float u=Mathf.InverseLerp(touch,1,cycle);
                float rise=Mathf.Sin(Mathf.PI*u);
                float w=cycle<touch ? 1f-cycle/touch : Rise34(u,.133f,.928f);
                float y=boot.position.y-body.Root.position.y;
                at=body.Local(.258f*side,y+.299f*rise,.016f+(w-.5f)*stride-.142f*Mathf.Sin(2f*Mathf.PI*u));
                pitch=rise*(53.54f-75.1f*u);
            }
            else
            {
                // In contact the toe moves backwards exactly as fast as the
                // paired roots advance. Curl back and up during the fly phase.
                const float touch=.283f;
                float stride=DotChaseRate/DotCycle*touch;
                float u=Mathf.InverseLerp(touch,1,cycle);
                float rise=Mathf.Sin(Mathf.PI*u);
                float w=cycle<touch ? 1f-cycle/touch : Rise34(u,.133f,.953f);
                at=body.Local(side*.126f,.098f+.102f*rise,.023f+(w-.5f)*stride);
                pitch=rise*(36f-54f*u);
            }
            Quaternion planted=boot.rotation;
            body.IkChain(thigh,shin,boot,at,pole);
            boot.rotation=Quaternion.AngleAxis(pitch,body.Right)*planted;
        }

        void DotPair(float t,float age,float dt,bool silent)
        {
            var a=sk.Rig; var b=ez.Rig;
            float phase=age*DotCycle+.153f;
            float angle=phase*2f*Mathf.PI;
            float step=Mathf.Sin(angle), lift=.5f+.5f*Mathf.Cos(angle*2f-4.91f);
            float run=age*DotChaseRate;
            float start=Cue34(3), end=End34(3);
            float turn=Beat34(t,start-.334f,start+.277f,end-.547f,end+.014f);
            float panic=Rise34(t,end-.147f,end+.213f);
            var origin=new Vector3(DotOffset,0,run);
            sk.Root.localPosition=origin+new Vector3(.407f+.023f*step,0f,.062f);
            ez.Root.localPosition=origin+new Vector3(-.485f+.022f*step,0f,-.163f);
            Vector3 watch=transform.TransformPoint(origin+new Vector3(-.411f,1.776f,.248f));
            Vector3 forward=transform.TransformPoint(origin+new Vector3(.09f,1.358f,4.15f));
            Corporal34(t,dt,-1.95f,9.3f+2.01f*step,-5.7f+3.16f*step,1.03f-3.16f*turn,.018f,
                Vector3.Lerp(forward,watch,turn),SkMood.Scared,Beat34(age,.245f,.307f,.361f,.419f));
            a.Hips.position+=Vector3.up*(-.042f+.072f*lift);
            DotLeg(a,true,phase,false); DotLeg(a,false,phase,false);

            float second=age*DotCycle*.783f+.314f;
            float drive=Mathf.Sin(Mathf.PI*2f*second);
            General34(t,dt,2.13f,13.61f+2.64f*drive,4.27f+2.7f*drive,4.8f*drive,
                1.77f+.94f*lift,.194f+.048f*Mathf.Sin(second*Mathf.PI*4f),Vector3.Lerp(SkHeadWorld+Vector3.up*.699f,forward,panic),
                -2.31f+3.7f*step,4.02f*turn);
            DotLeg(b,true,second,true); DotLeg(b,false,second,true);
            // The left mitten catches the General below his right gauntlet.
            // Neither hand is detached from its own arm or assigned to a prop.
            Vector3 hold=a.ArmL.position-a.Right*.195f+Vector3.up*.281f+a.Fwd*(.144f+.031f*drive);
            Hand34(true,hold+Vector3.up*.081f,.08f);
            // Reconcile reach in both directions. The actors run at different
            // cadences, the smaller robot mustn't be left short of the contact.
            Vector3 pole=-a.Right*.75f+Vector3.down-a.Fwd*.441f;
            Vector3 goal=b.HandPoint(true)-Vector3.up*.086f-a.Fwd*.013f;
            a.IkArm(false,goal,pole);
            Vector3 gap=a.HandL.position-goal;
            if(gap.sqrMagnitude>.000121f)
            {
                Hand34(true,b.HandPoint(true)+gap*.94f,.08f);
                a.IkArm(false,b.HandPoint(true)-Vector3.up*.086f-a.Fwd*.013f,pole);
            }
            CarryDot(t,lift,turn,step,true);
            Hand34(false,b.Local(-.649f,1.614f+.356f*panic+.162f*drive,.351f+.201f*drive),.35f+.42f*panic);
            int next=Mathf.FloorToInt(phase*2f);
            if(!silent && dotSteps!=next && dotSteps>=0)
                Sfx("OpenZ/Audio/"+DotFoot[next%4],-18.42f,1.29f+.044f*(next%4),"rapid steps",sfxB);
            dotSteps=next;

            float impact=Beat34(age,.146f,.211f,.292f,.68f)+.58f*Beat34(age,1.72f,1.833f,1.85f,2.266f);
            float quiet=OzMotion.Reduced ? 0f : 1f;
            float drift=Glide34(t,dotReveal,end+1.395f);
            float tight=Beat34(t,start-.138f,start+.451f,end-.237f,end+.172f);
            float hit=quiet*impact;
            var shake=new Vector3(.019f*Mathf.Sin(age*73f),.036f*Mathf.Sin(age*53f),.012f)*hit;
            Vector3 eye=origin+new Vector3(-.401f+1.173f*drift,.829f+.19f*drift+.008f*quiet*step,
                4.431f+.313f*drift-.381f*tight)+shake;
            Vector3 gaze=origin+new Vector3(-.026f+.094f*tight,1.197f-.023f*tight-.043f*drift,.06f);
            Shot34("That's us",eye,gaze,36.078f-.93f*tight+1.18f*drift);
            cam.transform.localRotation*=Quaternion.AngleAxis(.62f*hit*Mathf.Sin(69f*age)+.294f*quiet*step,Vector3.forward);
            dof.gaussianStart.value=Vector3.Distance(eye,gaze)+3.7f;
            dof.gaussianEnd.value=dof.gaussianStart.value+23f;
            dof.gaussianMaxRadius.value=.64f;
            PlaceCharacterLights();
            dotLight.intensity=(1f+impact*4.85f)*11.48f;
            dotLight.transform.localPosition=new Vector3(-1.17f+2.12f*panic,2.48f+impact,-9.736f);
            if(rimB) rimB.color=Color.Lerp(new Color(.45f,.61f,1f),new Color(1f,.282f,.061f),.37f+.56f*impact);
            if(skRim) skRim.color=Color.Lerp(new Color(.66f,.78f,1f),new Color(1f,.351f,.074f),.58f+.39f*impact);
        }
    }
}

// OpenZ, GPL-3.0
// Same one-take speech as A. At the cut we discover the real second camera.
using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        static readonly Vector3 OperatorMark = new Vector3(.929f,.652f,.779f);
        bool inRetake;
        int previousLCD;

        void EndRetake()
        {
            if(retakeSet) retakeSet.gameObject.SetActive(false);
            if(inRetake && sk?.Root) ResetSidekick(SKReport,false);
            inRetake=false;
        }

        // Two wrists on one rigid prop. Keep a little bend at both elbows by
        // fitting the rig to their common reach before solving either arm.
        void HoldHandycam(float t,float lower,float check,float recoil,float drop,float thumb)
        {
            var a=sk.Rig;
            var pivot=a.Local(.019f+.03f*lower,.917f-.223f*lower-.115f*drop+.049f*recoil,
                .327f+.024f*lower-.024f*recoil);
            var boss=ez.Rig.Head.position+Vector3.up*.067f;
            var aimed=Quaternion.LookRotation(boss-pivot,Vector3.up);
            var rest=transform.rotation*Quaternion.Euler(4f+7f*drop-14f*check,-92f+16f*check+7f*drop,2f+4f*check-5f*recoil);
            float motion=OzMotion.Reduced ? .12f:1f;
            var rot=Quaternion.Slerp(aimed,rest,lower)
                * Quaternion.Euler((.87f*Mathf.Sin(3.43f*t)-2f*thumb)*motion,.55f*Mathf.Sin(2.1f*t)*motion,0);
            Vector3 right=rot*new Vector3(.188f,-.095f,-.108f+.022f*thumb);
            Vector3 left=rot*new Vector3(-.156f,-.13f,.043f);
            float Reach(Transform arm,Transform fore,Transform hand)
                => Vector3.Distance(arm.position,fore.position)+Vector3.Distance(fore.position,hand.position)-.024f;
            float ra=Reach(a.ArmR,a.ForeArmR,a.HandR),la=Reach(a.ArmL,a.ForeArmL,a.HandL);
            Vector3 rc=a.ArmR.position-right,lc=a.ArmL.position-left;
            for(int j=0;j<5;j++)
            {
                pivot=rc+Vector3.ClampMagnitude(pivot-rc,ra);
                pivot=lc+Vector3.ClampMagnitude(pivot-lc,la);
            }
            handycam.SetPositionAndRotation(pivot,rot);
            for(int side=-1;side<=1;side+=2)
            {
                bool rhs=side>0;
                var wrist=pivot+(rhs?right:left);
                a.IkArm(rhs,wrist,a.Right*side*.73f-Vector3.up*.823f-a.Fwd*.37f);
                var bend=(rhs?26f:34f)*Mathf.Deg2Rad;
                var fingers=rot*new Vector3(-side*Mathf.Sin(bend),0,Mathf.Cos(bend));
                var axis=rot*new Vector3(side*Mathf.Cos(bend),0,Mathf.Sin(bend));
                var grip=Quaternion.LookRotation(fingers,axis)*(rhs?passBindR:passBindL);
                a.TwistSpread(rhs,grip,.89f);
            }
        }

        void RetakeReport(float t,float dt,bool silent)
        {
            if(!inRetake)
            {
                // Both the face emissive and the two lens sprites drop on the hard cut.
                AimReportLenses(0f);
                if(triumphGlow && ez.BodyMat) ez.BodyMat.SetVector("_EmissionColor",savedEyeLight);
                ResetSidekick(OperatorMark,true);
                skNextBlink=99f;
                retakeSet.gameObject.SetActive(true);
                previousLCD=-1;
                inRetake=true;
            }
            float cue=Cue34(1), praise=Cue34(2), order=Cue34(3);
            float x=t-cue, y=t-praise, z=t-order;
            float cut=Beat34(x,-.1f,.12f,.218f,.641f);
            float release=Rise34(x,.10f,.843f);
            float ask=Beat34(x,.702f,1.334f,1.98f,2.528f);
            float notice=Rise34(y,3.54f,4.39f);
            float confession=Rise34(y,5.97f,6.956f);
            float again=Beat34(y,8.107f,8.57f,8.83f,9.33f);
            float jawDrop=Beat34(z,-.386f,-.105f,.007f,.289f);
            float damn=Beat34(z,.006f,.251f,.36f,.966f);
            float repeat=Beat34(z,.9f,1.69f,2.034f,2.849f);
            float point=Beat34(z,2.688f,3.41f,4.243f,4.957f);
            float scold=Beat34(z,4.578f,5.312f,5.825f,6.676f);
            float final=Rise34(z,5.76f,6.68f);
            float inspect=Beat34(y,3.338f,4.485f,5.364f,6.686f);
            float lookDown=Beat34(z,3.241f,4.222f,4.684f,5.729f)+.72f*final;
            float lower=Rise34(x,.234f,1.344f);
            float recoil=Beat34(z,-.022f,.286f,.389f,.889f)+.66f*scold;
            float dim=Rise34(y,6.21f,7.77f);
            float trigger=Beat34(z,3.763f,4.041f,4.272f,4.627f);
            int state=z<3.968f?0:z<4.553f?1:2;
            if(state!=previousLCD)
            {
                camDisplay.GetComponent<Renderer>().sharedMaterial=state==0?standbyMat:state==1?recordingMat:emptyMat;
                tallyLamp.gameObject.SetActive(state==1);previousLCD=state;
            }
            var gazeDown=transform.TransformPoint(OperatorMark+new Vector3(-.22f,.773f,.19f));
            var face=transform.TransformPoint(OperatorMark+new Vector3(-.098f,1.072f,.127f));
            var lens=transform.TransformPoint(OperatorMark+new Vector3(-.413f,1.011f,.025f));
            var off=transform.TransformPoint(new Vector3(3.405f,1.877f,-1.34f));
            var gaze=Vector3.Lerp(lens,face,release);
            gaze=Vector3.Lerp(gaze,gazeDown,.693f*inspect+.99f*damn+.48f*scold);
            gaze=Vector3.Lerp(gaze,off,point*.786f);
            float turn=24f+29f*release+8f*ask-6f*damn+13f*point-9f*final;
            General34(t,dt,turn,2.7f*cut-.42f*release+5.73f*ask+4.39f*confession-5.31f*jawDrop+
                7.24f*damn+4.12f*repeat-1.11f*point+6.78f*scold,
                1.94f*cut-2.67f*release-4.1f*ask+3.46f*repeat+2.7f*point,
                7f*ask-3.08f*release+8.45f*point,
                2.43f-2.03f*release+1.4f*cut+1.9f*jawDrop-1.8f*damn+.81f*point,.009f+.028f*damn,
                gaze,2.1f*cut-3.96f*ask-2.7f*jawDrop+4.18f*damn-3.3f*repeat+2.83f*scold,
                -2.35f*ask-5.87f*confession+4.69f*repeat+6.58f*point+4.93f*scold);
            var r=ez.Rig;
            var hand=Vector3.Lerp(r.Local(.366f,1.797f,.369f),r.Local(.536f,1.213f,.216f),release);
            hand=Vector3.Lerp(hand,r.Local(.58f,2.026f,.351f),cut);
            hand=Vector3.Lerp(hand,r.Local(.52f,1.62f,.627f),ask);
            hand=Vector3.Lerp(hand,r.Local(.498f,1.34f,.248f),damn);
            hand=Vector3.Lerp(hand,r.Local(.77f,1.717f,.415f),repeat);
            hand=Vector3.Lerp(hand,r.Local(.731f,2.064f,.557f),point);
            hand=Vector3.Lerp(hand,r.Local(.317f,1.703f,.807f),scold);
            Hand34(true,hand,.085f+.914f*cut+.826f*ask+.88f*repeat,
                point+.98f*scold,Vector3.Lerp(gazeDown,off,point));
            var other=Vector3.Lerp(r.Local(-.593f,1.453f,.14f),r.Local(-.618f,1.209f,.037f),release);
            other=Vector3.Lerp(other,r.Local(-.861f,1.66f,.454f),repeat);
            Hand34(false,other,.13f+.187f*release+.682f*repeat);

            // Turn from flattery to panic at the first glance at the counter.
            float nod=Beat34(y,.026f,.363f,.468f,.884f)+.803f*Beat34(y,1.338f,1.714f,1.83f,2.369f);
            float shiver=Beat34(y,2.786f,3.252f,3.464f,3.922f);
            float caught=Beat34(y,3.776f,4.47f,5.01f,6.243f);
            float blink=Beat34(x,.184f,.234f,.281f,.365f)+Beat34(y,3.804f,3.873f,3.935f,4.022f)+
                Beat34(y,7.953f,8.053f,8.112f,8.2f)+Beat34(z,.115f,.174f,.235f,.315f);
            float study=inspect+lookDown;
            // Blend directions over a fixed radius. A near LCD and a far eyeline
            // otherwise swing the head through most of its arc in just two frames.
            var origin=transform.TransformPoint(OperatorMark+Vector3.up*1.013f);
            var bossDirection=(ez.Rig.Head.position+Vector3.up*.068f-origin).normalized;
            var monitorDirection=transform.TransformDirection(new Vector3(-.292f,-.243f,.335f).normalized);
            var address=origin+Vector3.Slerp(bossDirection,monitorDirection,study)*1.95f;
            var mood=final>.55f?SkMood.Worried:recoil>.18f||caught>.329f?SkMood.Scared:
                notice>.59f?SkMood.Worried:y>-.22f?SkMood.Happy:SkMood.Neutral;
            Corporal34(t,dt,-87f+11f*lower+8f*study-4f*recoil,
                2.15f+3.4f*nod-4f*shiver+8.38f*study-10.12f*recoil+6.54f*again,
                2.5f-3.91f*shiver-5.75f*dim+2.84f*study,6.7f*nod-3.14f*shiver+4.08f*again,
                .021f*nod+.047f*recoil+.042f*again+.042f*final,address,mood,blink);
            HoldHandycam(t,lower,study,recoil,dim*(1f-study),trigger);
            RetakeShots(t,x,y,z);
            if(!silent)
            {
                Accent34(t,cue-.075f,"Sfx/DetailsV2/dv2_relay_click_b",-22f,.86f,"power down");
                Accent34(t,praise+3.859f,"Sfx/SoundV3/s3_servo_tick_a",-25f,1.18f,"check counter");
                Accent34(t,order+3.965f,"Sfx/sd_ui_toggle_on",-22f,1.27f,"start recording");
                Accent34(t,order+4.553f,"Sfx/Foley/sd_phone_beep_b",-17.8f,.83f,"flat battery",true);
            }
        }

        void RetakeShots(float t,float x,float y,float z)
        {
            if(y<-.085f)
            {
                float u=Glide34(x,-.127f,2.243f);
                Shot34("cut to crew",new Vector3(-.912f+.405f*u,1.785f+.051f*u,4.07f-.148f*u),
                    new Vector3(.028f+.086f*u,1.648f+.062f*u,.374f),35.7f-1.11f*u);
            }
            else if(y<4.057f)
            {
                float u=Glide34(y,-.085f,4.057f);
                var target=OperatorMark+new Vector3(-.116f,.851f+.04f*u,.045f);
                Shot34("all compliments",target+new Vector3(-1.512f+.276f*u,.137f+.053f*u,1.127f-.079f*u),
                    target,33.48f-1.03f*u);
            }
            else if(y<5.864f)
            {
                CounterInsert("standby",Glide34(y,4.057f,5.864f));
            }
            else if(z<-.122f)
            {
                float u=Glide34(y,5.864f,9.167f);
                var target=OperatorMark+new Vector3(-.136f,.876f+.04f*u,.048f);
                Shot34("again",target+new Vector3(-1.233f+.187f*u,.141f,.849f-.139f*u),
                    target,33.89f-1.09f*u);
            }
            else if(z<2.793f)
            {
                float u=Glide34(z,-.122f,2.793f);
                var at=EZReport+new Vector3(.193f+.091f*u,2.021f-.106f*u,.135f);
                Shot34("we have to do it again",at+new Vector3(1.465f-.338f*u,-.126f,1.66f+.622f*u),
                    at,32.61f+5.88f*u);
            }
            else if(z<3.777f)
            {
                float u=Glide34(z,2.793f,3.777f);
                Shot34("next fort",new Vector3(-.341f+.32f*u,1.554f,3.945f),
                    new Vector3(.083f,1.76f,.282f),34.267f);
            }
            else if(z<5.396f)
                CounterInsert("a little late",Glide34(z,3.777f,5.396f));
            else
            {
                float u=Glide34(t,Cue34(3)+5.396f,scene.length+scene.tail);
                Shot34("charge those batteries",new Vector3(.452f-.216f*u,1.724f,3.689f+.287f*u),
                    new Vector3(.119f,1.736f-.117f*u,.361f),33.544f+1.83f*u);
            }
        }

        void CounterInsert(string title,float progress)
        {
            // Dolly just beyond the operator's shoulder. Use the panel's rigid axes
            // so that a differently scaled quad never pulls the camera into his head.
            var panel=camDisplay.position;
            var axes=camDisplay.rotation;
            var at=transform.InverseTransformPoint(panel+axes*new Vector3(.020f,.001f,0f));
            var eye=transform.InverseTransformPoint(panel+axes*new Vector3(.098f-.026f*progress,.032f-.018f*progress,-.245f+.015f*progress));
            Shot34(title,eye,at,48.2f-1.1f*progress);
        }
    }
}

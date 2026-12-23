// OpenZ, GPL-3.0
// The HQ unveiling is a second in-world briefing. All marks use the
// played samples of the same four-line recording, including the tail.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        bool aideLeaving;
        Vector3 exhibitScale;
        Vector3 OnSet(float x,float y,float z) => transform.TransformPoint(x,y,z);

        void BeginReveal(OzBlueScene sc)
        {
            BeginScene(sc,false);
            BeginDeparture(sc);
            ResetEvilZod(GeneralAtShow);
            ResetSidekick(AideAtShow,true);
            CalibratePass34();
            skNextBlink=99f;
            skMood=SkMood.Happy;
            if(eyeL!=null)eyeL.cur=Preset(skMood,true);
            if(eyeR!=null)eyeR.cur=Preset(skMood,false);
            aideLeaving=false;
            exhibitScale=bomb.localScale;
            PrepareShow();
        }

        void EndReveal()
        {
            if(sk?.Rig!=null)sk.Rig.StopWalk(.12f);
            if(presentation)presentation.gameObject.SetActive(false);
            if(audience!=null)foreach(var a in audience)a?.SetActive(false);
            if(bomb && bombCradle)
            {
                bomb.SetParent(bombCradle,false);
                bomb.localScale=exhibitScale;
                ResetBombLaunch();
                bombCradle.gameObject.SetActive(true);
            }
        }

        void PresentAide(float t,float dt)
        {
            var a=sk.Rig;
            float heft=Beat34(t,.5f,.77f,.805f,1.08f);
            float tug=Beat34(t,.78f,1.36f,1.49f,2.25f);
            float proud=Beat34(t,1.69f,2.45f,4.845f,5.48f);
            float deflate=Rise34(t,5.66f,6.41f);
            float shock=Beat34(t,7.53f,7.74f,7.89f,8.48f);
            float puzzled=Beat34(t,8.47f,9.52f,11.86f,12.58f);
            float question=Beat34(t,9.31f,9.88f,11.57f,12.38f);
            float down=Rise34(t,14.57f,15.46f);
            float turn=Rise34(t,15.15f,15.96f);
            float blink=Beat34(t,5.678f,5.73f,5.775f,5.861f)+Beat34(t,8.428f,8.486f,8.534f,8.619f)
                       +Beat34(t,12.059f,12.137f,12.172f,12.238f)+Beat34(t,14.77f,14.845f,14.921f,15.046f);
            float y=-43f-17f*heft+24f*tug-10f*proud-20f*deflate+15f*puzzled;
            y=Mathf.Lerp(y,106f,turn);
            Vector3 boss=OnSet(-1.58f,1.97f,.46f);
            Vector3 target=Vector3.Lerp(boss,OnSet(.61f,.84f,.22f),Beat34(t,.28f,.61f,1.28f,1.86f));
            target=Vector3.Lerp(target,OnSet(.02f,exhibitTop-.18f,0),Beat34(t,1.83f,2.58f,3.54f,4.28f));
            target=Vector3.Lerp(target,OnSet(1.13f,.46f,.984f),down);
            if(t<15.88f)
            {
                sk.Root.localPosition=AideAtShow+new Vector3(.066f*tug,0,.026f*heft);
                Corporal34(t,dt,y,10f*heft-11.5f*tug-4.9f*proud+4f*question-8f*shock+8f*down,
                    -3.4f*proud+13f*puzzled-4f*down,2.8f*heft-3f*tug+3.1f*down,
                    .064f*heft+.055f*shock+.037f*down,target,
                    t<5.66f?SkMood.Happy : t<8.57f || t>12.15f ? SkMood.Worried : SkMood.Confused,blink);

                // His left glove pulls the hem across the front of the platform
                // and opens on the release. The other glove comes up a beat later.
                float pull=Rise34(t,.735f,1.52f);
                var hold=OnSet(.874f+.505f*pull,.832f+.315f*tug,.259f+.589f*pull);
                float letGo=Rise34(t,1.54f,2.04f);
                var lowL=a.Local(-.305f,.49f,.096f);
                var left=Vector3.Lerp(hold,lowL,letGo);
                left=Vector3.Lerp(left,OnSet(.727f,1.144f+.081f*Mathf.Sin(3.21f*t),.377f),proud);
                left=Vector3.Lerp(left,a.Local(-.406f,.85f,.316f),question);
                var right=Vector3.Lerp(a.Local(.327f,.509f,.114f),a.Local(.462f,.977f,.292f),
                    .62f*Beat34(t,-.28f,.2f,.47f,.87f)+.72f*tug+.56f*proud+question);
                right+=Vector3.up*(.031f*skMouthSmooth+.05f*shock);
                a.IkArm(false,left,-a.Right*.75f-Vector3.up*.71f-a.Fwd*.36f);
                a.IkArm(true,right,a.Right*.73f-Vector3.up*.79f-a.Fwd*.34f);
                var f=Vector3.Lerp(-transform.right+Vector3.down*.24f,OnSet(0,exhibitTop-.19f,0)-a.HandL.position,proud);
                a.TwistSpread(false,Quaternion.LookRotation(f,Vector3.up)*passBindL,
                    .93f*(1f-letGo+proud));
                a.PalmTo(true,Vector3.up,.81f*(question+proud));
                a.PalmTo(false,Vector3.up,.87f*question);
            }
            else
            {
                if(!aideLeaving)
                {
                    aideLeaving=true;
                    a.WalkRate=.92f;
                    a.StartWalk(.16f);
                }
                float about=t-15.88f;
                sk.Root.localPosition=AideAtShow+new Vector3(.954f,0,-.30f)*
                    (about*a.WalkSpeed*a.WalkRate);
                ApplyYaw(sk,y);
                if(!a.TickWalk(dt))a.ResetToRest();
                a.Lean(12f,0,0);
                a.HeadAdd(18f,-4f,0);
                a.FinishWalkBlend();
            }
        }

        void JudgeAide(float t,float dt)
        {
            float measure=Beat34(t,5.29f,5.89f,6.81f,7.32f);
            float spike=Beat34(t,7.012f,7.61f,8.45f,9.28f);
            float jab=Beat34(t,7.552f,7.804f,7.86f,8.17f);
            float eye=Rise34(t,4.92f,5.61f)-Rise34(t,7.93f,8.62f);
            float no=Beat34(t,12.18f,12.44f,12.69f,13.07f);
            float line=Beat34(t,12.92f,13.22f,14.29f,14.77f);
            float shoo=Beat34(t,14.53f,15.066f,15.327f,15.975f);
            float lookAside=Rise34(t,16.055f,16.552f);
            float stop=Beat34(t,16.568f,17.114f,17.716f,18.19f);
            float sweep=Rise34(t,17.147f,17.53f);
            var toward=Vector3.Lerp(OnSet(1.41f,1.24f,.41f),OnSet(0,exhibitTop,.21f),
                Mathf.Max(eye,Beat34(t,.19f,1.36f,3.951f,4.775f)));
            toward=Vector3.Lerp(toward,OnSet(-3.441f,1.602f,.811f),lookAside);
            float yaw=47f+6f*eye+6f*shoo-42f*lookAside;
            General34(t,dt,yaw,2f+5f*measure+5.5f*jab-3f*line+6.6f*shoo,-2f-4f*measure+3f*shoo,
                12f*measure+8f*spike-8f*lookAside,1.5f*line+2f*spike-2f*shoo,.018f+.029f*shoo,
                toward,2.5f*jab+2f*line+3f*shoo,-5f*measure+3f*lookAside+5f*no);
            var r=ez.Rig;
            r.HeadAdd(0f,0f,7.1f*no*Mathf.Sin((t-12.14f)*13.2f)-5f*lookAside);
            Hand34(false,r.Local(-.528f,1.121f+.051f*line,.082f),.21f);
            var dst=r.Local(.53f,1.118f,.103f);
            dst=Vector3.Lerp(dst,r.Local(.28f,1.892f+.104f*Mathf.Cos((t-5.9f)*3.98f),.588f),measure);
            dst=Vector3.Lerp(dst,r.Local(.359f,2.026f+.203f*jab,.493f),spike);
            dst=Vector3.Lerp(dst,r.Local(.252f,1.52f,.392f),line);
            dst=Vector3.Lerp(dst,r.Local(.53f-.887f*Rise34(t,14.925f,15.353f),1.644f,.665f),shoo);
            // Raise, pause for recognition, brisk slide, hold the stare.
            dst=Vector3.Lerp(dst,r.Local(-.20f+.744f*sweep,1.874f+.025f*sweep,.445f),stop);
            var tip=Vector3.Lerp(OnSet(.10f,exhibitTop,.12f),r.Local(.314f,3.17f,.465f),spike);
            tip=Vector3.Lerp(tip,r.Local(-1.018f,1.884f,.435f),stop);
            Hand34(true,dst,.10f+.61f*shoo+.3f*line,Mathf.Max(Mathf.Max(spike,measure),stop),tip);
        }

        void FrameReveal(float t,float dt)
        {
            TickSet(dt);TickBanners(dt);
            PresentAide(t,dt);
            JudgeAide(t,dt);
            Drape(t);Applause(t);
            PlaceCharacterLights();
            PlaceFloorShadows();
            if(t<5.025f)
            {
                float move=Glide34(t,.48f,3.37f);
                Shot34("Show and tell",Vector3.Lerp(new Vector3(-.292f,1.461f,5.326f),new Vector3(.112f,1.333f,5.115f),move),
                    Vector3.Lerp(new Vector3(-.164f,1.306f,0),new Vector3(-.189f,1.233f,.055f),move),41f);
            }
            else if(t<8.732f)
            {
                float inwards=Glide34(t,5.025f,8.43f);
                Shot34("Quality control",new Vector3(.731f-.336f*inwards,1.758f,2.681f-.402f*inwards),
                    new Vector3(-1.10f,1.807f,.10f),33.8f);
            }
            else if(t<12.128f)
            {
                float q=Glide34(t,8.73f,12.03f);
                Shot34("One question",new Vector3(-.097f+.10f*q,1.141f,2.39f-.16f*q),new Vector3(1.178f,.969f,.294f),29.5f);
            }
            else if(t<14.691f)
                Shot34("Documentary",new Vector3(.060f,1.981f,1.846f),new Vector3(-1.73f,2.014f,.081f),27.5f);
            else if(t<16.44f)
                Shot34("Dismissed",new Vector3(-.47f,1.502f,4.904f),new Vector3(-.106f,1.225f,0),41.8f);
            else
            {
                float take=Glide34(t,16.44f,18.29f);
                Shot34("Enough",new Vector3(-1.578f,1.981f,2.656f-.278f*take),new Vector3(-1.695f,1.966f,.128f),29.7f);
            }
            dof.gaussianMaxRadius.value=1.38f;
        }
    }
}

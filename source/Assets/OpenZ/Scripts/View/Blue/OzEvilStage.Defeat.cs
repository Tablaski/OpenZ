// OpenZ, GPL-3.0
using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        static readonly Vector3 EvacStart = new Vector3(2.402f,0f,-.161f);
        float alarmRun;
        bool arrivalBrake;

        void BeginDefeatReport()
        {
            BeginPanic(reportB,scene);
            if (reportB) return;
            alarmRun = Mathf.Min(.87f,End34(0)*.475f);
            sk.Root.localPosition = EvacStart;
            sk.Rig.StartWalkCut();
            skStepParity = -1;
            arrivalBrake = false;
        }

        void EndDefeatReport()
        {
            EndPanic();
            if (sk?.Rig != null) { sk.Rig.StopWalk(.14f); sk.Root.localPosition = SKReport; }
        }

        void DefeatReport(float t,float dt,bool silent)
        {
            if (reportB) LastPair(t,dt);
            else ReturnTicket(t,dt,silent);
        }

        void DefeatBackground(float t,float dt,bool silent) => TickPanic(t,dt,silent);

        void PanicHands(float right,float left,float reach,float spread)
        {
            var r = sk.Rig;
            r.IkArm(true,r.Local(.28f+.153f*spread,right,reach),r.Right*.89f-Vector3.up*.89f-r.Fwd*.27f);
            r.IkArm(false,r.Local(-.28f-.153f*spread,left,reach),-r.Right*.89f-Vector3.up*.89f-r.Fwd*.27f);
        }

        void RushIn(float t,float dt,bool silent,float panic)
        {
            var r = sk.Rig;
            float duration = alarmRun + scene.preroll;
            float u = Mathf.InverseLerp(-scene.preroll,alarmRun,t);
            var heading = SKReport-EvacStart;
            sk.Root.localPosition = Vector3.Lerp(EvacStart,SKReport,u);
            ApplyYaw(sk,Vector3.SignedAngle(Vector3.forward,heading,Vector3.up));
            r.WalkRate = heading.magnitude / (duration * Mathf.Max(.12f,r.WalkSpeed));
            if (!r.TickWalk(dt)) r.ResetToRest();
            r.Lean(8.7f,0,0);
            r.LookAt(ez.Rig.Head.position,1f,34f,36f,.25f);
            r.HeadAdd(-1.9f*skMouthSmooth,-3.3f*panic,3f*panic);
            skMood = SkMood.Scared;
            if (eyeL != null && eyeR != null)
            {
                ApplyEye(eyeL,dt,0);
                ApplyEye(eyeR,dt,0);
            }
            float swing = Mathf.Sin(2f*Mathf.PI*r.WalkPhase);
            PanicHands(.784f+.13f*swing,.784f-.13f*swing,.26f,.25f);
            int step = r.WalkPhase >= .5f ? 1 : 0;
            if (!silent && skStepParity != step)
                Sfx(LightSteps[step],-21.7f,1.22f,"incoming",sfxB);
            skStepParity = step;
        }

        void ReturnTicket(float t,float dt,bool silent)
        {
            float plan = Cue34(1), warn = Cue34(2), ask = Cue34(3), end = End34(3);
            float panic = Beat34(t,-.11f,.344f,End34(0)-.16f,plan+.35f);
            float planBeat = Beat34(t,plan-.15f,plan+.226f,End34(1)-.13f,warn+.41f);
            float fake = Beat34(t,plan+.242f,End34(1)-.28f,End34(1)-.08f,warn+.27f);
            float second = Beat34(t,warn-.21f,warn+.207f,End34(2)-.07f,ask+.53f);
            float bravado = 1f - Rise34(t,ask-.48f,ask+.25f);
            float pat = Beat34(t,ask-.22f,ask+.21f,ask+.5f,ask+.865f);
            float scan = Beat34(t,ask+.32f,ask+.683f,ask+.76f,ask+1.12f);
            float demand = Rise34(t,Mathf.Lerp(ask,end,.35f),Mathf.Lerp(ask,end,.67f));
            float squeak = Beat34(t,end-.64f,end-.335f,end-.107f,end+.35f);
                                                                              
            float stunned = Rise34(t,end-.134f,end+.119f);
            ezMouthSmooth = Mathf.Max(ezMouthSmooth,.68f*stunned);
            var r = ez.Rig;
            // A single look down for the lost ticket, then meet the lens.
            // Avoid crossing the head with a lerp between opposite close objects.
            var gaze = Vector3.Lerp(transform.TransformPoint(ReportLens),
                transform.TransformPoint(SKReport+new Vector3(.045f,1.66f,.415f)),Mathf.Max(.715f*panic,second));
            float search = Beat34(t,ask-.123f,ask+.344f,ask+.558f,ask+1.33f);
            gaze = Vector3.Lerp(gaze,transform.TransformPoint(EZReport+new Vector3(.524f,.951f,1.74f)),search);
            General34(t,dt,22f,-2f-6f*planBeat+4f*panic+12f*pat+10f*scan+10f*demand-6f*squeak,
                -2f*planBeat-7f*pat+7f*scan+3f*demand,4f*planBeat-11f*pat+9f*scan,
                2f+2.6f*bravado-2f*pat+4.4f*squeak,.012f+.056f*pat+.044f*scan+.053f*demand,
                gaze,-2f-3f*fake+3f*second+4.2f*demand-5.8f*squeak-4.85f*stunned,-2f+4f*fake+6f*squeak-1.6f*stunned);
            // The panicked reach pulls inward as the lens approaches. Keep both
            // hands in his silhouette at the closest distance, away from his face.
            float recoil = Rise34(t,Mathf.Lerp(ask,end,.575f),end+.091f);
            var left = r.Local(-.524f,1.348f,.11f);
            left = Vector3.Lerp(left,r.Local(-.656f,1.698f,.379f),planBeat);
            left = Vector3.Lerp(left,r.Local(-.352f,1.208f,.189f),pat);
            left = Vector3.Lerp(left,r.Local(-.653f+.241f*recoil,1.851f+.203f*squeak,.419f),demand);
            var right = r.Local(.574f,1.298f+.079f*panic,.189f);
            right = Vector3.Lerp(right,r.Local(.424f,1.812f+.21f*fake,.441f),planBeat);
            right = Vector3.Lerp(right,r.Local(.33f,1.182f,.194f),scan);
            right = Vector3.Lerp(right,r.Local(.629f-.216f*recoil,1.875f+.183f*squeak,.438f),demand);
            Hand34(true,right,.07f+.62f*scan+.912f*demand);
            Hand34(false,left,.11f+.6f*planBeat+.71f*pat+.867f*demand);
            if (t < alarmRun) RushIn(t,dt,silent,panic);
            else
            {
                if (!arrivalBrake)
                {
                    arrivalBrake = true;
                    sk.Root.localPosition = SKReport;
                    sk.Rig.StopWalk(.186f);
                }
                sk.Root.localPosition = t>=ask-.173f ? SKReport + Vector3.right*.76f : SKReport;
                sk.Rig.TickWalk(dt);
                float settle = Rise34(t,alarmRun,alarmRun+.621f);
                float worried = Beat34(t,warn-.21f,warn+.762f,warn+1.15f,ask+.12f);
                float flinch = Beat34(t,end-.626f,end-.331f,end-.19f,end+.195f);
                float blink = Mathf.Max(Beat34(t,plan+.19f,plan+.26f,plan+.305f,plan+.38f),flinch);
                // Interpolate a bounded heading, not two points on opposite
                // sides of his neck. The first alert used to turn ~78 degrees
                // in one frame when its target passed behind the face.
                float glanceYaw = Mathf.Lerp(-55f,-21f,worried);
                var skLook = transform.TransformPoint(SKReport +
                    Quaternion.Euler(0,glanceYaw,0) * new Vector3(0,1.818f-.698f*worried,1.75f));
                Corporal34(t,dt,-66f+34f*settle,9f*panic-2f*fake+7.61f*second-10f*flinch,
                    -3f*panic+3f*worried-1.6f*second,2.1f*second-3.1f*flinch,
                    .04f*flinch+.058f*(1f-settle),skLook,
                    second>.12f||panic>.12f||flinch>.06f?SkMood.Scared:fake>.31f?SkMood.Suspicious:SkMood.Worried,blink);
                PanicHands(.525f+.38f*panic+.428f*second+.215f*flinch,.496f+.29f*panic+.472f*second+.302f*flinch,
                    .126f+.117f*panic+.065f*second,Mathf.Max(second,panic));
                sk.Rig.FinishWalkBlend();
            }
            if (!silent)
            {
                Accent34(t,ask+.054f,"Sfx/SoundV3/s3_ui_paper_slide_b",-17.5f,1.067f,"pocket",true);
                Accent34(t,ask+.466f,"Sfx/SoundV3/s3_ui_paper_slide_b",-19f,.842f,"other pocket",true);
            }
            if (t < plan-.122f)
            {
                float u = Glide34(t,-scene.preroll,plan-.122f);
                var target = new Vector3(.42f-.313f*u,1.234f+.018f*u,.18f);
                Shot34("break in",new Vector3(.782f-.585f*u,1.551f+.166f*u,4.858f-.172f*u),target,36.73f);
            }
            else if (t < warn-.12f)
            {
                float u = Glide34(t,plan-.12f,warn-.12f);
                var target = EZReport+new Vector3(.119f,1.855f+.074f*u,.176f);
                Shot34("according to plan",target+new Vector3(1.275f-.62f*u,-.141f+.069f*u,2.4f-.233f*u),target,34.71f-1.11f*u);
            }
            else if (t < ask-.173f)
            {
                float u = Glide34(t,warn-.12f,ask-.173f);
                var target = SKReport+new Vector3(-.085f,.81f+.021f*u,.088f);
                Shot34("all over",target+new Vector3(-.245f+.181f*u,.251f-.162f*u,1.771f-.112f*u),target,36.98f-u);
            }
            else
            {
                float u = Glide34(t,ask-.173f,end+scene.tail);
                float closing = .4f*u + .6f*Rise34(t,ask+.62f,end+scene.tail);
                var target = EZReport+new Vector3(.113f+.031f*closing,1.684f+.426f*closing,.213f);
                Shot34("where is it",target+new Vector3(.856f-.42f*closing,.121f-.219f*closing,
                    2.98f-1.51f*closing),target,36.54f-4.1f*closing);
            }
        }

        void LastPair(float t,float dt)
        {
            float answer = Cue34(1), order = Cue34(2), end = End34(2);
                                                                    
                                                                           
            float warCut = Mathf.Max(.8f,End34(0)-2.202f);
            float war = Beat34(t,warCut+.048f,warCut+.938f,End34(0)-.162f,answer+.67f);
            float fight = Beat34(t,.064f,.77f,1.02f,1.75f);
            float first = Beat34(t,answer-.17f,answer+.345f,answer+.54f,answer+1.073f);
            float aside = Beat34(t,answer+.742f,answer+1.206f,End34(1)-.65f,End34(1)-.17f);
            float pair = Beat34(t,End34(1)-1.056f,End34(1)-.584f,End34(1)-.264f,order+.21f);
            float point = Beat34(t,order+.068f,Mathf.Lerp(order,end,.466f),end-.146f,end+.349f);
            float sag = Rise34(t,end-.194f,end+.54f);
            var r = ez.Rig;
            var look = Vector3.Lerp(transform.TransformPoint(ReportLens),SkHeadWorld+Vector3.up*.314f,
                Rise34(t,answer+.09f,answer+.644f));
            look = Vector3.Lerp(look,transform.TransformPoint(EZReport+new Vector3(.075f,1.955f,1.363f)),aside);
            look = Vector3.Lerp(look,transform.TransformPoint(new Vector3(1.207f,1.82f,1.673f)),
                Rise34(t,order-.58f,order+.15f));
            General34(t,dt,ReportYaw,3.1f*fight-5f*war+5.25f*pair+6.53f*point,-2f+3.1f*war-4.1f*aside+3f*point,
                3.2f*fight-8.6f*aside+6.1f*point,2f+4f*war-3f*pair+.72f*point,.011f+.032f*fight+.04f*pair,look,
                2f*fight-4.3f*war+3.6f*pair+3.5f*point,1.6f-4.2f*aside+2.5f*pair);
            var hand = r.Local(.566f,1.391f,.185f);
            hand = Vector3.Lerp(hand,r.Local(.512f,1.81f,.366f),fight);
            hand = Vector3.Lerp(hand,r.Local(.643f,2.429f,.301f),war);
            hand = Vector3.Lerp(hand,r.Local(.528f,1.844f,.539f),point);
            Hand34(true,hand,.163f+.43f*aside,point,transform.TransformPoint(new Vector3(2.31f,1.445f,1.48f)));
            Hand34(false,r.Local(-.587f-.312f*fight,1.347f+.517f*fight+.123f*war,.214f+.11f*fight),.12f+.705f*fight);
            var q = sk.Rig;
            float yaw = Mathf.Lerp(-56f,-14f,aside);
            var eyes = transform.TransformPoint(SKReport+
                Quaternion.Euler(0,yaw,0)*new Vector3(0,1.894f-.882f*aside,1.62f));
            float blink = Mathf.Max(Beat34(t,answer-.09f,answer-.041f,answer+.02f,answer+.082f),
                Beat34(t,end-.413f,end-.355f,end-.29f,end-.216f));
            Corporal34(t,dt,-29f,1.56f+4.78f*first-2.67f*pair-7.3f*point+7.87f*sag,
                -2.57f+6.67f*first-7.3f*pair+4.87f*sag,-2f+5.4f*first+6.46f*sag,
                .026f*war+.05f*sag,eyes,sag>.25f?SkMood.Worried:point>.3f?SkMood.Scared:SkMood.Suspicious,blink);
            PanicHands(.456f+.414f*first+.271f*aside+.29f*pair,.45f+.33f*aside+.32f*pair,
                .125f+.113f*first+.075f*pair,Mathf.Max(aside,pair));
            if (t < warCut)
            {
                float u = Glide34(t,-scene.preroll,warCut);
                Shot34("stand firm",new Vector3(.839f-.813f*u,1.68f-.214f*u,4.928f-.179f*u),
                    new Vector3(.077f-.173f*u,1.232f+.032f*u,.23f),36.18f);
            }
            else if (t < answer-.11f)
            {
                float u = Glide34(t,warCut,answer-.11f);
                var at = EZReport+new Vector3(.249f,1.916f+.077f*u,.21f);
                Shot34("not the war",at+new Vector3(.544f-.56f*u,-.191f-.148f*u,2.714f-.229f*u),at,36.65f);
            }
            else if (t < answer+.972f)
            {
                float u = Glide34(t,answer-.11f,answer+.972f);
                var at = SKReport+new Vector3(-.077f+.038f*u,.842f,.119f);
                Shot34("technically",at+new Vector3(-.705f+.062f*u,.274f-.126f*u,1.618f-.02f*u),at,35.86f);
            }
            else if (t < order-.106f)
            {
                float u = Glide34(t,answer+.972f,order-.106f);
                Shot34("empty hall",new Vector3(.377f-.568f*u,1.726f+.114f*u,4.878f+.471f*u),
                    new Vector3(.112f,1.24f,.122f),35.41f);
            }
            else
            {
                float u = Glide34(t,order-.106f,end+scene.tail);
                var at = EZReport + new Vector3(.257f+.061f*point-.014f*u,2.054f+.063f*u,.238f);
                Shot34("get packing",at+new Vector3(.839f-.277f*u,-.09f-.132f*u,1.71f-.283f*u),at,34.8f-1.1f*u);
            }
        }
    }
}

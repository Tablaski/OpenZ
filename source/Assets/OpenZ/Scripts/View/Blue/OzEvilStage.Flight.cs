// OpenZ, GPL-3.0
using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Quaternion passBindR,passBindL;

        // Both thumbs are one piece of the original BS-01 glove. Capture
        // their exact bind frames while the cast is still in the rest pose.
        void CalibratePass34()
        {
            var q=sk.Rig;
            passBindR=Quaternion.Inverse(Quaternion.LookRotation(q.Right,Vector3.up))*q.HandR.rotation;
            passBindL=Quaternion.Inverse(Quaternion.LookRotation(-q.Right,Vector3.up))*q.HandL.rotation;
        }

        void GripPass34()
        {
            var q=sk.Rig;
            if(q.ShoulderR) q.ShoulderR.rotation=Quaternion.AngleAxis(-12f,Vector3.up)*q.ShoulderR.rotation;
            if(q.ShoulderL) q.ShoulderL.rotation=Quaternion.AngleAxis(12f,Vector3.up)*q.ShoulderL.rotation;

            // Measured finger webs either side of the printed 11 mm edge.
            // Pull the rigid stock back if his elbows need a little room.
            var ro=pass34.TransformVector(.3392f,.012f,-.07768f);
            var lo=pass34.TransformVector(-.3578f,.012f,-.10684f);
            float Reach(Transform a,Transform b,Transform c) =>
                Vector3.Distance(a.position,b.position)+Vector3.Distance(b.position,c.position)-.069f;
            float right=Reach(q.ArmR,q.ForeArmR,q.HandR), left=Reach(q.ArmL,q.ForeArmL,q.HandL);
            var center=pass34.position;
            var a=q.ArmR.position-ro;
            var b=q.ArmL.position-lo;
            for(int i=0;i<5;i++)
            {
                center=a+Vector3.ClampMagnitude(center-a,right);
                center=b+Vector3.ClampMagnitude(center-b,left);
            }
            pass34.position=center;
            for(int s=-1;s<=1;s+=2)
            {
                bool rhs=s>0;
                var wrist=center+(rhs?ro:lo);
                q.IkArm(rhs,wrist,q.Right*s-Vector3.up*.32f-q.Fwd*.52f);
                float angle=(rhs?23.99f:24f)*Mathf.Deg2Rad;
                float sn=Mathf.Sin(angle),cs=Mathf.Cos(angle);
                var fingers=-s*sn*pass34.right + cs*pass34.forward;
                var up=s*cs*pass34.right + sn*pass34.forward;
                var want=Quaternion.AngleAxis(rhs?-1.79f:.7f,fingers)*Quaternion.LookRotation(fingers,up)*
                    (rhs?passBindR:passBindL);
                q.TwistSpread(rhs,want,.91f);
            }
        }

        void BuildFlightReport()
        {
            if (pass34) { pass34.gameObject.SetActive(true); return; }
            if (!art34) art34 = gameObject.AddComponent<OzFieldArtwork34>();
            var print = art34.BoardingPass();
            var ticket = Glow(new Color32(167,152,134,255),Color.white,.42f);
            ticket.SetTexture("_BaseMap",print);
            ticket.SetTexture("_EmissionMap",print);
            ticket.SetFloat("_Smoothness",.13f);
            var card = Lit(new Color32(232,222,199,255),.14f,0f);
            pass34 = Station("Return ticket",Vector3.zero);
            Panel("Card stock",pass34,0,0,0,.557f,.226f,.010f,card);
            Quad("Boarding pass",new Vector3(0,0,.006f),new Vector2(.555f,.224f),ticket,180f,pass34);
        }

        void FlightReport(float t,float dt,bool silent)
        {
            float order = Cue34(1), elapsed = t - order;
            float cancel = Beat34(t,.11f,.68f,.85f,1.215f);
            float offer = Beat34(t,.67f,1.48f,order+.20f,order+.88f);
            float demand = Beat34(elapsed,-.04f,.269f,.34f,.673f);
            float burger = Beat34(elapsed,.55f,1.12f,1.38f,2.1f);
            float blink = Mathf.Max(Beat34(t,.514f,.566f,.585f,.677f), Beat34(elapsed,1.018f,1.105f,1.137f,1.209f));
            float recoil = Beat34(elapsed,.982f,1.197f,1.325f,1.68f);
            float wither = Rise34(elapsed,1.43f,2.265f);
            var r = ez.Rig;
            float listen = Rise34(t,.29f,1.4f);
            var look = Vector3.Lerp(transform.TransformPoint(ReportLens),SkHeadWorld+Vector3.up*.29f,listen);
            General34(t,dt,ReportYaw+8f*listen, -3f+6f*listen+6f*demand+9.5f*burger,
                2f+1.6f*cancel+3.1f*burger, -3f+7f*listen-6.2f*burger,
                3.4f-2f*listen+3.6f*demand,.011f+.046f*burger,
                look,2.5f*offer-5f*demand+5f*burger,-2.5f+6.6f*offer-4f*burger);
            var hand = r.Local(.625f,1.753f+.12f*cancel,.241f);
            hand = Vector3.Lerp(hand,r.Local(.524f,1.395f,.171f),listen);
            hand = Vector3.Lerp(hand,r.Local(.568f,2.238f,.506f),demand);
            hand = Vector3.Lerp(hand,r.Local(.83f,1.711f,.45f),burger);
            Hand34(true,hand,.137f+.17f*offer,burger,SkHeadWorld);
            var left = Vector3.Lerp(r.Local(-.615f,1.384f,.157f),r.Local(-.397f,1.623f,.494f),burger);
            Hand34(false,left,.225f+.676f*burger);

            var q = sk.Rig;
            float toPaper = Mathf.Max(.82f*cancel,.73f*wither);
            var gaze = transform.TransformPoint(SKReport+
                Quaternion.Euler(0,Mathf.Lerp(-56f,-29f,toPaper),0)*
                new Vector3(0,1.862f-1.752f*toPaper,1.54f));
            Corporal34(t,dt,-30f,2.1f+6f*cancel+2f*offer-12f*recoil+6.3f*wither,
                -3f+5f*cancel-4.1f*offer+5f*wither,-1.7f+6f*cancel+6f*wither,
                .041f*recoil+.041f*wither,gaze,recoil>.12f?SkMood.Scared:wither>.35f?SkMood.Confused:
                elapsed>.14f?SkMood.Worried:SkMood.Happy,blink);
            pass34.position = q.Local(.011f,.571f+.089f*offer-.037f*cancel+.077f*recoil-.121f*wither,
                .295f+.035f*offer-.020f*recoil);
            pass34.localRotation = Quaternion.Euler(-8.5f+3.6f*offer-5f*cancel,-26f-3f*offer,3f-7.3f*offer+7.5f*recoil-11f*wither);
            GripPass34();
            if (!silent)
            {
                Accent34(t,.814f,"Sfx/SoundV3/s3_ui_paper_slide_b",-17.5f,1.01f,"offer");
                Accent34(t,order+1.68f,"Sfx/SoundV3/s3_ui_paper_slide_b",-19f,.86f,"refused",true);
            }
            if (elapsed < -.106f)
            {
                float u = Glide34(t,-scene.preroll,order-.106f);
                var target = SKReport+new Vector3(-.121f+.041f*u,.767f+.054f*u,.118f);
                var eye = target+new Vector3(-.81f+.419f*u,.28f-.21f*u,1.795f-.222f*u);
                Shot34("return ticket",eye,target,36.73f-1.6f*u);
            }
            else if (elapsed < .934f)
            {
                float u = Glide34(elapsed,-.106f,.934f);
                var target = EZReport+new Vector3(.199f+.075f*u,1.86f+.061f*u,.182f);
                var eye = target+new Vector3(.618f+.295f*u,-.162f-.076f*u,2.45f-.181f*u);
                Shot34("order",eye,target,35.9f);
            }
            else
            {
                float u = Glide34(elapsed,.934f,scene.length+scene.tail-order);
                var target = new Vector3(.136f+.073f*u,1.293f-.024f*u,.293f);
                var eye = new Vector3(.478f-.541f*u,1.782f-.17f*u,4.738f+.117f*u);
                Shot34("burger",eye,target,35.57f);
            }
        }
    }
}

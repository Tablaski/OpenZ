// OpenZ, GPL-3.0
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        void FieldAct34(float t,float dt)
        {
            float pun=Cue34(1),enough=Cue34(2),work=Cue34(3),worlds=Cue34(4);
            var bot=sk.Rig;
            // Keep the commander's boot and fist out of the Corporal's insert.
            ezOnStage=t>=enough-.17f;
            ez.SetActive(ezOnStage);
            float shade=Beat34(t,-.024f,.81f,pun-.97f,pun-.24f);
            float wipe=Rise34(t,.82f,1.94f);
            float slump=Beat34(t,.07f,1.52f,pun-.50f,pun+.18f);
            float follow=Beat34(t,pun-.31f,pun+.14f,pun+2.01f,enough-.07f);
            float flick=Beat34(t,pun+.14f,pun+1.48f,pun+1.76f,enough-.02f);
            float gasp=Beat34(t,enough-.085f,enough+.16f,enough+.31f,enough+.77f);
            float stand=Rise34(t,enough-.03f,enough+.39f);
            float salute=Beat34(t,work+.16f,work+.48f,work+.91f,worlds+.09f);
            float straighten=Rise34(t,worlds+.32f,worlds+.98f);
            float leanIn=Beat34(t,enough-.43f,enough+.07f,work+.28f,worlds+.18f);
            float order=Beat34(t,work-.32f,work+.14f,work+.89f,worlds+.22f);
            float fist=Rise34(t,worlds-.07f,worlds+.83f);
            float final=Beat34(t,End34(4)-.82f,End34(4)-.49f,End34(4)-.42f,End34(4)-.02f);
            float blink=Beat34(t,1.33f,1.41f,1.51f,1.64f) +
                Beat34(t,pun+1.71f,pun+1.78f,pun+1.79f,pun+1.90f) +
                Beat34(t,work+.06f,work+.13f,work+.17f,work+.26f);
            Vector3 look=Vector3.Lerp(ez.Rig.Head.position,bot.Local(.18f,1.39f,2.21f),slump);
            look=Vector3.Lerp(look,transform.TransformPoint(new Vector3(1.02f+1.74f*flick,.06f,1.61f-.71f*flick)),follow);
            look=Vector3.Lerp(look,bot.Local(.09f,1.03f,2.5f),straighten);
            SkMood mood=t<pun-.08f?SkMood.Suspicious:t<enough-.06f?SkMood.Confused:
                t<enough+.53f?SkMood.Scared:t<worlds+.34f?SkMood.Worried:SkMood.Neutral;
            Corporal34(t,dt,-18f, 2f+8f*slump+11f*follow-11f*gasp-3f*stand,
                -6f*slump+10f*flick-4f*gasp,2.4f*slump+4f*follow-4.1f*gasp,.025f*slump+.052f*gasp,look,mood,blink);
            // BS-01 has a rigid mitten and very short arms. Lead with the shoulder
            // and keep the palm outside his goggles through the whole arc.
            float lifted=Mathf.Max(shade,salute);
            if (bot.ShoulderR && lifted>0f)
            {
                bot.ShoulderR.rotation=Quaternion.AngleAxis(26f*lifted,bot.Fwd)*bot.ShoulderR.rotation;
                bot.ShoulderR.position+=(bot.Right*.031f+bot.Fwd*.018f+Vector3.up*.014f)*Mathf.Min(1f,1.3f*lifted);
            }
            var brow=bot.Local(.245f-.014f*wipe,.982f-.013f*slump,.192f+.046f*slump);
            var hr=Vector3.Lerp(bot.Local(.264f,.445f,.042f),brow,shade);
            hr=Vector3.Lerp(hr,bot.Local(.438f,.597f,.121f),follow);
            hr=Vector3.Lerp(hr,bot.Local(.381f,.866f,.132f),gasp);
            hr=Vector3.Lerp(hr,bot.Local(.265f,.939f,.177f),salute);
            hr+=(bot.Right*.088f+bot.Fwd*.069f)*(4f*lifted*(1f-lifted));
            var hl=Vector3.Lerp(bot.Local(-.296f,.436f,.088f),bot.Local(-.409f,.667f,.125f),.96f*follow);
            hl=Vector3.Lerp(hl,bot.Local(-.393f,.789f,.106f),gasp);
            var pole=Vector3.Lerp(bot.Right+Vector3.down*.31f-bot.Fwd*.1f,
                bot.Right-Vector3.up*.095f+bot.Fwd*.12f,Rise34(lifted,0f,.26f));
            bot.IkArm(true,hr,pole);
            if (lifted>.13f)
            {
                // Screen the lenses with the long, flat edge of the glove. Most
                // of the rotation belongs in the elbow bearing, not the wrist.
                var fingers=-bot.Right*.86f+Vector3.up*(.33f+.076f*salute)+bot.Fwd*(.32f-.114f*salute);
                var back=bot.Right*.21f+Vector3.up-bot.Fwd*.10f;
                var visor=Quaternion.LookRotation(fingers,back)*shadePalm34;
                bot.TwistSpread(true,Quaternion.Slerp(bot.HandR.rotation,visor,Rise34(lifted,.13f,.98f)),.91f);
            }
            bot.IkArm(false,hl,-bot.Right+Vector3.down*.63f-bot.Fwd*.20f);

            parasol34.localRotation=Quaternion.Euler(1.17f*Mathf.Sin(t*2.15f),1.2f*Mathf.Sin(t*.9f),-5f+.91f*Mathf.Sin(3.24f*t));
            if (!ezOnStage) return;
            var general=ez.Rig;
            float blinkDown=Beat34(t,pun+.18f,pun+.73f,pun+1.45f,enough-.34f);
            float stop=Beat34(t,enough-.29f,enough+.11f,enough+.74f,work-.12f);
            float no=Beat34(t,enough+.20f,enough+.38f,enough+1.01f,work-.18f);
            float pride=Rise34(t,worlds-.18f,worlds+.46f);
            Vector3 target=Vector3.Lerp(SkHeadWorld+Vector3.up*.96f,
                transform.TransformPoint(new Vector3(2.42f,.75f,1.13f)),blinkDown);
            target=Vector3.Lerp(target,transform.TransformPoint(new Vector3(.02f,2.18f,3.8f)),pride);
            General34(t,dt,21f,2f+6.6f*leanIn-4.1f*pride+.93f*final, -2f*leanIn,
                7f*leanIn-5f*pride, 2f+4f*stop+3.2f*pride, .033f+.043f*leanIn,target,
                1.7f*stop+4.4f*final-4f*pride,3.2f*leanIn-4f*blinkDown);
            if(no>0)general.HeadAdd(0f,0f,-5f*no*(.5f+.5f*Mathf.Sin((t-enough)*10.4f)));
            var left=general.Local(-.504f,1.357f+.079f*pride,.227f);
            var right=general.Local(.564f,1.262f,.156f);
            right=Vector3.Lerp(right,general.Local(.691f,1.922f,.299f),stop);
            var away=transform.TransformPoint(new Vector3(1.71f,1.21f,2.82f));
            right=Vector3.Lerp(right,general.Local(.694f,1.698f,.754f),order);
            right=Vector3.Lerp(right,general.Local(.675f,2.247f+.127f*final,.243f),fist);
            Hand34(false,left,.11f);
            Hand34(true,right,.14f+.84f*stop-.14f*fist,order,away);
        }

        void FieldCamera34(float t)
        {
            float pun=Cue34(1),enough=Cue34(2),work=Cue34(3),worlds=Cue34(4);
            float b=alternate34?1f:0f;
            if(t<pun-.21f)
            {
                float u=Glide34(t,-scene.preroll,pun-.21f);
                var target=SK3+new Vector3(-.05f+.03f*u,.889f+.048f*u,.05f);
                var eye=target+new Vector3(-.47f+.37f*u-.09f*b,.146f-.139f*u,1.827f-.251f*u+.096f*b);
                Shot34("hot afternoon",eye,target,31.2f-.8f*u);
            }
            else if(t<enough-.17f)
            {
                // Start on BS-01. Follow his gaze down to the moving silhouette.
                float u=Glide34(t,pun-.21f,enough-.17f);
                float turn=Rise34(t,pun-.04f,pun+1.31f);
                var target=new Vector3(1.665f+.087f*turn,.81f+.021f*turn,.44f+.165f*turn);
                var eye=new Vector3(1.31f-.34f*u+.40f*b,2.66f+.415f*turn,4.47f-.26f*u-.13f*b);
                Shot34("looking for shade",eye,target,39.68f-.36f*u-.32f*b);
            }
            else if(t<work-.17f)
            {
                float u=Glide34(t,enough-.17f,work-.17f);
                float snap=Rise34(t,enough-.09f,enough+.32f)*(OzMotion.Reduced?.13f:1f);
                var target=EZ3+new Vector3(.176f+.019f*u,1.856f+.076f*snap,.169f);
                var eye=target+new Vector3(1.04f-.193f*u+.07f*b,-.195f-.075f*snap+.09f*b,2.38f-.372f*snap-.115f*u);
                Shot34("enough",eye,target,34.2f-1.42f*snap);
            }
            else if(t<worlds-.02f)
            {
                float u=Glide34(t,work-.17f,worlds-.02f);
                var target=new Vector3(-.171f,1.141f+.085f*u,.25f);
                Shot34("back to work",new Vector3(.59f-.47f*u+.22f*b,2.15f-.30f*u,4.65f-.16f*u),target,38.2f);
            }
            else
            {
                float u=Glide34(t,worlds-.02f,scene.length+scene.tail);
                var target=new Vector3(-.124f-.055f*u,1.205f,.198f);
                Shot34("worlds to conquer",new Vector3(-.072f+.41f*u+.38f*b,1.42f+.15f*u,4.823f-.127f*u+.19f*b),target,35.9f);
            }
        }

        void FieldSound34(float t)
        {
            Accent34(t,-.23f,"Ambience/sd_sand_gust_a",-19f,1.06f,"field wind");
            Accent34(t,Cue34(1)+.52f,"Sfx/sd_body_whoosh_b",-17f,1.04f,"escaping shadow");
            Accent34(t,Cue34(2)-.08f,"Sfx/sd_robot_servo_a",-21f,.90f,"command",true);
            Accent34(t,Cue34(3)+.27f,"Sfx/sd_body_whoosh_a",-21f,1.19f,"back to work");
            Accent34(t,Cue34(4)+.27f,"Sfx/sd_robot_servo_c",-23f,1.07f,"rally",true);
        }
    }
}

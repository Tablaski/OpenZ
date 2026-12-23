// OpenZ (GPL-3.0). The final city's eight bridges, each with its own hinge on the parade model.
using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        Transform[] spans20;
        Material paradeLamps20;
        Light paradeFill20;

        void BuildParade20(Transform desk)
        {
            var river=Glow(new Color32(9,52,84,255),new Color(.005f,.065f,.22f),.48f);
            var curb=Lit(new Color32(142,162,183,255),.54f,.24f);
            var core=Lit(new Color32(20,50,73,255),.36f,.42f);
            var lamps=Glow(new Color32(79,192,226,255),new Color(.18f,.79f,1f),1.25f);
            paradeLamps20=Glow(new Color32(189,168,74,255),new Color(1,.63f,.072f),1.25f);
            paradeFill20=AddLight("Parade projection",LightType.Point,new Vector3(-.51f,1.31f,.744f),
                EZ4+Vector3.up*1.72f,new Color(.16f,.64f,1f),.75f,1.85f);

            // Raised model. Split four short blocks with a pair of canals.
            // Retain a wide separation so all eight spans read on a small radio.
            var route=Station("Parade model",new Vector3(-.59f,Console34,1.015f));
            route.SetParent(desk,true);
            Panel("Base",route,0,.022f,0,2.035f,.044f,1.077f,alloy);
            Panel("Relief",route,0,.055f,0,1.996f,.029f,1.031f,core);
            Panel("River",route,0,.076f,0,1.959f,.014f,.99f,river);
            spans20=new Transform[16];
            for(int j=-1;j<=1;j++)
            {
                float z=j*.414f, w=j==0?.152f:.169f;
                Panel("Quay",route,0,.141f,z,1.966f,.148f,w,core);
                Panel("Towpath",route,0,.222f,z,1.966f,.014f,w,curb);
                Panel("Pennants",route,0,.167f,z+.5f*w,1.964f,.022f,.006f,enamel);
                for(int k=0;k<5;k++)
                {
                    float x=(k-2)*.455f, h=.052f+.029f*((k+3)*(j+4)%5);
                    float ww=.088f+.011f*(k%3);
                    Panel("Tower",route,x,.229f+h*.5f,z,ww,h,.098f,alloy);
                    Panel("Penthouse",route,x+.006f,.241f+h,z,.059f,.024f,.063f,core);
                    Panel("Office",route,x,.205f+h,z+.05f,ww*.81f,.018f,.007f,lamps);
                }
            }

            for(int i=0;i<8;i++)
            {
                float x=(1.5f-i%4)*.455f;
                int side=i<4?-1:1;
                // Two rigid leaves. Local positive Z always reaches toward midstream.
                var hinge=Station("Bridge "+(i+1),Vector3.zero);
                hinge.SetParent(route,false);
                hinge.localPosition=new Vector3(x,0,side*.2065f);
                for(int k=0;k<2;k++)
                {
                    int s=k==0?-1:1;
                    var deck=Station("Span",Vector3.zero);
                    deck.SetParent(hinge,false);
                    spans20[2*i+k]=deck;
                    deck.localPosition=new Vector3(0,.222f,s*.128f);
                    deck.localRotation=Quaternion.Euler(0,k*180f,0);
                    Panel("Deck",deck,0,0,.063f,.173f,.017f,.126f,enamel);
                    Panel("Lane",deck,0,.011f,.063f,.014f,.005f,.124f,lamps);
                    Panel("Pier",hinge,0,.18f,s*.108f,.198f,.023f,.038f,brass);
                    for(int e=-1;e<2;e+=2)
                    {
                        Panel("Rail",deck,e*.084f,.018f,.063f,.011f,.042f,.127f,brass);
                        Panel("Beacon",deck,e*.084f,.041f,.063f,.012f,.008f,.127f,paradeLamps20);
                    }
                }
            }

            // The Corporal holds a folded route card. Use the same calibrated hand webs as his ticket.
            pass34=Station("Route card",Vector3.zero);
            Panel("Cover",pass34,0,0,0,.557f,.226f,.010f,paper);
            Panel("Letterhead",pass34,0,.073f,.006f,.553f,.078f,.003f,enamel);
            Panel("Lettering",pass34,.122f,.073f,.008f,.207f,.02f,.003f,paper);
            for(int i=0;i<4;i++)
            {
                float x=(i-1.5f)*.091f;
                for(int row=0; row<2; row++)
                {
                    float y=-.034f+(row-.5f)*.069f;
                    Panel("Canal",pass34,x,y,.006f,.093f,.043f,.003f,river);
                    Panel("Crossing",pass34,x,y,.009f,.029f,.061f,.003f,enamel);
                    Panel("Pin",pass34,x,y+.018f,.012f,.018f,.015f,.004f,paradeLamps20);
                }
            }
        }

        void Parade20(float t,float dt,bool silent)
        {
            var r=ez.Rig;
            float boast=Cue34(1), news=Cue34(2), order=Cue34(3), collapse=news+1.79f;
            float listen=Beat34(t,-.6f,.2f,boast-.09f,boast+.42f);
            float bored=Beat34(t,boast-.37f,boast+.22f,boast+1.09f,boast+1.67f);
            float show=Beat34(t,boast+1.05f,boast+1.81f,boast+2.89f,boast+3.46f);
            float proud=Beat34(t,boast+2.73f,boast+3.45f,collapse-.09f,collapse+.37f);
            float shock=Beat34(t,collapse,collapse+.23f,order-.27f,order+.16f);
            float decide=Rise34(t,order-.39f,order+.15f);
            float fire=Beat34(t,order+1.17f,order+1.63f,End34(3)-.19f,End34(3)+.36f);
            float stamp=Beat34(t,order+2.67f,order+2.94f,order+3.07f,order+3.33f);
            float dark=Rise34(t,collapse+.06f,collapse+.5f);
            var riverLook=transform.TransformPoint(new Vector3(-.27f,1.36f,1.14f));
            Vector3 gaze=Vector3.Lerp(transform.TransformPoint(new Vector3(-.16f,2.36f,3.54f)),
                SkHeadWorld+Vector3.up*.29f,.92f*listen+.79f*decide*(1-fire));
            gaze=Vector3.Lerp(gaze,riverLook,Mathf.Max(show,shock));
            var dismissal=transform.TransformPoint(new Vector3(1.81f,2.03f,1.45f));
            gaze=Vector3.Lerp(gaze,dismissal,.79f*fire);
            float wave=Beat34(t,boast-.03f,boast+.18f,boast+.54f,boast+.87f)+
                .74f*Beat34(t,boast+.68f,boast+.89f,boast+.98f,boast+1.29f);
            General34(t,dt,16f+9f*listen+12f*fire, 1f-6f*proud+8f*show+11f*shock+4f*decide+3f*stamp,
                -2.6f*show+2.6f*listen-1.8f*fire, 6f*listen-5f*proud+9f*fire,
                1.8f+4f*proud+3f*shock+2.3f*fire,.036f+.045f*shock+.024f*show+.021f*stamp,
                gaze,-7f*proud+6f*shock-1.3f*decide+3f*stamp,4f*listen-6f*bored+3f*fire);

            var right=Vector3.Lerp(r.Local(.568f,1.38f,.135f),r.Local(.645f,1.88f+.188f*wave,.246f),bored);
            right=Vector3.Lerp(right,r.Local(.501f,1.57f,.599f),show);
            right=Vector3.Lerp(right,r.Local(.461f,1.96f,.329f),proud);
            right=Vector3.Lerp(right,r.Local(.732f,1.572f,.318f),shock);
            right=Vector3.Lerp(right,r.Local(.76f,1.989f-.16f*stamp,.542f),fire);
            var left=Vector3.Lerp(r.Local(-.57f,1.29f,.072f),r.Local(-.717f,1.72f,.246f),proud);
            Hand34(false,left,.15f+.71f*proud);
            Hand34(true,right,.13f+.74f*bored+.39f*shock,Mathf.Max(show,fire),Vector3.Lerp(riverLook,dismissal,fire));

            float read=Beat34(t,-.72f,-.2f,.99f,1.61f)+Beat34(t,news+.45f,news+.98f,news+1.95f,news+2.56f);
            float sorry=Rise34(t,news+1.53f,news+2.31f);
            float flinch=Beat34(t,order+1.24f,order+1.69f,End34(3)-.16f,End34(3)+.27f);
            float assent=Beat34(t,news-.12f,news+.18f,news+.26f,news+.54f);
            float blink=Beat34(t,2.51f,2.59f,2.63f,2.74f)+Beat34(t,collapse+.32f,collapse+.39f,collapse+.45f,collapse+.52f)
                +Beat34(t,order+1.48f,order+1.54f,order+1.66f,order+1.81f);
            var a=sk.Rig;
            var eyes=Vector3.Lerp(r.Head.position,a.Local(.02f,.68f,.65f),read);
            var mood=flinch>.26f?SkMood.Scared:sorry>.25f?SkMood.Worried:read>.5f?SkMood.Confused:SkMood.Neutral;
            Corporal34(t,dt,-29f+12f*read,1.6f+7f*read-9.6f*flinch+3f*sorry,
                3f*sorry+2f*flinch,6f*assent+5f*read-2f*flinch,.048f*flinch+.017f*sorry,eyes,mood,blink);
            pass34.position=a.Local(0,.478f+.09f*read-.032f*flinch+.005f*Mathf.Sin(2.51f*t),.304f+.034f*read);
            pass34.localRotation=Quaternion.Euler(-8f-13f*read,-28f+10f*read,-2f-4f*flinch);
            GripPass34();

            paradeFill20.intensity=.78f-.42f*dark+.08f*Mathf.Sin(4.5f*t);
            paradeLamps20.SetColor("_EmissionColor",Color.Lerp(new Color(1.7f,.93f,.07f),new Color(1.78f,.026f,.008f),dark));
            for(int i=0;i<8;i++)
            {
                float v=Mathf.Clamp01((t-collapse-i*.052f)/.302f);
                float bend=90f*v*v;
                if(v>.90f)bend=72.9f+10f*Mathf.Sin((v-.9f)*Mathf.PI*9.5f);
                for(int k=0;k<2;k++)
                {
                    spans20[2*i+k].localRotation=Quaternion.Euler(bend+k*11f*v,k*180f,(i%2==0?1f:-1f)*v*(k==0?14f:-7f));
                }
            }
            if(!silent)
            {
                Accent34(t,.11f,"Sfx/SoundV3/s3_ui_paper_slide_b",-19f,1.04f,"parade order");
                Accent34(t,boast+1.43f,"Sfx/sd_radar_ping_a",-20f,1.19f,"parade map",true);
                Accent34(t,collapse+.03f,"Sfx/sd_robot_servo_c",-14f,.96f,"parade bridge");
                Accent34(t,collapse+.49f,"Sfx/sd_robot_servo_c",-16f,.78f,"last bridge",true);
                Accent34(t,order+1.59f,"Sfx/SoundV3/s3_ui_paper_back_a",-16f,1.12f,"dismissed");
            }
            void Shot(string title,Vector3 start,Vector3 end,Vector3 at,float fov,float u,Vector3 focus)
            {
                Vector3 eye=Vector3.Lerp(start,end,u);
                Shot34(title,eye,at,fov,Vector3.Distance(eye,focus));
            }
            var boss=EZ4+Vector3.up*2.016f;
            var clerk=new Vector3(1.085f,1.547f,.599f);
            var both=new Vector3(.085f,1.667f,.54f);
            if(t<1.53f)
                Shot("Parade plans",new Vector3(.29f,2.42f,5.08f),new Vector3(.145f,2.16f,4.87f),both,35f,Glide34(t,-.65f,1.53f),boss);
            else if(t<boast-.135f)
                Shot("Quick word",new Vector3(-.04f,1.76f,2.82f),new Vector3(.208f,1.68f,2.724f),clerk,29f,Glide34(t,1.53f,boast-.135f),clerk);
            else if(t<news-.135f)
                Shot("All named after me",new Vector3(.543f,1.965f,3.779f),new Vector3(.172f,2.039f,3.483f),
                    boss+new Vector3(.091f,-.093f,.047f),28.9f,Glide34(t,boast,news),boss);
            else if(t<collapse-.313f)
                Shot("Tiny detail",new Vector3(-.126f,1.93f,2.835f),new Vector3(.049f,1.739f,2.56f),clerk,29f,Glide34(t,news,collapse),clerk);
            else if(t<collapse+1.123f)
            {
                var city=new Vector3(-.59f,1.146f,1.015f);
                Shot("The route",new Vector3(-.425f,3.536f,2.359f),new Vector3(-.695f,3.481f,2.394f),city,36.3f,Glide34(t,collapse-.313f,collapse+1.123f),city);
            }
            else if(t<order+1.296f)
                Shot("Change of plan",new Vector3(.309f,1.673f,3.21f),new Vector3(.387f,1.61f,3.017f),boss,26.8f,Glide34(t,collapse+.8f,order+1.296f),boss);
            else
                Shot("Dismissal",new Vector3(.632f,2.063f,4.784f),new Vector3(.278f,1.959f,4.537f),both,34f,Glide34(t,order,End34(3)+.72f),boss);
        }
    }
}

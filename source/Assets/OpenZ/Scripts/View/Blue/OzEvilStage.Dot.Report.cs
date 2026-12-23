// OpenZ (GPL-3.0). Both halves of the signal gag share the same hillside,
// cast, lighting and live receiver. No HQ insert, hidden tablet or duplicate cast.
using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        void CarryDot(float t,float lift,float turn,float step,bool running)
        {
            var a=sk.Rig;
            var target=running
                ? a.Local(.307f+.046f*turn,.548f+.068f*lift,.218f+.086f*step)
                : a.Local(.137f-.054f*turn,.508f+.041f*lift,.35f+.05f*turn);
            Vector3 pole=a.Right*.786f+Vector3.down-a.Fwd*.147f;
            a.IkArm(true,target,pole);
            // The body sits above, and just forward of, his right mitten.
            // Keep the receiver's heel in the fist even at full extension.
            var normal=running
                ? new Vector3(.375f+.136f*step,.65f-.086f*step,.796f)
                : new Vector3(-.669f-.056f*turn,.673f+.11f*turn,.514f-.129f*turn);
            float roll=running ? -6.79f+9.175f*step : -3.4f+2.151f*turn+1.81f*Mathf.Sin(t*3.1f);
            var tilt=transform.rotation*Quaternion.LookRotation(normal,Vector3.up)*Quaternion.AngleAxis(roll,Vector3.forward);
            Vector3 hand=Vector3.Lerp(a.HandR.position,a.HandPoint(true),.51f);
            hand+=Vector3.ClampMagnitude(a.HandR.position-a.ForeArmR.position,.049f);
            dotBrace.SetPositionAndRotation(hand-tilt*new Vector3(-.088f,-.127f,-.039f),tilt);
        }

        void ReadDot(float t,float then)
        {
            // Aim through the centre of the physical face of the receiver.
            // Inset sees a thumb and casing before the push into the trace.
            float u=Glide34(t,then+.891f,then+2.92f);
            Vector3 centre=Vector3.Lerp(new Vector3(.065f,0,.063f),dotSignal.localPosition,.14f+.551f*u);
            Vector3 at=transform.InverseTransformPoint(dotScope.TransformPoint(centre));
            Vector3 front=transform.InverseTransformDirection(dotScope.forward);
            Vector3 vertical=transform.InverseTransformDirection(dotScope.up);
            Vector3 across=transform.InverseTransformDirection(dotScope.right);
            Vector3 eye=at+front*(.594f-.268f*u)+vertical*(.116f-.148f*u)+across*(.099f-.14f*u);
            Shot34("Moving contact",eye,at,30.28f);
            cam.transform.localRotation=Quaternion.LookRotation(at-eye,vertical);
            dof.gaussianStart.value=Vector3.Distance(at,eye)+.085f;
            dof.gaussianEnd.value=dof.gaussianStart.value+.48f;
        }

        void HoldDotReport(float t,float dt)
        {
            float ask=Cue34(0), bad=Cue34(1), then=Cue34(2);
            float shock=Beat34(t,ask-.191f,ask+.356f,ask+.619f,bad+.27f);
            float point=Beat34(t,bad-.051f,bad+.312f,then-.921f,then-.217f);
            float worried=Rise34(t,bad-.371f,bad+.416f);
            float glance=Beat34(t,bad-.38f,bad+.13f,then-.128f,then+.341f);
            float read=Beat34(t,then-.16f,then+.41f,then+2.28f,then+3.16f);
            float twist=Rise34(t,then+2.49f,then+3.24f);
            float reply=Rise34(t,bad+.398f,bad+.96f);
            float check=Rise34(t,then-.187f,then+.274f);
            var origin=new Vector3(DotOffset,0,0);
            ez.Root.localPosition=origin+new Vector3(-.649f,0,-.078f);
            sk.Root.localPosition=origin+new Vector3(.694f,0,.331f);
            var boss=ez.Rig;
            var aid=sk.Rig;
            Vector3 bossHead=transform.TransformPoint(origin+new Vector3(-.557f,2.117f,.057f));
            var eyes=Vector3.Lerp(bossHead,transform.TransformPoint(origin+new Vector3(.69f,1.215f,3.8f)),.19f*reply);
            eyes=Vector3.Lerp(eyes,aid.Root.position+transform.forward*.678f+Vector3.up*.691f,check*(1f-twist));
            float blink=Beat34(t,bad+.799f,bad+.85f,bad+.89f,bad+.962f);
            Corporal34(t,dt,-28.61f,-2.62f+6.309f*point,4.114f*shock-6.02f*point,
                -2.569f+10.14f*Beat34(t,bad+.427f,bad+.539f,bad+.689f,bad+.978f),.016f*worried,
                eyes,t<bad-.087f?SkMood.Scared:t<then?SkMood.Worried:SkMood.Confused,blink);
            CarryDot(t,point+.38f*read,read,0f,false);
            // Settle the general's glove against his own belt for the
            // reverse. A single cut-off knuckle otherwise hangs above the aide.
            float settle=Beat34(t,bad-.531f,bad-.101f,then-.127f,then+.289f);
            var aside=transform.TransformPoint(origin+new Vector3(-.083f-.431f*settle,1.221f-.085f*settle,.175f+.027f*settle));
            Vector3 focus=dotScreen.position+Vector3.up*.69f;
            Vector3 look=Vector3.Lerp(focus,SkHeadWorld+Vector3.up*.435f,glance+.93f*twist);
            General34(t,dt,22f+7.86f*glance,5.63f*read-3.21f*shock+1.6f*twist,
                -1.42f*glance,5.28f*glance,1.18f+4.053f*shock,.017f+.027f*read,
                look,-1.34f+2.76f*read-3.31f*shock-4.1f*twist,6.14f*twist-3.35f*glance);
            // Follow his eyes to the moving blip, with both actors' faces
            // clear above it. Let him flinch back for the last word.
            Vector3 indicate=Vector3.Lerp(aside,dotScreen.position+Vector3.up*.264f+transform.forward*.122f,.374f*read);
            Hand34(true,indicate+.141f*Vector3.up*shock,.26f+.27f*shock,.78f*read,dotScreen.position);
            Hand34(false,boss.Local(-.497f,1.308f+.543f*shock+.223f*twist,.198f+.331f*shock+.19f*twist),
                .21f+.62f*shock+.56f*twist);
            aid.IkArm(false,aid.Local(-.263f-.112f*point,.394f+.388f*point+.098f*twist,.178f+.031f*point),
                -aid.Right+Vector3.down*.38f);
            if(t<ask+.376f)
            {
                float u=Glide34(t,-.6f,ask+.383f);
                Shot34("Outpost",origin+new Vector3(.083f-.298f*u,1.079f+.091f*u,4.826f-.171f*u),
                    origin+new Vector3(-.078f,1.235f+.011f*u,-.194f),36.23f-.43f*u);
                dof.gaussianStart.value=7.15f;
                dof.gaussianEnd.value=25f;
                dof.gaussianMaxRadius.value=.64f;
            }
            else if(t<bad-.086f)
            {
                float u=Glide34(t,ask+.373f,bad);
                Shot34("Gone",origin+new Vector3(.263f-.304f*u,1.798f-.012f*u,2.001f-.149f*u),
                    origin+new Vector3(-.487f,1.981f+.097f*u,.111f),34.72f);
            }
            else if(t<then-.151f)
            {
                float u=Glide34(t,bad-.082f,then-.157f);
                Shot34("Who took it",origin+new Vector3(.111f-.176f*u,1.1f+.187f*u,2.431f-.074f*u),
                    origin+new Vector3(.678f+.006f*u,.907f-.031f*u,.506f),31.126f-1.024f*u);
            }
            else if(t<then+.893f)
                Shot34("Reading",origin+new Vector3(.688f-.42f*Glide34(t,then,then+.99f),1.898f,1.977f),
                    origin+new Vector3(-.461f,1.979f,.089f),35.29f);
            else if(t<then+2.872f) ReadDot(t,then);
            else
            {
                float u=Glide34(t,then+2.86f,dotReveal-.03f);
                Shot34("Fast",origin+new Vector3(1.057f-.657f*u,1.798f,1.82f-.204f*u),
                    origin+new Vector3(-.527f,2.04f,.087f),32.41f-1.11f*u);
            }
        }
    }
}

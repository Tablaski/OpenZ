// OpenZ (GPL-3.0). RL4, the driver gets to break the bad news.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        sealed class EscapeHand
        {
            readonly Transform upper, lower, palm, socket;
            readonly float sign;
            public EscapeHand(Boy b,bool right)
            {
                string side=right ? "Right" : "Left";
                upper=Find(b.t,side+"Arm"); lower=Find(b.t,side+"ForeArm");
                palm=Find(b.t,side+"Hand"); socket=Find(b.t,right ? "HAND_R" : "HAND_L");
                sign=right ? 1f : -1f;
            }
            public bool Ready => upper && lower && palm;
            public void At(Transform stage, Vector3 contact, float pitch, float palmTurn)
            {
                // Follow each grip with an independent elbow target and
                // leave a small bend at full reach.
                Vector3 ab=lower.position-upper.position;
                Vector3 bc=palm.position-lower.position;
                Vector3 grip=socket && socket.IsChildOf(palm) ? socket.position-palm.position : bc.normalized*.14f;
                Vector3 facing=stage.TransformDirection(new Vector3(palmTurn,pitch,1f)).normalized;
                Quaternion rot=Quaternion.FromToRotation(grip,facing)*palm.rotation;
                Vector3 aim=stage.TransformPoint(contact)-grip.magnitude*facing;
                Vector3 reach=aim-upper.position;
                float a=ab.magnitude,b=bc.magnitude;
                float d=Mathf.Clamp(reach.magnitude,Mathf.Abs(a-b)+.004f,(a+b)*.975f);
                Vector3 axis=reach.normalized;
                Vector3 pole=stage.TransformDirection(new Vector3(.69f*sign,-1,-.38f));
                Vector3 outwards=Vector3.ProjectOnPlane(pole,axis).normalized;
                float x=(a*a + d*d - b*b)/(2f*d);
                float y=Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                Vector3 elbow=upper.position+axis*x+outwards*y;
                upper.rotation=Quaternion.FromToRotation(ab,elbow-upper.position)*upper.rotation;
                lower.rotation=Quaternion.FromToRotation(palm.position-lower.position,
                    upper.position+axis*d-lower.position)*lower.rotation;
                palm.rotation=rot;
            }
        }

        // Talk plays on a standing skeleton. Seat the pilots at the hips without
        // disturbing the head performance or either hand target.
        sealed class FlightLeg
        {
            readonly Transform thigh,shin,foot;
            public FlightLeg(Boy b,string side)
            {
                thigh=Find(b.t,side+"UpLeg");
                shin=Find(b.t,side+"Leg");
                foot=Find(b.t,side+"Foot");
            }
            public void Sit(Transform cabin,Vector3 centre)
            {
                if(!thigh || !shin || !foot)return;
                float spread=Mathf.Sign(cabin.InverseTransformPoint(thigh.position).x-centre.x);
                var knee=cabin.TransformDirection(new Vector3(.10f*spread,-.183f,1f));
                var pedal=cabin.TransformDirection(new Vector3(.023f*spread,-1,.19f));
                var boot=foot.rotation;
                thigh.rotation=Quaternion.FromToRotation(shin.position-thigh.position,knee)*thigh.rotation;
                shin.rotation=Quaternion.FromToRotation(foot.position-shin.position,pedal)*shin.rotation;
                foot.rotation=boot;
            }
        }
        FlightLeg[] pilotLegs;
        EscapeHand aFlight,bFlight,aLink,bLink;
        float escapeTalkA,escapeTalkB;

        bool BeginEscape()
        {
            if ((winId!="C8" && winLines.Length!=4)||!cam) return false;
            WinCast(new Vector3(5.957f,0,-.093f),-10.65f,
                    FlightOrigin+new Vector3(.605f,0,0),-7f,
                    FlightOrigin+new Vector3(-.6f,0,.032f),7f,false);
            escapeTalkA=ClipLen(alanB,"Talk");
            escapeTalkB=ClipLen(bradB,"Talk");
            aFlight=new EscapeHand(alanB,true); aLink=new EscapeHand(alanB,false);
            bFlight=new EscapeHand(bradB,false); bLink=new EscapeHand(bradB,true);
            if (!aFlight.Ready || !bFlight.Ready || !aLink.Ready || !bLink.Ready ||
                escapeTalkA < .1f || escapeTalkB < .1f) return false;
            if(dof!=null) { dof.aperture.Override(6.7f); dof.focalLength.Override(47f); }
            pilotLegs=new[]{new FlightLeg(alanB,"Left"),new FlightLeg(alanB,"Right"),
                new FlightLeg(bradB,"Left"),new FlightLeg(bradB,"Right")};
            CockpitView();
            return true;
        }

        void TickEscape(float t,int line,float jaw)
        {
            // Brad notices the fort through the windscreen. He has an excuse until Alan enables AUTO.
            float calm=OzMotion.Reduced ? .16f : 1f;
            float surprise=Beat34(t,winLines[0].start+.451f,.516f,.741f);
            float scan=Shape34(t,-.31f,.418f,2.127f,3.354f);
            float alan=Shape34(t,winLines[1].start-.383f,winLines[1].start+.28f,6.574f,7.236f);
            float brad=Shape34(t,5.736f,6.505f,7.377f,8.094f);
            float excuse=Beat34(t,8.014f,.418f,.537f);
            float engage=winLines[3].start-.58f;
            float hit=t-engage;
            float arm=Shape34(hit,-.92f,-.062f,.219f,.934f);
            float press=Shape34(hit,-.109f,.006f,.212f,.327f);
            float approach=Shape34(hit,-.916f,-.566f,-.451f,-.037f);
            float withdraw=Shape34(hit,.136f,.43f,.51f,.99f);
            float coast=Rise34(hit,-.06f,.607f);
            float read=Shape34(hit,-1.417f,-.656f,.287f,.901f);
            float see=Shape34(hit,.03f,.583f,1.311f,2.046f);
            float deadpan=Rise34(hit,.39f,1.012f);
            float caught=Rise34(hit,1.296f,2.18f);
            float accent=Beat34(t,winLines[3].end-.284f,.211f,.337f);
            float drift=calm*(.64f*Mathf.Sin(1.465f*t)+.23f*Mathf.Sin(4.05f*t+.66f));
            var ang=Quaternion.Euler(-3.2f-2.67f*drift,-1f,(1-coast)*(2.97f*drift+4.71f*excuse));
            flightStick.localRotation=ang;
            flightSwitch.localPosition=AutoKey-Vector3.up*(press*.023f);
            bool on=hit>=0;
            flightAuto.sharedMaterial=on?escapeMint:escapeAmber;
            flightPilot.sharedMaterial=on?escapeFaint:escapeMint;
            flightLamp.sharedMaterial=on?escapeMint:escapeFaint;
            flightGlow.color=Color.Lerp(new Color(1,.51f,.206f),new Color(.14f,1,.65f),coast);
            flightGlow.intensity=.192f+.21f*Beat34(hit,.19f,.17f,.453f);
            flightGlass.intensity=.236f+(1-Rise34(t,.154f,3.714f))*(2.956f+.597f*drift);
            WinTake(alanB,"Talk",.22f+.055f*Mathf.Sin(2.183f*t),escapeTalkA);
            WinTake(bradB,"Talk",.286f+.08f*Mathf.Sin(1.693f*t),escapeTalkB);
            WinPose(alanB,6.91f+6.6f*scan-7.9f*alan+17.6f*read-6.4f*deadpan+4.78f*accent+drift,
                -4.7f-25.3f*alan-18.2f*read-29.1f*deadpan,3.64f*alan+5.33f*deadpan,1.6f+2.6f*scan+5.1f*arm);
            WinPose(bradB,1.11f+11.7f*scan-10.7f*surprise-5.3f*excuse+21.4f*see-2.887f*caught-drift,
                1.53f+15.2f*scan+31.8f*brad-8.47f*excuse+15.88f*see+28.6f*caught,
                -4.22f*brad-1.6f*scan+5.74f*caught,1.018f+4.981f*scan-4.9f*surprise+3.1f*see-3.15f*caught);
            for(int i=0;i<pilotLegs.Length;i++)
                pilotLegs[i].Sit(escapeCabin,new Vector3(i<2 ? .605f : -.6f,0f,0f));
            // Maintain grip throughout the changeover. Joystick ownership never changes.
            bFlight.At(escapeCabin,new Vector3(-.952f,1.144f,.347f),-.269f,.067f);
            bLink.At(escapeCabin,flightStick.localPosition+ang*new Vector3(.018f,.305f,.014f),.116f,-.17f);
            aFlight.At(escapeCabin,new Vector3(.96f,1.132f,.297f),-.29f,-.142f);
            var home=new Vector3(.321f,1.095f,.257f);
            var key=flightSwitch.localPosition+new Vector3(.073f,.076f,-.016f);
            var reach=Vector3.Lerp(home,key,arm);
            reach.y+=.171f*approach+.161f*withdraw;
            aLink.At(escapeCabin,reach,-.283f-.33f*arm,-.29f-.3f*arm);
            rig.extraMouth=0f;
            void Shot(Vector3 from,Vector3 to,float angle,float roll=0,float focus=.012f) =>
                WinLens(FlightOrigin+from,FlightOrigin+to,angle,focus,calm*roll);
            if(hit<-.65f)
            {
                float move=Rise34(t,-.6f,8.72f);
                Shot(new Vector3(.091f-.221f*move,1.626f-.091f*move,2.898f-.295f*move),
                     new Vector3(.006f-.044f*move,1.536f+.013f*move,.149f),30.96f,.42f*drift-.281f);
            }
            else if(hit<.41f)
            {
                float move=Rise34(hit,-.91f,.721f);
                Shot(new Vector3(-.324f+.121f*move,1.708f,1.227f-.068f*move),
                     new Vector3(.012f,1.17f,.394f),31.78f,.825f,-.021f);
            }
            else
            {
                float move=Rise34(hit,.05f,3.183f);
                Shot(new Vector3(.183f-.206f*move,1.617f+.053f*move,2.744f-.143f*move),
                     new Vector3(.055f-.096f*move,1.545f+.008f*move,.135f),30.62f,.34f*drift);
            }
        }

        void EndEscape()
        {
            if(escapeCabin)
            {
                escapeCabin.gameObject.SetActive(false);
                Destroy(escapeCabin.gameObject);
            }
            if(escapeBoxMesh) Destroy(escapeBoxMesh);
            foreach(var item in flightOwned)
            {
                if(!item) continue;
                if(item is Material material) madeMats.Remove(material);
                Destroy(item);
            }
            flightOwned.Clear();
            escapeCabin=flightSwitch=flightStick=null;
            flightLamp=flightPilot=flightAuto=null;
            flightGlass=flightGlow=null;
            aFlight=bFlight=aLink=bLink=null;
            pilotLegs=null;
        }
    }
}

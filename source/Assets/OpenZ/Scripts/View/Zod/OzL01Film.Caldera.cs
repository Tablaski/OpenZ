using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    public sealed partial class OzL01Film
    {
        internal const float GateImpact=Contact;
        bool onBasalt;
        Team approachTeam;
        internal static void MagmaWorld(Material sky)
        {
            var planet=Need<Texture2D>("OpenZ/Command/World2");
            sky.SetTexture("_Planet",planet);
            sky.SetFloat("_Molten",1f);
        }

        // Match the runway to the parked model even when the starting side has been swapped.
        // Keep the screen sweep moving with the cockpit, even while the
        // physical camera crosses behind the engines. The pilot rolls into
        // the climb in projection as we pitch down towards the clouds.
        void GateTrack(float t,float roll,float half,ref Quaternion view,ref Vector3 lever)
        {
            float u=Mathf.Clamp01(t/2.865f);
            float cross=u*(.726f+u*(1.548f-1.274f*u));
            float x=-.687f+.904f*cross-.219f*Ease(2.99f,4.524f,t);
            float y=-.231f+.182f*Ease(-.427f,2.42f,t)+.325f*Ease(2.08f,4.378f,t);
            float bank=OzMotion.Reduced?0f:roll;
            float w=1f-Ease(4.291f,4.92f,t);
            var framing=new Vector3(x*Mathf.Min(lens.aspect,1.835f)*half,y*half,1f)*lever.z;
            var noBank=Quaternion.LookRotation(view*Vector3.forward,Vector3.up);
            var full=noBank*Quaternion.AngleAxis(bank,Vector3.forward);
            var wanted=Quaternion.Inverse(view)*full*framing;
            lever=Vector3.Lerp(lever,wanted,w);
        }

        // Keep the propulsion cue and PA intelligible. Let the riff carry the
        // descent, make a clean gap for the terminal chime and foil the reveal.
        static float GateScore(float t,float total)
        {
            float lift=Ease(3.92f,4.36f,t)*(1f-Ease(7.11f,7.53f,t));
            float doors=1f-Ease(8.81f,9.52f,t);
            float desk=Ease(11.79f,12.41f,t)*(1f-Ease(19.22f,19.71f,t));
            float punch=Ease(20.24f,20.36f,t)*(1f-Ease(20.57f,21.13f,t));
            float outCue=Ease(26.65f,27.18f,t)*(1f-Ease(total-.49f,total-.046f,t));
            return (.566f+.461f*lift)*doors+.34f*desk+.69f*punch+.891f*outCue;
        }

        #if UNITY_EDITOR
        internal string ReadFlight()
        {
            if(!ship || !ship.gameObject.activeSelf || now>=Radio) return null;
            var center=ship.position+2.44f*ship.up;
            var nose=lens.WorldToViewportPoint(center+2f*ship.forward);
            var tail=lens.WorldToViewportPoint(center-2f*ship.forward);
            var c=lens.WorldToViewportPoint(center);
            var v=lens.WorldToViewportPoint(center+.01f*velocity)-c;
            return System.FormattableString.Invariant($"air,{now:F4},{c.x:F5},{c.y:F5},{nose.x-tail.x:F5},{nose.y-tail.y:F5},{v.x:F6},{v.y:F6},{Vector3.Dot(ship.forward,velocity.normalized):F5},{heading:F2}");
        }
        #endif

        Vector3 GatePath(float t)
        {
            // The Blue approach crosses the fort roof. Keep the whole extended
            // undercarriage clear of the turret until the last flare over the pad.
            float rise=approachTeam==Team.Blue ? 6.84f * Ease(4.086f,5.996f,t)*(1f-Ease(6.203f,Contact,t)) : 0f;
            return GateDescent(t)+Vector3.up*rise;
        }

        Vector3 GateDescent(float t)
        {
            var turn=Quaternion.Euler(0,heading,0);
            var ridge=pad+turn*new Vector3(6.7f,18.3f,-30.6f);
            var glide=turn*new Vector3(-8.6f,-8.6f,19.4f);
            var flare=pad+turn*new Vector3(-1.72f,6.1f,-8.2f);
            var slow=turn*new Vector3(2.4f,-7.4f,11.38f);
            if(t<=4.92f) return Arc(t,Join,4.92f,ridge-glide*(4.92f-Join)+Vector3.up*9.3f,ridge,
                glide+Vector3.up*(-12.37f),glide);
            if(t<=6.3f) return Arc(t,4.92f,6.3f,ridge,flare,glide,slow);
            return Arc(t,6.3f,Contact,flare,pad,slow,Vector3.down*2.35f);
        }

        void GateCamera(float t)
        {
            var turn=Quaternion.Euler(0,heading,0);
            var u=Ease(4.92f,Radio,t);
            bool blue=approachTeam==Team.Blue;
            var near=blue?new Vector3(-12.2f,13.38f,-16.3f):new Vector3(-3.9f,12.74f,18.3f);
            var far=blue?new Vector3(11.33f,10.88f,-18.85f):new Vector3(9.98f,13.43f,17.35f);
            Vector3 eye=ship.position+Vector3.Lerp(near,far,u);
            float j=Mathf.Max(t-Contact,0f);
            float shake=OzMotion.Reduced?0f:Mathf.Sin(j*32f)*Mathf.Exp(-6.97f*j);
            eye.y+=.251f*shake;
            var at=ship.position + Vector3.up*(1.9f+.39f*(1-u)) + turn*new Vector3(-1.7f,0f,1.52f);
            if(blue) at.y+=1.54f*Ease(5.42f,7.53f,t);
            shot.HolidayPose(t<6.56f?"lava_glide":"lava_contact",eye,at,40f+2.6f*u,
                2.45f*(1-Ease(4.92f,6.72f,t))+.68f*shake,0f);
        }

        void GateSurvey(float t,float total)
        {
            bool b=approachTeam==Team.Blue;
            float duration=total-Radio;
            float u=Mathf.Clamp01((t-Radio)/duration);
            // Diagonal forts, long narrow battlefield. Keep the centre open beside the inset.
            Vector3 a=b?new Vector3(74f,3.8f,-155f):new Vector3(64f,3.8f,-89f);
            Vector3 c=b?new Vector3(66f,1f,-116f):new Vector3(77f,1f,-125f);
            Vector3 d=b?new Vector3(36f,1f,-99f):new Vector3(113f,1f,-136f);
            var at=Vector3.Lerp(Vector3.Lerp(a,c,u),Vector3.Lerp(c,d,u),u);
            float arc=Mathf.Lerp(b?202f:-34f,b?128f:19f,u)*Mathf.Deg2Rad;
            float range=Mathf.Lerp(57f,46f,u);
            Vector3 eye=at+new Vector3(-Mathf.Sin(arc)*range,51f+Mathf.Sin(u*Mathf.PI)*13f,-Mathf.Cos(arc)*range);
            shot.HolidayPose("lava_valley",eye,at,46.8f+1.6f*u,0f,Ease(total-2.94f,total-.12f,t));
        }
    }
}

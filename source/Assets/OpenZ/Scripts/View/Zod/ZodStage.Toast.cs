// OpenZ (GPL-3.0). RW2, an interrupted Rocket Fuel toast.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        sealed class ToastArm
        {
            // The two hands nearest the lens. The opposite arms hang in the
            // actors' own idle pose so there is no leftover pantomime of a sip.
            readonly Boy boy;
            readonly Transform upper, lower, palm, can;
            readonly Quaternion restRotation, mount;
            readonly Vector3 restPosition, restScale, socket;
            readonly float side, length;
            const float TinScale = .622f;
            public bool Ready => upper && lower && palm && can && can.IsChildOf(palm) && length > .01f;
            public ToastArm(Boy b,bool right)
            {
                boy=b;
                string prefix=right ? "Right" : "Left";
                side=right ? 1f : -1f;
                upper=Find(b.t,prefix+"Arm"); lower=Find(b.t,prefix+"ForeArm"); palm=Find(b.t,prefix+"Hand");
                can=right ? b.canR : b.can;
                length=ClipLen(b,"Idle");
                if(!Ready) return;
                restRotation=can.localRotation; restPosition=can.localPosition; restScale=can.localScale;
                mount=Quaternion.Inverse(palm.rotation)*can.parent.rotation;
                socket=palm.InverseTransformPoint(can.parent.position);
                Cans(b,!right,right);
            }
            public void Reset()
            {
                if(!Ready) return;
                can.SetLocalPositionAndRotation(restPosition,restRotation);
                can.localScale=restScale;
            }
            public void Pose(float seconds)
            {
                WinTake(boy,"Idle",Mathf.Clamp(.18f+seconds*.58f,.012f,1.13f),length);
            }
            public void Meet(Transform stage,float closing,float descent,float rebound, bool inside=false)
            {
                // Both prefabs use the same .170 x .318 tin, but the two actor
                // scales differ. Size the tin in stage space, independently of
                // either skeleton. The .124m shoulder of its rolled rim is the
                // first point of contact at this inclination.
                float world=Mathf.Abs(stage.lossyScale.y);
                float unit=TinScale*world;
                Vector3 p=can.parent.lossyScale;
                can.localScale=new Vector3(unit/Mathf.Abs(p.x),unit/Mathf.Abs(p.y),unit/Mathf.Abs(p.z));
                float place=inside?-side:side;
                float cant=Mathf.Lerp(2.6f,11.38f,closing) - rebound*5.5f - descent*4.34f;
                float radians=cant*Mathf.Deg2Rad;
                float meet=TinScale*(.085f*Mathf.Cos(radians)+.124f*Mathf.Sin(radians))-.00068f;
                float apart=Mathf.Lerp(.284f,meet,closing)+.090f*rebound+.091f*descent;
                float high=Mathf.Lerp(1.448f,1.575f,closing)+.025f*rebound-.154f*descent;
                float forward=Mathf.Lerp(.574f,.579f,closing)-.025f*descent-(inside?.061f:0f);
                float arc=Mathf.Sin(Mathf.PI*closing);
                Vector3 goal=stage.TransformPoint(new Vector3(place*apart,high+.033f*arc,forward+.026f*arc));

                // Turn both knuckles outward and bring the thumb round the
                // back. Use each authored socket, not an arbitrary world point
                // on the actor. Preserve the solver's true wrist on every frame.
                float open=Mathf.Lerp(18f,side>0f ? 24f : 30f,closing)-rebound*4.5f;
                Vector3 heading=Quaternion.AngleAxis(side*(open+(inside?113f:0f)),Vector3.up)*Vector3.right;
                Quaternion lean=stage.rotation*Quaternion.AngleAxis(cant*place,Vector3.forward);
                Quaternion tin=lean*Quaternion.LookRotation(Vector3.up,heading);
                Quaternion grip=tin*Quaternion.AngleAxis(4f,Vector3.up)*
                    Quaternion.AngleAxis(-side*(29f+cant*.59f),Vector3.right)*Quaternion.Inverse(mount);
                Vector3 pad=side>0 ? new Vector3(-.041f,-.052f,-.026f) : new Vector3(-.031f,.043f,-.026f);
                Vector3 held=Vector3.Scale(socket,palm.lossyScale)+mount*(world*pad);
                Vector3 target=goal-grip*held;
                Vector3 ab=lower.position-upper.position;
                Vector3 bc=palm.position-lower.position;
                Vector3 reach=target-upper.position;
                float a=ab.magnitude, b=bc.magnitude;
                float d=Mathf.Clamp(reach.magnitude,Mathf.Abs(a-b)+.004f*world,(a+b)*.985f);
                Vector3 axis=reach.normalized;
                Vector3 pole=stage.TransformDirection(new Vector3(.54f*side,-1,side>0f ? .128f : -.075f));
                Vector3 bend=Vector3.ProjectOnPlane(pole,axis).normalized;
                float along=(a*a + d*d - b*b)/(2f*d);
                float rise=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                Vector3 elbow=upper.position+axis*along+bend*rise;
                upper.rotation=Quaternion.FromToRotation(ab,elbow-upper.position)*upper.rotation;
                lower.rotation=Quaternion.FromToRotation(palm.position-lower.position,
                    upper.position+axis*d-lower.position)*lower.rotation;
                palm.rotation=grip;
                can.SetPositionAndRotation(palm.position+grip*held,tin);
            }
        }

        ToastArm toastA,toastB;

        bool BeginToastWin()
        {
            if (winLines.Length < 4 || !alanB.canR || !bradB.can) return false;
            WinCast(new Vector3(1.54f,0,-1.37f),-12f,
                new Vector3(.617f,0,.149f),-46f,new Vector3(-.579f,0,.149f),66.2f,true);
            toastA=new ToastArm(alanB,true);
            toastB=new ToastArm(bradB,false);
            if (dof != null) dof.aperture.Override(5.78f);
            return toastA.Ready && toastB.Ready;
        }

        void TickToastWin(float t)
        {
            float quiet=t-winLines[0].start;
            float warn=t-winLines[1].start;
            float praise=t-winLines[2].start;
            float rule=t-winLines[3].start;
            float after=t-winLines[3].end;
            float calm=OzMotion.Reduced ? .15f : 1f;
            float stageKey=Rise34(quiet,-.098f,.192f);
                                                                          
                                                                             
            key.intensity=Mathf.Lerp(7.43f,12.859f,stageKey);
            fill.intensity=Mathf.Lerp(3.21f,4.84f,stageKey);
            rim.intensity=Mathf.Lerp(8.42f,12.81f,stageKey);
            float pivot=Mathf.Lerp(winLines[2].start,winLines[2].end,.46f);
            float then=winLines[3].start+2.741f;
            float orders=Beat34(warn,.606f,.409f,.576f);
            float proud=Beat34(praise,.618f,.452f,.826f);
            float party=Rise34(t,then-.174f,then+.235f);
            float halt=Rise34(quiet,.02f,.296f);
            // The close toast is a separate setup. Hold the General
            // outside that lens until the cut opens the corridor behind them.
            bool closeToast=quiet<-.085f;
            float enter=Rise34(quiet,-.179f,.727f);
            float settle=Beat34(quiet,.254f,.202f,.498f);
            float step=Mathf.Sin(Mathf.PI*enter*2f);
            model.localPosition=closeToast ? new Vector3(4.84f,0f,-1.37f) :
                Vector3.Lerp(new Vector3(1.767f,0,-1.37f),new Vector3(.029f,0,-1.029f),enter)
                + new Vector3(.033f*step,.039f*Mathf.Abs(step),.032f*step);
            model.localRotation=Quaternion.Euler(0,Mathf.Lerp(-42f,1.6f,enter),0);
            float study=Shape34(quiet,.29f,.894f,1.46f,2.25f)-Shape34(warn,.87f,1.6f,2.38f,3.04f);
            float check=Rise34(t,pivot-.39f,pivot+.294f)*(1f-Rise34(rule,-.16f,.439f));
            float final=Beat34(t,then+.205f,.272f,.579f);
            rig.gazeYaw= 18.1f*study - 12f*check + 2.98f*Mathf.Sin(t*2.7f) - 4.12f*party;
            rig.gazePitch=4.2f+7.82f*settle+3.46f*orders-4.1f*proud+4.4f*final-4.13f*party;
            rig.drySmile=.43f*proud+.65f*party;
            Vector3 right=Vector3.Lerp(new Vector3(.405f,1.25f,.18f),new Vector3(.183f,1.8f,.428f),settle);
            right=Vector3.Lerp(right,new Vector3(.326f,1.687f,.473f),orders+.75f*check);
            right=Vector3.Lerp(right,new Vector3(.436f,1.692f,.434f),party*(1f-Rise34(after,-.16f,.61f)));
            Vector3 left=Vector3.Lerp(new Vector3(-.386f,1.367f,.161f),new Vector3(-.456f,1.683f,.381f),.88f*proud+.89f*final);
            WinArms(2.07f+3.64f*settle+2.03f*orders-1.44f*proud+4.11f*final,
                4.47f*study+3.54f*step-6.49f*check,right,left);

            // The first pullback after impact stops halfway to their mouths.
            // Neither robot drinks. Both check behind them and ease the cans down.
            float closing=Rise34(t,.037f,.534f);
            float bounce=Beat34(t,.73f,.174f,.27f);
            float back=Rise34(t,.556f,.868f);
            float low=Rise34(warn,.417f,1.928f);
            float look=Rise34(quiet,.181f,.632f);
            float trade=Shape34(t,pivot-.075f,pivot+.639f,pivot+1.106f,pivot+1.714f);
            float awake=Beat34(t,then+.48f,.229f,.474f);
            float clink=.47f*bounce+.76f*back;
            toastA.Pose(Mathf.Min(t,.84f)+.28f*low);
            toastB.Pose(Mathf.Min(t,.79f)+.304f*low);
            WinPose(alanB,-4.4f-4.79f*halt+7.24f*trade+7.01f*awake,-24.4f-36.63f*look+35f*trade,5f-9.05f*halt,3.17f-5.01f*halt);
            WinPose(bradB,1.67f-5.21f*halt+6.01f*trade+5.33f*awake,6.51f+42.14f*look-36.4f*trade,-3.04f+7.02f*halt,1.06f-2.37f*halt);
            toastA.Meet(transform,closing,low,clink);
            toastB.Meet(transform,closing,low,clink);

            if (closeToast)
            {
                float u=Rise34(t,-.39f,.762f);
                WinLens(new Vector3(-.557f+.27f*u,1.551f+.026f*u,2.368f+.084f*calm*(.5f-u)),
                    new Vector3(-.013f,1.711f+.027f*u,.249f),29.71f-.61f*calm*bounce,.018f,.57f*bounce);
            }
            else if (warn<.716f)
            {
                float drift=Rise34(quiet,-.141f,1.31f);
                WinLens(new Vector3(.036f-.077f*drift,1.729f,2.873f-.177f*drift),
                    new Vector3(.023f,1.67f+.026f*drift,-.157f),26.21f,.164f+.217f*drift,-.28f);
            }
            else if (t<pivot)
            {
                float u=Rise34(warn,.692f,pivot-winLines[1].start);
                WinLens(new Vector3(-.111f+.222f*u,1.797f-.045f*u,.279f),
                    new Vector3(.081f,1.83f+.021f*u,-.906f),48.32f-4.16f*u,.037f,.46f*u);
            }
            else if (rule<-.148f)
            {
                float u=Rise34(t,pivot,winLines[3].start-.147f);
                WinLens(new Vector3(.611f-.483f*u,1.93f-.176f*u,2.871f),
                    new Vector3(.002f,1.599f+.086f*u,-.178f),26.68f,.137f+.143f*u,.39f-.53f*u);
            }
            else if (t<then+.204f)
            {
                float u=Rise34(rule,-.148f,then-winLines[3].start+.19f);
                WinLens(new Vector3(.208f-.213f*u,1.844f-.08f*u,.213f),
                    new Vector3(.128f,1.963f-.042f*u,-.91f),41.8f-2.86f*u,.042f,-.41f);
            }
            else
            {
                float u=Rise34(t,then+.204f,winLines[3].end+.61f);
                WinLens(new Vector3(.036f-.134f*u,1.653f+.129f*u,2.728f+.494f*u),
                    new Vector3(.007f,1.683f-.057f*u,-.11f),27.12f+.8f*u,.183f,.36f*(1f-u));
            }
        }

        void EndToastWin()
        {
            toastA?.Reset(); toastB?.Reset(); toastA=toastB=null;
        }
    }
}

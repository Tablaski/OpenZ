using UnityEngine;
namespace OpenZ
{
    public sealed partial class ZodStage
    {
        bool VolcanicCockpit(bool leaving)
        {
            if(!BeginEscape()) return false;
            if(!leaving) return true;
            if(!alanB.can || !bradB.canR) return false;
            toastA=new ToastArm(alanB,false); toastB=new ToastArm(bradB,true);
            flightStick.gameObject.SetActive(false);
            if(!toastA.Ready || !toastB.Ready || !BeginDeparture(true)) return false;
            OzL01Film.MagmaWorld(outboundPlanet);
            outboundScreen.gameObject.SetActive(false);
            return true;
        }

        void EndVolcanicCabin()
        {
            if(winId=="C8")
            {
                EndToastWin();
                EndDeparture();
            }
            EndEscape();
        }

        void RideCaldera(float t)
        {
            bool leave=winId=="C8";
            if(leave && t>=11.68f)
            {
                if(escapeCabin.gameObject.activeSelf)
                {
                    escapeCabin.gameObject.SetActive(false);
                    alanB.t.gameObject.SetActive(false);bradB.t.gameObject.SetActive(false);
                }
                outboundScreen.gameObject.SetActive(true);
                TickDeparture(4.876f+(t-11.68f)*1.664f);
                return;
            }

            float calm=OzMotion.Reduced?.14f:1f;
            float drift=calm*(.85f*Mathf.Sin(1.37f*t)+.21f*Mathf.Sin(4.05f*t+.66f));
            float land=leave || OzMotion.Reduced ? 0f:Beat34(t,7.596f,.12f,.29f);
            float light=leave ? 1f-Rise34(t,.11f,5.27f):Shape34(t,2.1f,4.76f,6.51f,8.52f);
            float toAlan=leave?Shape34(t,3.8f,4.73f,9.3f,9.95f):Shape34(t,9.4f,10.38f,13.66f,14.73f);
            float toBrad=leave?Shape34(t,2.98f,4.37f,7.38f,8.41f):Shape34(t,5.96f,7.21f,13.32f,14.34f);
            float joke=leave?Beat34(t,6.86f,.45f,.77f):Beat34(t,14.49f,.65f,.92f);
            float toast=leave?Rise34(t,8.94f,10.1f):0f;
            float launch=leave?0f:Beat34(t,16.11f,.451f,.517f);
            float helm=leave?0f:Shape34(t,4.32f,6.48f,7.68f,8.64f);

            var ang=Quaternion.Euler(-2.87f-2.67f*drift-5.8f*helm,-.87f,2.97f*drift+4.71f*joke);
            flightStick.localRotation=ang;
            flightSwitch.localPosition=AutoKey;
            flightAuto.sharedMaterial=leave?escapeMint:escapeAmber;
            flightPilot.sharedMaterial=leave?escapeFaint:escapeMint;
            flightLamp.sharedMaterial=escapeMint;
            flightGlow.color=Color.Lerp(new Color(.116f,.63f,.83f),new Color(1f,.42f,.152f),light);
            flightGlow.intensity=.241f+light*.193f;
            flightGlass.intensity=.327f+light*(3.46f+.652f*drift);

            WinTake(alanB,"Talk",.22f+.055f*Mathf.Sin(2.183f*t),escapeTalkA);
            WinTake(bradB,"Talk",.286f+.08f*Mathf.Sin(1.693f*t),escapeTalkB);
            WinPose(alanB,6.71f-6.46f*toBrad+7.82f*land-3.18f*joke+drift+4f*toast,
                -4.7f-32.44f*toBrad-27f*toast,3.64f*toBrad-2.36f*joke,1.52f+2.6f*light+5.25f*land);
            WinPose(bradB,1.44f+11.7f*land-6.8f*joke-3.73f*launch+5.53f*toast-drift,
                2.71f+31.86f*toAlan+12.7f*helm+32.83f*toast,-4.22f*toAlan-3.21f*light+5.08f*joke,
                1.02f+7.19f*land-4.9f*joke+3.1f*launch-3.15f*toast);
            for(int i=0;i<pilotLegs.Length;i++)
                pilotLegs[i].Sit(escapeCabin,new Vector3(i<2?.605f:-.6f,0f,0f));

            var at=new Vector3(.316f,1.192f,.441f);
            if(leave)
            {
                float meet=Rise34(t,9.67f,10.61f)*(1-Rise34(t,11f,11.86f));
                float bounce=Beat34(t,10.742f,.132f,.128f)+Beat34(t,11.09f,.183f,.29f);
                float low=1f-Rise34(t,9.46f,10.56f)+.6f*Rise34(t,11.19f,11.72f);
                toastA.Meet(escapeCabin,meet,low,.5f*bounce,true);
                toastB.Meet(escapeCabin,meet,low,.5f*bounce,true);
                aFlight.At(escapeCabin,new Vector3(.739f,1.107f,.269f),-.293f,.134f);
                bFlight.At(escapeCabin,new Vector3(-.96f,1.112f,.351f),-.229f,.08f);
            }
            else
            {
                bFlight.At(escapeCabin,new Vector3(-.952f,1.144f,.347f),-.269f,.067f);
                bLink.At(escapeCabin,flightStick.localPosition+ang*new Vector3(.076f,.313f,.036f),.116f,-.17f);
                aFlight.At(escapeCabin,new Vector3(.738f,1.091f,.319f),-.219f,.107f);
                aLink.At(escapeCabin,at+new Vector3(.02f,.194f,.173f)*toAlan,-.28f-.12f*toAlan,-.243f);
            }

            // Conversational two-shot, then a short push on the toast. The orbit cut is on ignition.
            float glide=Rise34(t,0f,leave?10.11f:15.94f);
            float push=leave?Shape34(t,9.59f,10.42f,10.96f,11.8f):0;
            float pan=.139f*toBrad-.162f*toAlan;
            var eye=new Vector3(.153f-.247f*glide+pan,1.69f-.079f*glide-.014f*land,2.998f-.128f*glide-.56f*push);
            var aim=new Vector3(.006f-.053f*glide+pan*.69f,1.551f+.029f*glide+.038f*push+.019f*drift-.053f*land,.145f+.182f*push);
            float twist=0f;
            if(!leave && !OzMotion.Reduced)
            {
                // Inertial motion belongs to the camera inside the cabin. The
                // comms frame, text and scene camera stay independent of it.
                float entry=Shape34(t,2.994f,3.682f,4.218f,5.291f);
                float buffet=entry*(.78f+.22f*Mathf.Cos(13.45f*t));
                float h=Mathf.Max(0,t-OzL01Film.GateImpact);
                float settle=Mathf.Exp(-6.12f*h)*(1f-Rise34(h,.55f,.81f));
                float bump=Mathf.Sin(31.42f*h)*settle;
                float rattle=Mathf.Sin(68.7f*h)*settle;
                float vx=buffet*(.027f*Mathf.Sin(41.8f*t)+.014f*Mathf.Cos(67.72f*t))+.035f*bump;
                float vy=buffet*(.044f*Mathf.Cos(53.22f*t)+.021f*Mathf.Sin(32.76f*t))-.123f*bump+.021f*rattle;
                eye+=new Vector3(-.2f*vx,-.18f*vy,.014f*bump);
                aim+=new Vector3(vx,vy,0f);
                twist=buffet*(.65f*Mathf.Cos(t*29.2f)+.23f*Mathf.Sin(t*54.1f))+.804f*bump-.31f*rattle;
            }
            WinLens(FlightOrigin+eye,FlightOrigin+aim,31.43f-2.16f*push,.027f,.44f*drift+.57f*land+twist);
        }
    }
}

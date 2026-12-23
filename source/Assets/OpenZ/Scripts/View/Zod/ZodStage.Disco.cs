// OpenZ, GPL-3.0
// RW3. A tiny cassette deck, a very large misunderstanding.
// Everything runs on the line mix clock, including the mechanics and the band.
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        static readonly Vector3 DiscoOrigin=new Vector3(0,0,9);
        Transform discoSet;
        float oldDiscoNear,oldDiscoFar;
        readonly List<UnityEngine.Object> discoOwned=new List<UnityEngine.Object>();

        internal bool BeginDisco()
        {
            if(winLines.Length<2||!cam||!FrontReady)return false;
            WinCast(Vector3.zero,0,DiscoOrigin+new Vector3(.577f,0,.085f),-12,
                DiscoOrigin+new Vector3(-.710f,0,-.071f),12,false);
            PlayAt(alanB,"Idle",.45f,0);
            PlayAt(bradB,"Idle",.54f,0);
            leadDisco=new DiscoBoy(alanB);
            bassDisco=new DiscoBoy(bradB);
            if(!leadDisco.Valid||!bassDisco.Valid)return false;
            leadDisco.ReadFingers();
            oldDiscoNear=cam.nearClipPlane;
            oldDiscoFar=cam.farClipPlane;
            cam.nearClipPlane=.028f;cam.farClipPlane=54f;
            discoSet=DiscoNode(transform,"Let it rip");
            discoSet.localPosition=DiscoOrigin;
            discoSet.gameObject.SetActive(false);
            DiscoField();
            TapeMachine();
            SoundSystem();
            return true;
        }

        void EndDisco()
        {
            leadDisco?.Reset();
            bassDisco?.Reset();
            leadDisco=bassDisco=null;
            if(discoSet)
            {
                discoSet.gameObject.SetActive(false);
                Destroy(discoSet.gameObject);
                if(cam)
                {
                    cam.nearClipPlane=oldDiscoNear;
                    cam.farClipPlane=oldDiscoFar;
                }
            }
            foreach(var obj in discoOwned)
            {
                if(!obj)continue;
                if(obj is Material m)madeMats.Remove(m);
                Destroy(obj);
            }
            discoOwned.Clear();discoSet=null;woofers=midsBank=null;
        }

        internal static bool DiscoOutdoor(float t, float reply) => t >= reply - .083f;

        void TickDisco(float t,int line,float jaw)
        {
            if(!discoSet)return;
            float end=winLines[1].end,reply=winLines[1].start;
            float song=t-end-.95f;
            bool pair=DiscoOutdoor(t,reply);
            if(discoSet.gameObject.activeSelf!=pair)discoSet.gameObject.SetActive(pair);
            if(!pair)
            {
                float q=t-winLines[0].end;
                float speak=Shape34(t,-.21f,.31f,reply-.92f,reply-.38f);
                float close=Shape34(q,-1.80f,-1.21f,-.79f,-.27f);
                float order=Rise34(q,-1f,-.48f);
                float rip=Shape34(q,-.57f,-.29f,-.12f,.25f);
                float u=Mathf.InverseLerp(-.36f,reply-.09f,t);
                float breath=Mathf.Sin(t*2.5f);
                WinArms(2f+1.6f*speak+4*order+1.4f*rip,.3f*breath+4*close-5*order,
                    new Vector3(.490f+.056f*speak-.092f*close-.051f*order,1.374f+.214f*speak+.443f*order+.12f*close+.070f*rip+.041f*speak*breath,
                        .186f+.166f*speak+.12f*close+.159f*order),
                    new Vector3(-.389f-.097f*speak+.106f*close,1.316f+.221f*speak-.051f*speak*breath,.227f+.179f*close));
                rig.drySmile=.09f+.29f*close;
                rig.gazeYaw=7f*breath-2f*close+4f*order;
                rig.gazePitch=2f+.85f*breath+3f*close-5.3f*order+6.6f*rip+.66f*jaw;
                WinLens(new Vector3(.278f-.256f*u,1.877f+.123f*u,2.095f-.332f*u-.136f*order),
                    new Vector3(.041f+.087f*order,1.843f+.069f*u,.098f),35.6f-2.2f*order,-.056f,.58f*order);
                return;
            }
            float press=Rise34(t,end+.373f,end+.53f);
            float thumb=press*(1f-.35f*Rise34(t,end+.63f,end+.72f));
            PlaySystem(song,thumb);
            DiscoAct(t,song,thumb,end);
            if(t<end+.029f)
            {
                float u=Mathf.InverseLerp(reply-.083f,end+.029f,t);
                WinLens(DiscoOrigin+new Vector3(.382f-.44f*u,1.824f-.345f*u,2.852f-.081f*u),
                    DiscoOrigin+new Vector3(-.071f,1.584f-.068f*u,.083f),37.4f-.511f*u,-.15f,-.58f*u);
                return;
            }
            if(dof!=null)
            {
                if(song>.368f)dof.mode.value=UnityEngine.Rendering.Universal.DepthOfFieldMode.Off;
                dof.aperture.value=8.4f;
                dof.focalLength.value=39f;
            }
            float macro=Mathf.InverseLerp(-.95f,.169f,song);
            // Look through the gap between the two lads. Keep the index
            // clear of Brad's cuff and the button's triangle in view.
            var eye=new Vector3(.255f-.051f*macro,1.754f-.043f*macro,1.465f-.035f*macro);
            var at=new Vector3(.114f-.035f*macro,1.278f-.047f*macro,.591f);
            float outTime=song-.20f;
            float flight=Rise34(outTime,-.04f,1.154f);
            float ease=Rise34(outTime,1.076f,5.61f);
            float angle=(outTime-1.10f)*1.61f;
            var wideEye=new Vector3(-2.84f+6.78f*ease,.523f+.52f*ease,10.776f+.56f*ease);
            var wideAt=new Vector3(.178f-.538f*ease,3.614f+.211f*ease,-.041f);
            float bloom=Shape34(outTime,.376f,.725f,.843f,1.38f);
            eye=Vector3.Lerp(eye,wideEye,flight);
            at=Vector3.Lerp(at,wideAt,flight);
            float impact=HitDisco(song,LowBeats,.085f);
            float k=Rise34(outTime,.015f,.37f);
            float roll=-1.52f*(1-flight)+1.85f*bloom+.51f*flight*Mathf.Sin(angle);
            if(!OzMotion.Reduced)
            {
                float quake=k*(.040f*impact+.038f*bloom+.012f*HitDisco(song,SnareBeats,.08f));
                eye+=new Vector3(Mathf.Sin(song*32),Mathf.Cos(song*49),Mathf.Sin(song*18))*quake;
                roll+=quake*2.773f;
            }
            float lens=Mathf.Lerp(35.1f+.47f*macro,55.7f+.535f*ease,flight)+3.6f*bloom-.38f*k*impact;
            // Two bars with the boys, framed by the near edges of the bass
            // cabinets. Cut in and out on the recorded snare transients.
            float answer=Mathf.InverseLerp(2.235f,3.916f,song);
            if(answer>0f && answer<1f)
            {
                var swing=Mathf.SmoothStep(0f,1f,answer);
                var push=OzMotion.Reduced?0f:impact;
                eye=new Vector3(.815f-1.42f*swing,.947f+.21f*answer+.025f*push,3.396f-.341f*answer);
                at=new Vector3(-.117f+.064f*answer,1.374f+.054f*answer,.079f);
                lens=43.25f+1.65f*answer-.77f*push;
                roll=OzMotion.Reduced?0f:1.75f-3.52f*answer;
            }
            WinLens(DiscoOrigin+eye,DiscoOrigin+at,lens,-.038f*(1-flight),roll);
        }
    }
}

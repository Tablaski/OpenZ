// OpenZ, GPL-3.0
using UnityEngine;
namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        void GateCoverage(float t,float yes,float contact)
        {
            string before=camName;
            float since=t-contact;
            float twoShot=End34(0)*.57f;
            if(t<-.082f)
            {
                float u=Glide34(t,-scene.preroll,-.082f);
                BorderLens("departure board",new Vector3(2.551f-.235f*u,3.148f+.095f*u,-.474f-.164f*u),
                    new Vector3(-.122f,3.144f+.019f*u,-.581f),39.56f-.39f*u);
            }
            else if(t<twoShot)
            {
                float u=Glide34(t,-.082f,twoShot);
                BorderLens("passport_desk",new Vector3(-.562f+.049f*u,1.732f+.109f*u,1.243f-.177f*u),
                    new Vector3(-1.111f,1.861f+.05f*u,-.388f),40.76f-3.132f*u);
            }
            else if(t<yes-.179f)
            {
                // Both faces and the full dispatch case. The near pane's
                // vertical channel stays in the breathing room between them.
                float u=Glide34(t,twoShot,yes-.179f);
                var eye=new Vector3(-.113f-.179f*u,1.63f-.08f*u,3.519f-.077f*u);
                BorderLens("luggage",eye,new Vector3(-.135f,1.432f,-.167f),40.267f);
            }
            else if(since<-.428f)
            {
                float u=Glide34(t,yes-.179f,contact-.428f);
                BorderLens("confirmation",new Vector3(-.132f-.245f*u,1.827f+.051f*u,3.269f-.191f*u),
                    new Vector3(.419f-.033f*u,1.945f+.043f*u,-.145f),28.15f-.92f*u);
            }
            else if(since<.686f)
            {
                float u=Rise34(since,-.113f,.441f);
                BorderLens("departed",new Vector3(-.575f,1.822f-.196f*u,-.112f-.102f*u),
                    new Vector3(-.633f,1.174f-.141f*u,-.595f),37.8f-7.18f*u);
            }
            else if(t<End34(2)+.10f)
            {
                // Hold long enough for his tired call, then pick up the departing passenger.
                float u=Glide34(t,contact+.686f,End34(2)+.10f);
                BorderLens("next passenger",new Vector3(-.513f+.015f*u,1.84f,1.066f-.042f*u),
                    new Vector3(-1.111f,1.911f,-.388f),37.3f-1.6f*u);
            }
            else
            {
                // A travelling side view opens the angle to the outbound
                // door. The passenger continues walking through the aperture.
                float u=Glide34(since,.686f,scene.length+scene.tail-contact);
                float settle=Rise34(u,.58f,1f);
                float x=4.202f+.84f*Mathf.Sin(Mathf.PI*u)-2.625f*settle;
                float z=2.633f-1.659f*Rise34(u,.08f,.743f);
                var eye=new Vector3(x,1.41f+.381f*u,z);
                var target=ez.Root.localPosition+new Vector3(.108f,1.324f+.31f*settle,.198f+.362f*u);
                // The destination over the airlock and his travelling boots
                // remain visible together, even as the lens falls behind.
                target.z=Mathf.Min(target.z,4.994f);
                float distance=Vector3.Distance(eye,target);
                float height=3.31f+.91f*Rise34(u,.45f,.86f);
                float fov=2f*Mathf.Atan(height/(2f*distance))*Mathf.Rad2Deg;
                BorderLens("board flight",eye,target,fov);
                if(dof!=null)
                {
                    dof.gaussianStart.value=distance+1.66f;
                    dof.gaussianEnd.value=distance+3.98f;
                }
            }
#if UNITY_EDITOR
            if(before!=camName)
            {
                Vector3 V(Vector3 p)=>cam.WorldToViewportPoint(p);
                Debug.Log($"[Blue04] {camName} voice={t:F3} general={V(ez.Rig.Head.position):F3} clerk={V(ClerkEyes):F3} bag={V(caseGrip.TransformPoint(Vector3.down*.399f)):F3} palm={V(ez.Rig.HandPoint(true)):F3}");
            }
#endif
        }
    }
}

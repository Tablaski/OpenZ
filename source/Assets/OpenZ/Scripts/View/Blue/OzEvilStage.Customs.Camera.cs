using OpenZ.View;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        static float DeskEase(float from,float to,float t)
            => Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(from,to,t));

        void BorderLens(string name,Vector3 eye,Vector3 target,float fov)
        {
            camName = name;
            cam.transform.localPosition = eye;
            cam.transform.localRotation = Quaternion.LookRotation(target-eye,Vector3.up);
            cam.fieldOfView = fov;
            if (dof != null)
            {
                var focus = Vector3.Distance(eye,target);
                bool desk = name=="passport_desk" || name=="occupation" || name=="next";
                dof.gaussianStart.value = focus+(desk?1.26f:.65f);
                dof.gaussianEnd.value = focus+3.45f;
            }
        }

        void DeskCoverage(float t)
        {
            if (t < 1.99f)
            {
                // Start behind the last traveller, glide over their shoulders, curl out past the
                // corporal to reveal the suitcase, and let the movement settle at the window.
                float s = Mathf.InverseLerp(-1.30f,2.01f,t);
                float u = Mathf.Lerp(s, s*s*(3f-2f*s),.49f);
                float arc = DeskEase(.19f,.99f,u);
                var eye = new Vector3(9.43f-8.98f*u, 2.02f+.62f*Mathf.Sin(Mathf.PI*u)-.28f*u,
                    -.13f+4.98f*arc);
                var aim = new Vector3(Mathf.Lerp(1.59f,-.045f,DeskEase(0f,.84f,u)),
                    1.47f-.18f*u,-.15f-.03f*u);
                BorderLens("arrivals_queue",eye,aim,43f-6f*arc);
                if (dof!=null)
                {
                    dof.gaussianStart.value=11f;
                    dof.gaussianEnd.value=18f;
                }
            }
            else if (t < 4.26f)
            {
                float k = DeskEase(1.2f,4.7f,t);
                BorderLens("passport_desk",new Vector3(-.565f,1.777f,1.31f-.20f*k),
                    new Vector3(-1.12f,1.871f,-.34f),38f);
            }
            else if (t < 6.01f)
            {
                float k = DeskEase(4.02f,6.22f,t);
                BorderLens("ez_med",new Vector3(-.25f,1.69f+.10f*k,3.38f-.24f*k),
                    new Vector3(.33f,1.88f,-.05f),24.8f);
            }
            else if (t<7.83f)
                BorderLens("occupation",new Vector3(-.565f,1.901f,1.15f),
                    new Vector3(-1.115f,1.928f,-.35f),32.2f);
            else if (t<10.99f)
            {
                float k=DeskEase(7.72f,10.32f,t);
                BorderLens("glass",new Vector3(-.2f,1.88f,3.98f-.72f*k),
                    new Vector3(-.31f-.101f*k,1.915f-.052f*k,-.20f),28.3f-4.1f*k);
            }
            else if (t<12.30f)
            {
                // Establish the hand first. Ease closer as it leaves the impression.
                float push=DeskEase(11.47f,11.88f,t);
                BorderLens("stamp",new Vector3(-.575f,1.836f-.132f*push,-.126f-.037f*push),
                    new Vector3(-.633f,1.185f-.092f*push,-.595f),37.8f-3.6f*push);
            }
            else if (t<12.88f)
                BorderLens("corporal",new Vector3(.78f,1.18f,2.60f),
                    new Vector3(1.40f,1.014f,.33f),22.2f);
            else
                BorderLens("next",new Vector3(-.535f,1.8f,1.066f),
                    new Vector3(-1.115f,1.951f,-.351f),30.6f);
        }

        internal void CustomsPose(float t, float dt, float talk)
        {
            if (!passportDesk || !Live) return;
            clock = t + 1.31f;
            if (dt <= 0f && lastAt >= 0f) return;
            DeskCoverage(t);
            if (t < OzPassport01.Ending)
            {
                ezChestGoal = 4.8f * DeskEase(3.92f,4.68f,t) - 1.5f;
                ezLeanGoal = 1.7f - 3.8f * DeskEase(4.12f,4.73f,t);
                ezShoulderGoal = 2.8f * DeskEase(3.80f,4.45f,t);
                skLook = t < 3.95f ? SkLook.Cam : SkLook.Ez;
                skMood = t < 3.98f ? SkMood.Neutral : t < 5.42f ? SkMood.Worried : SkMood.Suspicious;
                skYawGoal = t < 3.95f ? -56f : -86f;
                skTiltGoal = t < 4.09f ? 3f : -9.5f;
                skLeanGoal = 5f * DeskEase(4.30f,5.2f,t);
            }
            else
            {
                float advance = DeskEase(8f,9.12f,t) * (1f - DeskEase(10.98f,11.80f,t));
                ezYawGoal = -49f - advance*22f;
                ezLeanGoal = 21f * advance;
                ezBackGoal = -.048f * advance;
                ezCrouchGoal = .065f * advance;
                ezBowGoal = 4f * advance;
                ezChestGoal = .8f - 2f*advance;
                ezShoulderGoal = 1.5f;
                skMood = t<11.5f ? SkMood.Suspicious : SkMood.Neutral;
                skYawGoal = t<10.88f ? -86f : -44f;
                skLook = t<10.88f ? SkLook.Ez : SkLook.Cam;
                skTiltGoal = t<10.88f ? -8f : 0f;
            }
            clerkStamp = Mathf.InverseLerp(11.12f,11.98f,t);
            if (!stamped && t>=11.55f)
            {
                stamped = true;
                seal.SetActive(true);
                Sfx("OpenZ/Audio/Sfx/sd_ui_stamp",-1.0f,.91f,"passport_stamp");
            }
            OzPassportClerk.Pose(officer,clock,talk,clerkStamp);
            // He leaves his eyes on the document for the greeting, then glances up halfway through the question.
            float glance = DeskEase(2.07f,2.78f,t) * (1f - DeskEase(7.22f,8.46f,t));
            float next = DeskEase(12.88f,13.4f,t) * (1f - DeskEase(13.78f,14.58f,t));
            if (clerkHead) clerkHead.localRotation *= Quaternion.Euler(-8.5f+11f*glance+6f*next,7f*glance-12f*next,0);
            TickEvilZod(dt);
            TickSidekick(dt);
            float nod = DeskEase(12.31f,12.56f,t)*(1f-DeskEase(12.61f,12.87f,t));
            if (nod>0) sk.Rig.Head.rotation = Quaternion.AngleAxis(16f*nod,sk.Rig.Right)*sk.Rig.Head.rotation;
            caseGrip.position = ez.Rig.HandPoint(true);
            caseGrip.localRotation = Quaternion.Euler(.9f*Mathf.Sin(2.8f*clock),-13f,2f*Mathf.Sin(2.2f*clock));
            if (dt > 0f) for (int i=0;i<queue.Length;i++)
            {
                var anim=queue[i];
                anim.speed = .56f+.083f*i;
                anim.Update(dt);
                anim.speed = 0f;
            }
            if (Time.unscaledTime > nextCamScan)
            {
                nextCamScan = Time.unscaledTime + 2f;
                ExcludeFromOtherCameras();
            }
            lastAt = clock;
        }
    }
}

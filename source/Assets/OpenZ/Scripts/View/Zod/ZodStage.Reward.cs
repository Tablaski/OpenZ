// OpenZ (GPL-3.0). RW1, a very short holiday.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        float winTalkLen, winCrossLen;
        static readonly Vector3 GeneralRewardMark = new Vector3(-.968f, 0f,-.073f);
        bool BeginRewardWin()
        {
            if (winLines.Length < 3) return false;
            WinCast(GeneralRewardMark,-2.16f,new Vector3(1.627f,0,.126f),-12f,
                new Vector3(.579f,0,.081f),14f,false);
            winTalkLen = ClipLen(alanB,"Talk");
            winCrossLen = ClipLen(bradB,"ArmsCrossed");
            if (winTalkLen <= 0f || winCrossLen <= 0f) return false;
            if (dof != null) { dof.focalLength.Override(67f); dof.aperture.Override(3.92f); }
            return true;
        }

        static void WinTake(Boy b,string clip,float seconds,float length)
        {
            var a=b.anim;
            a.Play(clip,0,Mathf.Clamp(seconds / length,0f,.991f));
            a.Update(0f);
        }

        void WinPose(Boy b, float nod, float yaw, float roll, float bow)
        {
            Vector3 face=transform.TransformDirection(b.face);
            Vector3 across=Vector3.Cross(transform.up,face).normalized;
            if (b.spine) b.spine.rotation=Quaternion.AngleAxis(bow,across)*b.spine.rotation;
            b.head.rotation=Quaternion.AngleAxis(yaw,transform.up)
                * Quaternion.AngleAxis(nod,across)*Quaternion.AngleAxis(roll,face)*b.head.rotation;
        }

        void WinArms(float lean,float twist,Vector3 r,Vector3 l)
        {
            var z=winBody;
            z.ResetToRest();
            z.Spine.rotation=Quaternion.AngleAxis(lean,model.right)*z.Spine.rotation;
            z.Spine2.rotation=Quaternion.AngleAxis(twist,model.up)*z.Spine2.rotation;
            z.IkArm(true, FieldReach(z,true,r), Vector3.down + model.right*.72f-model.forward*.32f);
            z.IkArm(false,FieldReach(z,false,l), Vector3.down - model.right*.88f-model.forward*.37f);
        }

        void WinLens(Vector3 eye, Vector3 target, float fov, float focusShift, float roll)
        {
            if (!cam || !cam.enabled) return;
            Quaternion look=Quaternion.LookRotation(target-eye,Vector3.up);
            cam.transform.SetLocalPositionAndRotation(eye,look*Quaternion.AngleAxis(OzMotion.Reduced ? 0f : roll,Vector3.forward));
            cam.fieldOfView=fov;
            if (dof!=null) dof.focusDistance.value=Vector3.Distance(eye,target)+focusShift;
        }

        void TickRewardWin(float t)
        {
            var greeting=winLines[0];
            float offer=greeting.end-greeting.start;
            float open=t-greeting.start;
            float ask=t-winLines[1].start;
            var punch=winLines[2];
            float back=t-punch.start, after=t-punch.end;
            // The late accusation and the command are separate beats in this take.
            const float cutOff=1.57f, move=2.734f;
            float calm=OzMotion.Reduced ? .16f : 1f;
            float pride=Shape34(open,-.69f,.204f,offer-.43f,offer+.37f);
            float week=Beat34(open,offer-.47f,.5f,.69f);
            float snap=Beat34(back,cutOff+.115f,.192f,.454f);
            float movePunch=Beat34(back,move+.131f,.239f,.469f);
            float command=Rise34(back,move-.166f,move+.15f)*(1f-Rise34(after,.02f,.65f));
            float favor=Shape34(open,offer*.46f,offer*.71f,offer-.24f,offer+.31f);
            float breath=Mathf.Sin(t*2.15f);
            // Let him start the command, then cut to both boys flinching.
            float order=back-move;
            bool flinch=order>=.134f;
            bool reaction=(ask>=-.25f && back<-.132f)||flinch;
            // The wider reverse must be clean right from its first frame.
            // Keep the off-camera shoulder off the edge of Brad's helmet.
            model.localPosition=reaction ? GeneralRewardMark - Vector3.right*.685f : GeneralRewardMark;
            // The matching wide on Zod starts at the opposite edge of the set.
            // Shift Brad only while he is out of shot. Restore his seat before his cut.
            bradB.t.localPosition = bradB.basePos + (reaction ? Vector3.zero : Vector3.right * .39f);
            // Shift the key to the listener as his closeup starts. The
            // crossed-arms reaction keeps the cooler reflected light.
            var lamp=reaction ? new Vector3(2.184f,2.369f,1.876f):new Vector3(.84f,2.38f,2.62f);
            var toward=reaction ? new Vector3(1.578f,1.64f,.031f):new Vector3(-.25f,1.81f,0f);
            key.transform.SetLocalPositionAndRotation(lamp,Quaternion.LookRotation(toward-lamp));
            key.intensity=reaction?8.21f:13.95f;
            fill.intensity=reaction?3.22f:5.85f;
            rig.drySmile=1.24f*pride+.192f*week;
            rig.extraMouth=Mathf.Max(.089f*pride,rig.extraMouth);
            rig.gazeYaw=-6.1f+2.7f*pride+1.6f*breath +4.1f*snap;
            rig.gazePitch=-1.82f*pride+5.51f*week+4.4f*snap+2.1f*movePunch+.8f*breath;
            Vector3 right=Vector3.Lerp(new Vector3(.438f,1.27f,.221f),new Vector3(.421f,1.478f,.279f),favor);
            right=Vector3.Lerp(right,new Vector3(.35f,1.48f,.503f),command);
            Vector3 left=Vector3.Lerp(new Vector3(-.406f,1.39f,.185f),new Vector3(-.51f,1.521f,.416f),snap);
            WinArms(1.08f-1.6f*pride+4.46f*snap+4.21f*command+2.02f*movePunch+breath*.36f,
                -2.6f*pride-2.6f*command,right,left);

            if (flinch)
            {
                float beat=order-.134f;
                float kickA=Beat34(beat,.123f,.127f,.205f);
                float kickB=Beat34(beat,.204f,.142f,.249f);
                float stand=Rise34(beat,.216f,.487f);
                float settleA=Beat34(beat,.393f,.121f,.227f);
                float settleB=Beat34(beat,.498f,.145f,.24f);
                float glance=Shape34(beat,.43f,.645f,.81f,1.02f);
                float obey=Rise34(beat,.859f,1.213f);
                WinTake(alanB,"Talk",.767f+Mathf.Min(.914f,beat)*.477f,winTalkLen);
                WinTake(bradB,"ArmsCrossed",.56f+Mathf.Min(.879f,beat)*.417f,winCrossLen);
                alanB.t.localPosition=alanB.basePos+new Vector3(.051f*kickA,.104f*kickA-.039f*settleA,-.080f*kickA-.119f*obey);
                bradB.t.localPosition=bradB.basePos+new Vector3(-.029f*kickB,.066f*kickB-.024f*settleB,-.042f*kickB-.108f*obey);
                WinPose(alanB,-1.7f-14.2f*kickA+7.61f*settleA+4.4f*obey,
                    -3.4f-29.1f*glance+13.8f*obey,-4.3f-7.9f*kickA+2.7f*stand,2.1f-10.54f*kickA+2.17f*settleA);
                WinPose(bradB,-2.61f-10.2f*kickB+7.53f*settleB+4.31f*obey,
                    -3.1f+21.41f*glance-12.61f*obey,1.61f+5.23f*kickB-2.23f*stand,1.6f-6.84f*kickB+2.5f*settleB);
                AlanMouth01=.63f*kickA+.18f*glance;
                BradMouth01=.41f*kickB;
                float jolt=calm*(kickA-.63f*settleA);
                WinLens(new Vector3(1.038f-.101f*obey,1.728f+.043f*jolt,2.943f-.083f*stand),
                    new Vector3(1.049f,1.638f+.018f*jolt,.104f),32.18f-.31f*jolt,.059f,.86f*jolt);
            }
            else if (ask<-.25f)
            {
                float u=Rise34(open,-.52f,offer-.17f);
                float settle=(u-.5f)*calm;
                Vector3 mark=GeneralRewardMark;
                WinLens(mark+new Vector3(.318f-.195f*settle,1.998f+.069f*settle,1.215f-.071f*settle),
                    mark+new Vector3(.071f+.016f*settle,2.001f+.004f*breath,.117f),
                    36.2f-2.64f*settle,.032f,.67f*settle);
            }
            else if (back<-.132f)
            {
                // Both boys perk up. Alan leans into the reply and Brad turns
                // to him a beat later without uncrossing his arms.
                float start=ask+.25f;
                float age=Rise34(start,.027f,1.11f);
                WinTake(alanB,"Talk",.767f+start*.83f,winTalkLen);
                WinTake(bradB,"ArmsCrossed",.25f+start*.65f,winCrossLen);
                float hope=Beat34(ask,.486f,.5f,.683f);
                float check=Rise34(ask,-.14f,.355f)*(1f-Rise34(ask,.78f,1.289f));
                WinPose(alanB,-5f-3f*hope,4.6f-4f*hope,4.25f+7.82f*hope,2.1f+3.61f*hope);
                WinPose(bradB,-3.92f+5.1f*check,28.09f*check-7.9f,-2.62f-4.1f*check,.48f+.97f*hope);
                float u=calm*(age-.5f);
                WinLens(new Vector3(1.111f-.163f*u,1.713f-.049f*u,2.846f-.163f*u),
                    new Vector3(1.098f+.077f*u,1.486f+.014f*u,.139f),35.904f,.078f,-.81f*u);
            }
            else
            {
                // Let the dry answer land in a wider frame, then push once
                // as the last syllables change from a gift into an order.
                float hit=Rise34(back,move-.135f,move+.157f)*calm;
                float u=Rise34(back,-.13f,move-.1f);
                float settle=Beat34(back,move+.184f,.102f,.254f)*calm;
                Vector3 mark=GeneralRewardMark;
                WinLens(mark+new Vector3(-.139f+.165f*u,1.694f+.092f*u,1.988f-.546f*hit),
                    mark+new Vector3(.028f+.014f*u,1.739f+.231f*hit+.009f*settle,.17f),
                    38.3f-2.16f*u-3.89f*hit-.63f*settle,.02f,.88f*settle-.52f*(1f-hit));
            }
        }
        void EndRewardWin() {}
    }
}

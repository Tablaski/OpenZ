// OpenZ (GPL-3.0). Foot placement for the standing BS-01 Grunt only.
using UnityEngine;
using Q = UnityEngine.Quaternion;
using V = UnityEngine.Vector3;

namespace OpenZ
{
    public partial class RobotLegIK
    {
        // A Mixamo toe pivot sits inside the boot, above the sole. Matching
        // just its height leaves twist unconstrained. Cache the original
        // imported upright boot frame, never a particular frame of a clip.
        struct Boot89
        {
            public Transform upper, lower, foot, toe;
            public Q upBind, legBind, footBind, toeBind;
            public V upAxis, legAxis;
            public float sole, heading;
        }

        Boot89 bootL89, bootR89;
        int valid89, solve89 = -1;

        bool BindBoot89(int side, Transform[] bones, Matrix4x4[] poses, Matrix4x4 root, out Boot89 boot)
        {
            boot = default;
            var thigh = side == 0 ? hipL : hipR;
            var shin = anim.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            var f = anim.GetBoneTransform(side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            var t = anim.GetBoneTransform(side == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (!thigh || !shin || !f || !t || shin.parent != thigh || f.parent != shin || t.parent != f) return false;
            Matrix4x4 Frame(Transform node)
            {
                int i = System.Array.IndexOf(bones, node);
                return (uint)i < poses.Length ? root * poses[i].inverse : Matrix4x4.zero;
            }
            var A = Frame(thigh); var B = Frame(shin); var F = Frame(f); var T = Frame(t);
            V a = A.GetColumn(3), b = B.GetColumn(3), p = F.GetColumn(3), q = T.GetColumn(3);
            // Reject unknown skeletons, mirrored transforms and a missing bind.
            if (!(A.determinant>0 && B.determinant>0 && F.determinant>0 && T.determinant>0 &&
                  p.y>.245f && p.y<.39f && q.y>-.025f && q.y<.125f && p.z-q.z>.13f &&
                  a.y>b.y+.22f && b.y>p.y+.22f && p.x*(side==0 ? 1f : -1f)>.12f)) return false;
            boot = new Boot89
            {
                upper=thigh, lower=shin, foot=f, toe=t, sole=p.y,
                upBind=A.rotation, legBind=B.rotation, footBind=F.rotation, toeBind=T.rotation,
                upAxis=(b-a).normalized, legAxis=(p-b).normalized
            };
            return true;
        }

        bool Bind89()
        {
            valid89 = -1;
            var skin = view.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !skin.sharedMesh) return false;
            var poses = skin.sharedMesh.bindposes;
            var bones = skin.bones;
            var root = view.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            if (!BindBoot89(0,bones,poses,root,out bootL89) || !BindBoot89(1,bones,poses,root,out bootR89)) return false;
            valid89 = 1;
            return true;
        }

        static bool Stand89(AnimatorStateInfo s) => IsGaitState(s) || s.IsName("idle") || s.IsName("shooting");

        bool GruntStride89()
        {
            if (!game || !StanceLock || !ToeFloor || !view || view.Obj == null || view.Obj.Type != "grunt" ||
                view.Obj.IsHero || view.Dying || view.Obj.Destroyed || view.AnticPosesLegs ||
                !Stand89(anim.GetCurrentAnimatorStateInfo(0)) ||
                (anim.IsInTransition(0) && !Stand89(anim.GetNextAnimatorStateInfo(0)))) return false;
            return valid89 > 0 || valid89 == 0 && Bind89();
        }

        // Applied to the clip goal before the existing stance lock. Keep
        // longitudinal contact, timing and height. Limit the inward component.
        static void Outside89(ref V p, V center, V axis, float span)
        {
            float lateral = V.Dot(p-center,axis);
            if (lateral < span) p += (span-lateral)*axis;
        }

        void SafeBoot89(ref Boot89 boot, int side, V up, V actorForward, V left, float scale, bool smooth)
        {
            var a=boot.upper; var b=boot.lower; var f=boot.foot; var t=boot.toe;
            if (!a || !b || !f || !t) return;
            V start=a.position, mid=b.position, end=f.position;
            Q qa=a.rotation, qb=b.rotation, qf=f.rotation;
            float sign=side==0 ? 1f : -1f;
            V outwards=left*sign;
            var body=view.transform.rotation;
            // Yaw comes from the actual boot orientation, not a nearly
            // vertical ankle-to-toe vector. Smooth only in actor space.
            V front=qf*Q.Inverse(boot.footBind)*V.back;
            float yaw=Mathf.Clamp(Mathf.Atan2(V.Dot(front,outwards),Mathf.Max(.22f,V.Dot(front,actorForward)))*Mathf.Rad2Deg,-4f,23f);
            boot.heading=smooth ? Mathf.MoveTowards(boot.heading,yaw,215f*Time.deltaTime) : yaw;
            Q facing=Q.AngleAxis(-sign*boot.heading,up)*body;
            V dir=facing*V.back, across=facing*V.right;
            float h=StepY(end.x,end.z);
            float clearance=Mathf.Max(0f,(end.y-h)/scale-boot.sole);
            float slopeWeight=1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(clearance/.13f));
            V normal=up;
            if (slopeWeight>.001f)
            {
                // Three samples only while the boot is down. Ignore a
                // drop into water beside a bridge or the lip of a platform.
                float Height(V v,float width)
                {
                    float y=StepY(end.x+v.x*width*scale,end.z+v.z*width*scale);
                    float slope=(y-h)/(width*scale);
                    if (view.EntryDeck.Active) return Mathf.Clamp(slope, -.45f, .45f);
                    return Mathf.Abs(slope)>.50f ? 0f : Mathf.Clamp(slope,-.27f,.27f);
                }
                float longitudinal=(Height(dir,.335f)+Height(dir,-.185f))*.5f;
                float lateral=Height(across,.165f*sign);
                normal=(up-slopeWeight*(longitudinal*dir+lateral*across)).normalized;
            }
            // Let the foot rock in free swing, constrained by real available
            // space at the front and back edges of the original BS-01 boot.
            float pitch=Mathf.Asin(Mathf.Clamp(V.Dot(front,normal),-1f,1f))*Mathf.Rad2Deg;
            float lean=Mathf.Clamp(pitch,-Mathf.Min(17f,clearance*117f),Mathf.Min(24f,clearance*211f));
            Q pose=Q.FromToRotation(up,normal)*facing*Q.AngleAxis(lean,V.right);

            // Measure the unchanged bind chain before raising the target.
            // Recomputing r against the new target would shorten the shin,
            // so the pin check would roll back every supported ankle.
            float l=(mid-start).magnitude, r=(end-mid).magnitude;
            if (view.EntryDeck.Active)
                end.y += EntryBoot(end, pose, scale, boot.sole, .38f, .165f);
            else if(game.level=="L02" && clearance<.2f)
                end.y+=SoleSupport91(end,h,pose,scale,side,boot.sole,game.UnitContactSurface());
            V ray=end-start;
            float d=ray.magnitude;
            if (d<.01f || l<.01f || r<.01f) return;
            ray/=d;
            // Keep the horizontal IK pin and the supported ankle height.
            // Reconstruct the bend plane without the humanoid twist that
            // otherwise folds the shin backwards when the leg straightens.
            V pole=V.ProjectOnPlane(actorForward+outwards*.11f,ray);
            if (pole.sqrMagnitude<.02f || V.Dot(ray,up)>-.23f) return;
            float k=(l*l-r*r+d*d)/(2f*d);
            V thigh=ray*k+pole.normalized*Mathf.Sqrt(Mathf.Max(0f,l*l-k*k));
            a.rotation=Q.FromToRotation(body*boot.upAxis,thigh)*body*boot.upBind;
            b.rotation=Q.FromToRotation(body*boot.legAxis,ray*d-thigh)*body*boot.legBind;
            if ((f.position-end).sqrMagnitude>.000001f*scale*scale)
            {
                a.rotation=qa; b.rotation=qb; f.rotation=qf;
                return;
            }

            f.rotation=pose*boot.footBind;
            t.rotation=pose*boot.toeBind;
        }

        // Bank support from the two actual asymmetric BS01 boots.
        // Limiting only the toe leaves the inside edge under a ridge.
        // Lift the ankle by the missing clearance, never the character.
        static float SoleSupport91(V ankle,float centerHeight,Q pose,float scale,int side,float sole,TrackSurface terrain)
        {
            if(terrain==null || !terrain.RenderHeights || !terrain.RenderY(ankle.x,ankle.z,out float mid)
               || Mathf.Abs(centerHeight-mid)>.006f) return 0f;
            V right=pose*V.right*((side==0 ? 1f : -1f)*scale);
            V ahead=pose*V.back*scale;
            V origin=ankle-pose*V.up*(sole*scale);
            if(side!=0) origin-=.023f*right;
            float max=0f;
            void Touch(float x,float z,float tread)
            {
                V pt=origin+right*x+ahead*z;
                if(!terrain.RenderY(pt.x,pt.z,out float y) || Mathf.Abs(y-mid)>.24f*scale) return;
                max=Mathf.Max(max,y-(pt.y+tread*scale));
            }
            Touch(0,0,0);
            Touch(-.118f,-.149f,.004f); Touch(.169f,-.15f,.003f);
            Touch(-.129f,.105f,.003f);  Touch(.223f,.105f,.003f);
            Touch(-.119f,.354f,.003f);  Touch(.209f,.354f,.003f);
            Touch(.045f,.387f,.001f);   Touch(.045f,-.20f,.003f);
            return Mathf.Min(max,.16f*scale);
        }

        void PlantGrunt89()
        {
            if (valid89!=1 || solve89!=Time.frameCount || !view || view.Dying || posedOn) return;
            var rt=view.transform;
            float scale=Mathf.Max(.1f,rt.lossyScale.y);
            var front=-rt.forward; var left=rt.right;
            bool smooth=!newStride89;
            SafeBoot89(ref bootL89,0,V.up,front,left,scale,smooth);
            SafeBoot89(ref bootR89,1,V.up,front,left,scale,smooth);
        }
        bool newStride89;
    }
}


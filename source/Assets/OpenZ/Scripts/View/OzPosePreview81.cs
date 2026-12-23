using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using OzPoseStudy;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;

namespace OpenZ
{
    // The V2 sampler works on the existing skeleton, after terrain IK.
    public partial class RobotLegIK
    {
        internal OzPosePreview81 poseLab81;
    }

    [DefaultExecutionOrder(74),DisallowMultipleComponent]
    internal sealed class OzPosePreview81 : MonoBehaviour
    {
        internal static bool Trial => false;
        internal static bool Inspect => false;
        internal static bool Apply => Trial || (!Inspect && OzRobotStyle.Active);
        bool terrainGrunt;
        static readonly Dictionary<string,TrackBank> cache=new Dictionary<string,TrackBank>();
        static readonly int Idle=Animator.StringToHash("idle"),Shoot=Animator.StringToHash("shooting");
        static readonly int Blast=Animator.StringToHash("blast_airborne");
        static string Approved(string actor) {
            switch(actor) {
                case "Grunt":return "07c456742f5be944b362d52d80067b415e45c193bda9d9934a7ef1b57b2ec97f";
                case "Psycho":return "b249ccfd1bf6387620ec1edeb1f85f639d5d830837560ad1f4879d16eb3fcea9";
                case "Tough":return "bf6aaed763a7262e5def55fc9be80d7662e76de899afbfd36bc6c3e5299715a0";
                case "Electrobot":return "8946e861dd0a17ac8f4ca48e25fae1ffccdbe02460657f51b3c377b352b608d9";
                case "Sniper":return "f65d784a9b55bcc36a68bdf66229495099937e10d784c226461a76bf6be7915c";
                case "Pyro":return "4b2908bc282837b1b8107ffa2f02b8203064ad99303becf5eba7132170e223dc";
                case "Laser":return "fa2aa27422e8df17ccf0b9140db8528787b4aa13fa065f9d1a82edb6b8fd48ac";
                default: return null;
            }
        }
        static TrackBank Resolve(string actor) {
            if(cache.TryGetValue(actor,out var found))return found;
            var expected=Approved(actor);
            if(expected==null)return null;
            try {
                var data=Resources.Load<TextAsset>("OpenZ/RobotV2/Legs/"+actor);
                var buf=data?data.bytes:null;
                if(buf==null || buf.Length>1048576)throw new IOException("missing or oversized pose bank");
                using(var sha=SHA256.Create()){
                    string digest=BitConverter.ToString(sha.ComputeHash(buf)).Replace("-","");
                    if(!string.Equals(digest,expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("wrong revision");
                }
                found=new TrackBank(buf,actor,Animator.StringToHash);
                cache.Add(actor,found);return found;
            }catch(Exception e){cache[actor]=null;Debug.LogError("[OpenZ] Robot poses "+actor+" "+e.Message);return null;}
        }

        internal static void Detach(Animator a) {
            if(!a || !a.TryGetComponent<OzPosePreview81>(out var c))return;
            c.valid=false; c.enabled=false;
            if(a.TryGetComponent<RobotLegIK>(out var ik) && ik.poseLab81==c)ik.poseLab81=null;
        }
        internal static void Attach(UnitView u,Animator a,SkinnedMeshRenderer s,string type) {
            if(Apply==Inspect||!a)return;                                                                   
            var c=a.GetComponent<OzPosePreview81>();
            if(c){ c.enabled=false;c.valid=false; }
            if(!u||!s||u.Obj==null||u.Obj.IsHero||!s.rootBone||string.IsNullOrEmpty(type))return;
            string actor=char.ToUpperInvariant(type[0])+type.Substring(1);
            TrackBank info=Resolve(actor);
            if(info==null)return;
            if(!c)c=a.gameObject.AddComponent<OzPosePreview81>();
            // The live Grunt already has a measured sole and knee solver. Use
            // the new pose curves for its falls without replacing foot contact.
            c.terrainGrunt=actor=="Grunt" && !Trial && !Inspect;
            c.Setup(u,a,s,info);
        }

        UnitView view; Animator anim; TrackBank bank; RobotLegIK solver;
        internal SkinnedMeshRenderer Skin {get; private set;}
        internal readonly Transform[] Leg=new Transform[8];
        readonly Q[] left=new Q[8],right=new Q[8],pose=new Q[8],previous=new Q[8];
        V[] reference;
        // Switching to V1 must also work during a paused or culled pose.
        // previous[] already contains the last rotations applied by this layer.
        readonly Q[] priorRotation=new Q[8];
        readonly V[] priorLocal=new V[8],writtenLocal=new V[8];
        bool painted;
        void RestoreLegs(){
            if(!painted)return;
            painted=false;
            // Do not mix an old leg with a fresh animator or ragdoll pose.
            for(int i=0;i<8;i++){
                var node=Leg[i];
                if(!node || Mathf.Abs(Q.Dot(node.localRotation,previous[i]))<.999999f ||
                   (node.localPosition-writtenLocal[i]).sqrMagnitude>1e-10f)return;
            }
            for(int i=0;i<8;i++)
                Leg[i].SetLocalPositionAndRotation(priorLocal[i],priorRotation[i]);
        }
        readonly V[] shaft=new V[2], oldPole=new V[2];
        Transform hips;
        int sampled=-1, lastApply=-10, goals=-1;
        float wt;
        TrackBank.Track current,next;
        AnimatorStateInfo s0,s1;
        bool valid,transition,lag;
        internal bool ReferenceOnly;
        internal bool ForcePlayback;                                                                 
        internal int FkFrames, FootGoals, HingeFrames, Guarded, Dropped, LastState;
        internal float AnchorError, Step;
        internal bool Ready=>valid;
        void Setup(UnitView u,Animator a,SkinnedMeshRenderer s,TrackBank info){
            valid=false;enabled=false;
            var all=s.bones;var root=s.rootBone;
            if(!root || root.name!="mixamorigHips")return;
            for(int j=0;j<8;j++){
                Transform m=null;
                for(int i=0;i<all.Length;i++)if(all[i] && all[i].name==info.RigNames[j]){m=all[i];break;}
                if(!m || m.parent!=((j&3)==0?root:Leg[j-1]))return;
                float norm=m.localPosition.magnitude;
                if(norm<.00001f || Math.Abs(norm/info.ChildRest[j].magnitude-1f)>.18f)return;
                Leg[j]=m;
            }
            anim=a;view=u;Skin=s;hips=root;bank=info; reference=info.ChildRest;
            solver=anim.GetComponent<RobotLegIK>(); if(solver)solver.poseLab81=this;
            goals=sampled=-1; lastApply=-10;painted=lag=false;transition=ForcePlayback=ReferenceOnly=false;
            FkFrames=FootGoals=HingeFrames=Guarded=Dropped=LastState=0;AnchorError=Step=RawBoot=ToeError=0;
            valid=true; enabled=true;
        }
        static readonly int ReadyHeavy=Animator.StringToHash("bazooka_idle"),
            DrawHeavy=Animator.StringToHash("tough_prepare"), FocusHeavy=Animator.StringToHash("tough_aim"),
            ActionHeavy=Animator.StringToHash("bazooka_fire"), ReadyPsycho=Animator.StringToHash("psycho_aim"),
            ActionPsycho=Animator.StringToHash("psycho_fire"),Raise=Animator.StringToHash("aim_up"),
            Ladder=Animator.StringToHash("climb_ladder");

        // A few controllers use bespoke names for standing upper-body states.
        // Match their planted leg track even during blends, retaining the native
        // arm pose, face, spine and animation clock.
        TrackBank.Track LegTrack(int hash){
            bank.Find(hash,out var track);
            if(terrainGrunt||Trial||Inspect)return track;
            if(hash==ReadyHeavy||hash==DrawHeavy||hash==FocusHeavy||hash==ReadyPsycho||hash==Raise)
                bank.Find(Idle,out track);
            else if(hash==ActionHeavy||hash==ActionPsycho)
                bank.Find(Shoot,out track);
            return track;
        }
        bool Fresh(){
            if(!valid||!view||!Skin||!anim||!anim.isActiveAndEnabled||!anim.isInitialized||anim.layerCount<1||
               (!ForcePlayback&&OzFarUnits.UnseenBodyOf(view)))return false;
            if(sampled==Time.frameCount)return true;
            sampled=Time.frameCount;
            s0=anim.GetCurrentAnimatorStateInfo(0);
            transition=anim.IsInTransition(0);
            s1=transition?anim.GetNextAnimatorStateInfo(0):default;
            wt=transition?Mathf.SmoothStep(0f,1f,Mathf.Clamp01(anim.GetAnimatorTransitionInfo(0).normalizedTime)):0f;
            current=LegTrack(s0.shortNameHash);
            next=transition?LegTrack(s1.shortNameHash):null;
            LastState=s0.shortNameHash;
            return true;
        }

        // Deliberately keep the old IK solver's stride, ground Y, heading, pin timing and contacts.
        // In the imported model +X is the actor's left. Correct only unsafe inward lateral drift.
        internal void Goal(int side,ref V ankle,V center) {
            if(terrainGrunt||ReferenceOnly||!valid||!Apply||!Fresh()||view.Dying)return;
            bool a=current!=null&&current.ClassTag==1,b=next!=null&&next.ClassTag==1;
            if(!a && !b)return;
            float aw=a?current.Width(side,s0.normalizedTime):0;
            float bw=b?next.Width(side,s1.normalizedTime):0;
            float influence=Mathf.Lerp(a?1f:0f,b?1f:0f,wt);
            if(influence<.0001f)return;
            // The quiet poses supply a stable knee pole but retain their original
            // footprint. Do not spread an otherwise sound stationary stance.
            if(a&&(s0.shortNameHash==Idle || s0.shortNameHash==Shoot))aw=0f;
            if(b&&(s1.shortNameHash==Idle || s1.shortNameHash==Shoot))bw=0f;
            float limit=Mathf.Lerp(a?aw:bw,b?bw:aw,wt);
            V axis=view.transform.right * (side==0?1f:-1f);
            float scale=Mathf.Max(.01f,view.transform.lossyScale.x);
            float minWidth=Trial?.145f:view.Obj.Type=="sniper"?.193f:view.Obj.Type=="tough"?.264f:.245f;
            float missing=Mathf.Clamp(limit,minWidth,.325f)*scale-V.Dot(ankle-center,axis);
            if(missing>0)ankle+=axis*(Mathf.Min(.36f*scale,missing)*influence);
            goals=Time.frameCount;FootGoals++;
        }

        // With a planted foot, preserve the current ankle in world space. Only turn the bend
        // direction toward the sampled knee. Terrain has already set the sole slope.
        internal float RawBoot,ToeError;
        void Hinge(int i,bool smooth,float maxTurn) {
            var a=Leg[i];var b=Leg[i+1];var f=Leg[i+2];
            V end=f.position,Q0=a.position,ab=b.position-Q0;
            Q keep=f.rotation, boot=keep, toePose=Q.identity;
            float scale=Mathf.Max(.1f,view.transform.lossyScale.y);
            bool planted=!Trial && s0.shortNameHash!=Ladder && (!transition || s1.shortNameHash!=Ladder) &&
                solver && solver.FitBoot(i/4,smooth,scale,ref end,out boot,out toePose);
            V ac=end-Q0;
            float d=ac.magnitude, l=ab.magnitude,r=(f.position-b.position).magnitude;
            if(d<1e-4f||l<1e-4f||r<1e-4f)return;
            // The final ground fit can ask a straight leg to reach through its
            // extension limit as the stride comes to a stop. Project back onto
            // the reach sphere. With a downward shin this only raises the boot,
            // and keeps the knee plane continuous instead of dropping IK.
            if(planted && ac.y<0f && d>l+r){
                float limit=(l+r)*.99999f;
                ac*=limit/d;
                d=limit;
                end=Q0+ac;
            }
            Q qa=hips.rotation*pose[i],qb=qa*pose[i+1];
            V ra=qa*V.Scale(b.localPosition,a.lossyScale);
            V rb=qb*V.Scale(f.localPosition,b.lossyScale);
            V ray=ac/d;
            V hint=V.ProjectOnPlane(Q.FromToRotation(ra+rb,ac)*ra,ray);
            if(hint.sqrMagnitude<1e-7f)hint=V.ProjectOnPlane(-view.transform.forward,ray);
            if(hint.sqrMagnitude<1e-7f)return;
            // At maximum extension an almost straight leg has two numerically
            // equivalent bend directions. Carry the last one onto the new
            // hip-to-ankle axis, keeping the locked ankle fixed in world space.
            int side=i/4;
            hint.Normalize();
            if(smooth && shaft[side].sqrMagnitude>.8f){
                V carried=V.ProjectOnPlane(Q.FromToRotation(shaft[side],ray)*oldPole[side],ray);
                if(carried.sqrMagnitude>1e-6f){
                    float bend=V.SignedAngle(carried,hint,ray);
                    if(Mathf.Abs(bend)>maxTurn*.74f){
                        hint=Q.AngleAxis(Mathf.Clamp(bend,-maxTurn*.74f,maxTurn*.74f),ray)*carried.normalized;
                        Guarded++;
                    }
                }
            }
            shaft[side]=ray;oldPole[side]=hint;
            float x=(l*l-r*r+d*d)/(2*d);
            V knee=ray*x+hint.normalized*Mathf.Sqrt(Mathf.Max(0f,l*l-x*x));
            Q preA=a.rotation,preB=b.rotation;
            a.rotation=Q.FromToRotation(ra,knee)*qa;
            b.rotation=Q.FromToRotation(rb,ac-knee)*qb;
            f.rotation=keep;
            float miss=V.Distance(f.position,end);
            if(!(miss<=.00035f*Mathf.Max(.1f,view.transform.lossyScale.y))){
                a.rotation=preA;b.rotation=preB;f.rotation=keep;Dropped++;
            } else {
                AnchorError=Mathf.Max(AnchorError,miss);
                if(planted){
                    f.rotation=boot;
                    Leg[i+3].rotation=toePose;
                    return;
                }
            }
            // The terrain solver now ran first. Sometimes its heading is
            // ambiguous when the toe is nearly below the ankle. Keep the
            // solved toe height and the ankle anchor. Ease the unsupported
            // twist by projecting a smooth local boot onto the same slope.
            if(smooth) {
                var toe=Leg[i+3];
                float floor=toe.position.y;
                var previousFoot=previous[i+2];
                var intended=f.localRotation;
                float angle=Q.Angle(previousFoot,intended);
                RawBoot=Mathf.Max(RawBoot,angle);
                if(angle>maxTurn){
                    var ankle=f.position;
                    V vector=toe.position-ankle;
                    float span=vector.magnitude;
                    float horizontal=Mathf.Sqrt(Mathf.Max(0f,span*span-vector.y*vector.y));
                    V local=Q.Inverse(f.rotation)*vector;
                    Q Resolve(Q candidate){
                                                                          
                                                                              
                        V delta=candidate*local;
                        V hd=new V(delta.x,0f,delta.z);
                        if(hd.sqrMagnitude<1e-10f){
                            hd=new V(vector.x,0f,vector.z);
                            if(hd.sqrMagnitude<1e-10f)hd=V.ProjectOnPlane(-view.transform.forward,V.up);
                        }
                        V keepY=hd.normalized*horizontal+V.up*vector.y;
                        return Q.FromToRotation(delta,keepY)*candidate;
                    }
                    var baseQ=b.rotation*previousFoot;
                    var trial=Resolve(b.rotation*Q.RotateTowards(previousFoot,intended,.78f*maxTurn));
                    if(Q.Angle(baseQ,trial)>maxTurn)trial=Resolve(baseQ);
                    if(Q.Angle(baseQ,trial)<angle){
                        f.rotation=trial;
                        if(!(Mathf.Abs(toe.position.y-floor)<.00015f)){
                            f.localRotation=intended;Dropped++;
                        }else Guarded++;
                    }
                }
                ToeError=Mathf.Max(ToeError,Mathf.Abs(toe.position.y-floor));
                var before=previous[i+3];
                var wanted=toe.localRotation;
                if(Q.Angle(before,wanted)>maxTurn){
                    toe.localRotation=Q.RotateTowards(before,wanted,maxTurn);Guarded++;
                }
            }
        }
        void LateUpdate() {
            if(ReferenceOnly||!Apply||!Fresh()||(!Skin||!Skin.isVisible)) {lastApply=-10;return;}
            bool gait=current!=null&&current.ClassTag==1||next!=null&&next.ClassTag==1;
            bool falling=current!=null&&(current.ClassTag==2||s0.shortNameHash==Blast)||
                next!=null&&(next.ClassTag==2||s1.shortNameHash==Blast);
            // Do not touch crew seats, staged emotes, upper layers, heroes or nonstandard clips.
            if(!falling && terrainGrunt && gait){
                // The normal terrain solver already posed the Grunt this frame.
                // Keep its actual stance as the start of a blended fall. Replaying
                // the raw walk bank here used to turn a knee 90 degrees in a tick.
                for(int i=0;i<8;i++)previous[i]=Leg[i].localRotation;
                painted=lag=false;
                lastApply=Time.frameCount;
                return;
            }
            if(!falling && !gait){lastApply=-10;return;}
            bool lockIK=goals==Time.frameCount&&!falling;
            if(!lockIK && !falling && anim.isHuman) {lastApply=-10;return;}
            if(current!=null)current.Sample(s0.normalizedTime,s0.loop&&current.ClassTag==1,left);
            if(next!=null)next.Sample(s1.normalizedTime,s1.loop&&next.ClassTag==1,right);
            bool smooth=lastApply==Time.frameCount-1;
            float maxTurn=Mathf.Clamp(1220f*Time.deltaTime*Mathf.Max(1f,anim.speed),4f,65f);
            bool hold=false;Step=RawBoot=0;
            for(int i=0;i<8;i++){
                var node=Leg[i];
                Q old=node.localRotation;
                priorRotation[i]=old;
                priorLocal[i]=writtenLocal[i]=node.localPosition;
                Q target=Q.SlerpUnclamped(current!=null?left[i]:old,next!=null?right[i]:old,wt);
                if(smooth && (transition||lag) && Q.Angle(previous[i],target)>maxTurn) {
                    target=Q.RotateTowards(previous[i],target,maxTurn);hold=true;Guarded++;
                }
                pose[i]=target;
                if(lockIK)continue;
                node.localRotation=target;
                float w=Mathf.Lerp((current!=null&&(current.LengthMask&(1<<i))!=0)?1f:0f,
                    (next!=null&&(next.LengthMask&(1<<i))!=0)?1f:0f,wt);
                if(w>0)node.localPosition=writtenLocal[i]=V.Lerp(priorLocal[i],reference[i],w);
            }
            if(lockIK){Hinge(0,smooth,maxTurn);Hinge(4,smooth,maxTurn);HingeFrames++;}
            else {FkFrames++;shaft[0]=shaft[1]=V.zero;}
            for(int i=0;i<8;i++){
                Q v=Leg[i].localRotation;
                if(smooth)Step=Mathf.Max(Step,Q.Angle(v,previous[i]));
                previous[i]=v;
            }
            painted=true;lag=hold;lastApply=Time.frameCount;
        }
        void OnDisable(){RestoreLegs();sampled=goals=-1;lastApply=-10;lag=false;}
    }
}

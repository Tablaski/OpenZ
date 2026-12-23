// OpenZ, GPL-3.0
using UnityEngine;
using System.Collections.Generic;
namespace OpenZ
{
    public sealed partial class ZodStage
    {
        sealed class DiscoBoy
        {
            public readonly Boy b;
            readonly Transform[] bones;
            readonly Quaternion[] rest;
            readonly Vector3[] basePos;
            public readonly Transform palm,socket,arm,fore,other,otherArm,otherFore,hips;
            readonly Transform lLeg,lKnee,lFoot,rLeg,rKnee,rFoot;
            readonly Vector3 lPos,rPos;
            readonly Quaternion lRot,rRot;

            public DiscoBoy(Boy actor)
            {
                b=actor;
                bones=b.t.GetComponentsInChildren<Transform>(true);
                rest=new Quaternion[bones.Length];basePos=new Vector3[bones.Length];
                for(int i=0;i<bones.Length;i++)
                {
                    rest[i]=bones[i].localRotation;
                    basePos[i]=bones[i].localPosition;
                }
                palm=Find(b.t,"LeftHand");socket=Find(b.t,"HAND_L");
                arm=Find(b.t,"LeftArm");fore=Find(b.t,"LeftForeArm");
                other=Find(b.t,"RightHand");otherArm=Find(b.t,"RightArm");otherFore=Find(b.t,"RightForeArm");
                hips=Find(b.t,"Hips");
                lLeg=Find(b.t,"LeftUpLeg");lKnee=Find(b.t,"LeftLeg");lFoot=Find(b.t,"LeftFoot");
                rLeg=Find(b.t,"RightUpLeg");rKnee=Find(b.t,"RightLeg");rFoot=Find(b.t,"RightFoot");
                if(lFoot) { lPos=lFoot.position;lRot=lFoot.rotation; }
                if(rFoot) { rPos=rFoot.position;rRot=rFoot.rotation; }
            }
                                                                             
                                                                               
                                                                           
            Quaternion fingerFrame;
            Vector3 indexLocal;
            float handScale;
            public void ReadFingers()
            {
                if(!socket||!palm)return;
                Vector3 ray=socket.position-palm.position;
                var forward=socket.up;
                float alignment=Mathf.Abs(Vector3.Dot(ray,forward));
                if(Mathf.Abs(Vector3.Dot(ray,socket.right))>alignment)forward=socket.right;
                if(Mathf.Abs(Vector3.Dot(ray,socket.forward))>Mathf.Abs(Vector3.Dot(ray,forward)))forward=socket.forward;
                if(Vector3.Dot(ray,forward)<0f)forward=-forward;
                var across=Vector3.ProjectOnPlane(ray,forward).normalized;
                var along=Vector3.Cross(across,forward).normalized;
                var inv=Quaternion.Inverse(palm.rotation);
                fingerFrame=inv*Quaternion.LookRotation(along,forward);
                handScale=ray.magnitude/.18279591f;
                // The pad that meets the gold key at the insert angle. Do
                // not aim the wrist pivot or the can socket at the button.
                indexLocal=inv*(.01131690f*across+.29719912f*forward-.02793678f*along)*handScale;
            }

            // During the insert only, bend the two spare digits on the same
            // skin Alan uses throughout this film. No prefab edits, texture
            // changes, hidden hand or dependency on FBX Read/Write in builds.
            SkinnedMeshRenderer source;
            MeshRenderer insert;
            Mesh pose;
            bool oldOff, incompatible;
            readonly List<Vector3> positions=new List<Vector3>();
            readonly List<Vector3> normals=new List<Vector3>();
            readonly List<Vector4> tangents=new List<Vector4>();
            readonly List<int> fingerIds=new List<int>();
            readonly List<int> parts=new List<int>();
            static int FingerPart(Vector3 p)
            {
                if(p.y<.110f||p.y>.317f||p.x<-.064f||p.x>.093f)return 0;
                if(p.x>.016f && p.z<-.013f && p.z>-.099f && p.y<.232f)return 3;
                if(p.y<.154f||p.x>.035f||p.z<-.007f||p.z>.115f)return 0;
                // The middle fingertip fans out past the proximal knuckle
                // split. Keep its outer edge on the same digit throughout the curl.
                return p.z>=(p.y<.221f ? .045f : .056f) ? 2 : 1;
            }

            static float Ramp(float a,float b,float y)
            {
                float t=Mathf.InverseLerp(a,b,y);
                return t*t*(3f-2f*t);
            }

            static void Hinge(ref Vector3 p, ref Quaternion turn, float x,float y,float deg)
            {
                var joint=new Vector3(x,y,0);
                var bend=Quaternion.AngleAxis(deg,Vector3.forward);
                p=joint+bend*(p-joint);
                turn=bend*turn;
            }

            static void Curl(int part,float close,ref Vector3 p,out Quaternion turn)
            {
                turn=Quaternion.identity;
                float y=p.y;
                if(part==3)
                {
                    // Brace the thumb against the curled knuckles.
                    float tuck=close*Ramp(.122f,.214f,y);
                    turn=Quaternion.AngleAxis(20f*tuck,Vector3.right);
                    var root=new Vector3(.057f,.142f,-.059f);
                    p=root+turn*(p-root);
                    return;
                }
                bool outer=part==2;
                float tip=outer?.254f:.261f, mid=outer?.215f:.217f, baseY=outer?.166f:.159f;
                // Bend distal first. Feather each hinge into its joint band,
                // using rest Y throughout so seams stay welded as fingers curl.
                Hinge(ref p,ref turn,outer?-.017f:-.019f,tip,(outer?-23f:-21f)*Ramp(tip-.010f,tip+.013f,y)*close);
                Hinge(ref p,ref turn,-.029f,mid,(outer?-47f:-45f)*Ramp(mid-.013f,mid+.015f,y)*close);
                Hinge(ref p,ref turn,-.022f,baseY,(outer?-59f:-54f)*Ramp(baseY-.005f,baseY+.017f,y)*close);
                p.z-=(outer?.014f:.008f)*Ramp(baseY,tip+.030f,y)*close;
            }

            void DrawPress(float blend,Transform stage,List<UnityEngine.Object> owned)
            {
                if(incompatible)return;
                if(!source)
                {
                    source=b.t.GetComponentInChildren<SkinnedMeshRenderer>();
                    if(!source||!source.sharedMesh)return;
                    oldOff=source.forceRenderingOff;
                    var obj=new GameObject("Alan · cassette insert"){layer=source.gameObject.layer};
                    obj.transform.SetParent(stage,false);
                    pose=new Mesh{name="Alan · curled fingers"};
                    pose.MarkDynamic();
                    owned.Add(pose);
                    obj.AddComponent<MeshFilter>().sharedMesh=pose;
                    insert=obj.AddComponent<MeshRenderer>();
                    insert.sharedMaterials=source.sharedMaterials;
                    insert.shadowCastingMode=source.shadowCastingMode;
                    insert.receiveShadows=source.receiveShadows;
                    insert.renderingLayerMask=source.renderingLayerMask;
                    insert.enabled=false;
                }
                var draw=insert.transform;
                var skin=source.transform;
                draw.SetPositionAndRotation(skin.position,skin.rotation);
                draw.localScale=skin.lossyScale/stage.lossyScale.x;
                // Bake into true mesh space. Alan has an actor scale of .834.
                // With the default overload the skinned vertices already carry
                // that scale, so applying the transform would shrink him twice.
                source.BakeMesh(pose,true);
                pose.GetVertices(positions);
                var frame=palm.rotation*fingerFrame;
                var globe=Matrix4x4.TRS(palm.position,frame,Vector3.one*handScale);
                var toHand=globe.inverse*skin.localToWorldMatrix;
                var toMesh=skin.worldToLocalMatrix*globe;
                if(fingerIds.Count==0)
                {
                    int middle=0,outer=0,thumb=0;
                    float padError=float.PositiveInfinity;
                    var pad=new Vector3(.01131690f,.29719912f,-.02793678f);
                    for(int i=0;i<positions.Count;i++)
                    {
                        var local=toHand.MultiplyPoint3x4(positions[i]);
                        padError=Mathf.Min(padError,(local-pad).sqrMagnitude);
                        int part=FingerPart(local);
                        if(part==1)middle++;
                        if(part==2)outer++;
                        if(part==3)thumb++;
                        if(part==0)continue;
                        fingerIds.Add(i);parts.Add(part);
                    }
                    // A future replacement hand with different topology should
                    // always show the untouched original instead of a bad proxy.
                    incompatible=middle<20||outer<20||thumb<20||fingerIds.Count>650||padError>.000025f;
                    if(incompatible)return;
                }
                pose.GetNormals(normals);
                pose.GetTangents(tangents);
                var q=Quaternion.Inverse(skin.rotation)*frame;
                var inv=Quaternion.Inverse(q);
                for(int n=0;n<fingerIds.Count;n++)
                {
                    int i=fingerIds[n];
                    var p=toHand.MultiplyPoint3x4(positions[i]);
                    Curl(parts[n],blend,ref p,out var local);
                    positions[i]=toMesh.MultiplyPoint3x4(p);
                    var rot=q*local*inv;
                    if(i<normals.Count)normals[i]=rot*normals[i];
                    if(i<tangents.Count)
                    {
                        Vector4 t=tangents[i];
                        Vector3 d=rot*(Vector3)t;
                        tangents[i]=new Vector4(d.x,d.y,d.z,t.w);
                    }
                }
                pose.SetVertices(positions);
                if(normals.Count>0)pose.SetNormals(normals);
                if(tangents.Count>0)pose.SetTangents(tangents);
                source.forceRenderingOff=true;
                insert.enabled=!oldOff;
            }

            public void TapePress(OzPoseRig body,Vector3 tip,float blend,Transform stage,List<UnityEngine.Object> owned)
            {
                if(blend<.001f || !socket || indexLocal.sqrMagnitude<.00001f)return;
                // Raise the elbow outwards first. The wrist follows through
                // along the forearm, then the index lands on the key.
                var forward=new Vector3(.018f,-.78f,.626f).normalized;
                var across=Vector3.ProjectOnPlane(new Vector3(.06f,-.6f,-.81f),forward).normalized;
                var q=Quaternion.LookRotation(Vector3.Cross(across,forward),forward)*Quaternion.Inverse(fingerFrame);
                var goal=Vector3.Lerp(palm.position,tip-q*indexLocal-Vector3.up*.0013f,blend);
                var target=Quaternion.Slerp(palm.rotation,q,blend);
                body.IkChain(arm,fore,palm,goal,new Vector3(-1,1.20f,.12f));
                // Roll the forearm into the gesture rather than twisting a
                // stationary cuff through the back of the hand.
                var axis=(palm.position-fore.position).normalized;
                var from=Vector3.ProjectOnPlane(palm.rotation*fingerFrame*Vector3.right,axis);
                var to=Vector3.ProjectOnPlane(target*fingerFrame*Vector3.right,axis);
                if(from.sqrMagnitude>.0001f&&to.sqrMagnitude>.0001f)
                    fore.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(from,to,axis)*blend,axis)*fore.rotation;
                palm.rotation=target;
                DrawPress(blend,stage,owned);
            }
            public bool Valid=>palm&&arm&&fore&&other&&otherArm&&otherFore;
            public void Reset()
            {
                if(insert)
                {
                    insert.enabled=false;
                    if(source)source.forceRenderingOff=oldOff;
                }
                for(int i=0;i<bones.Length;i++)
                    if (bones[i]&&bones[i]!=b.mouth)
                        bones[i].SetLocalPositionAndRotation(basePos[i],rest[i]);
            }
            public void Bounce(OzPoseRig body,float drop,float rock)
            {
                if(!hips||!lFoot||!rFoot||drop<.0005f)return;
                hips.position+=new Vector3(rock,-drop,-.28f*drop);
                body.IkChain(lLeg,lKnee,lFoot,lPos,Vector3.forward-.19f*Vector3.right);
                body.IkChain(rLeg,rKnee,rFoot,rPos,Vector3.forward+.19f*Vector3.right);
                lFoot.rotation=lRot;rFoot.rotation=rRot;
            }
        }

        DiscoBoy leadDisco,bassDisco;

        void DiscoAct(float t,float song,float thumb,float end)
        {
            var a=leadDisco;
            var b=bassDisco;
            a.Reset();b.Reset();
            float start=winLines[1].start;
            float grin=Shape34(t,start-.08f,start+.21f,start+.39f,start+.65f);
            float salute=Shape34(t,start+.3f,start+.58f,end-.20f,end+.42f);
            float look=Shape34(t,end-.32f,end+.25f,end+1.09f,end+1.42f);
            float wind=Shape34(t,end-.24f,end+.29f,end+.64f,end+1.22f);
            float hit=Rise34(song,.21f,.31f)*(1f-Rise34(song,5.83f,6.45f));
            float beat=2*Mathf.PI*(song-.04f)/(DiscoBeat*2f);
            float thrust=hit*HitDisco(song,LowBeats,.139f);
            float rock=Mathf.Sin(beat)*hit;
            float up=Rise34(song,.33f,1.05f);
            float raise=Rise34(song,.75f,1.43f);
            float groove=up*(.5f+.5f*hit*Mathf.Cos(beat*2f));
            a.Bounce(winBody,.065f*groove+.008f*up,.026f*rock);
            b.Bounce(winBody,.068f*(up-groove)+.019f*up,-.03f*rock);
            WinPose(alanB,-4+7*grin+5*salute+22*look-9*hit+15*groove,
                10f-24*grin-3*look+9f*rock,4*grin-3*look+5*rock,4+10*look-5*hit+6*groove);
            WinPose(bradB,-6+4*grin+8*salute+20*look-3*hit+10*(up-groove),
                -10+26*grin+5*look-7f*rock,-4*grin+2*salute-9*rock,2+6*look-5*hit+7*(up-groove));
            Vector3 Mark(float x,float y,float z)=>discoSet.TransformPoint(new Vector3(x,y,z));
            var play=playDisco.TransformPoint(Vector3.up*.027f);
            float down=Shape34(t,end+.347f,end+.525f,end+.625f,end+.884f);
            float extension=Shape34(t,end-.192f,end+.049f,end+.829f,end+1.251f);
            var tip=play+Vector3.up*(.103f*(1-down));
            var goal=tip+new Vector3(-.028f,.197f,-.149f);
            var al=Vector3.Lerp(Mark(.268f,1.12f,.268f),goal,wind);
            al=Vector3.Lerp(al,Mark(.275f,1.517f+.179f*rock,.37f),raise);
            var ar=Mark(1.012f+.083f*rock,1.12f+.093f*grin+.281f*salute+.923f*up-.166f*groove,.296f-.219f*up);
            winBody.IkChain(a.otherArm,a.otherFore,a.other,ar,new Vector3(1,-.53f,-.51f));
            winBody.IkChain(a.arm,a.fore,a.palm,al,Vector3.Lerp(new Vector3(-1,-.71f,-.43f),new Vector3(-1,1.20f,.12f),wind));
            a.TapePress(winBody,tip,extension,discoSet,discoOwned);
            var bl=Mark(-1.226f+.106f*rock+.15f*salute,1.32f+.471f*salute+.95f*up-.25f*groove,.259f-.208f*up);
            var br=Mark(-.127f-.091f*rock,1.19f+.20f*grin+.64f*up+.15f*thrust,.243f-.107f*up);
            // Brad gives Alan room only during the cassette insert. The
            // reach to the button and all beats of the dance stay intact.
            float clear=Shape34(t,end+.029f,end+.257f,end+.942f,end+1.184f);
            br=Vector3.Lerp(br,Mark(-.309f,1.126f,.13f),clear);
            winBody.IkChain(b.arm,b.fore,b.palm,bl,new Vector3(-1,-.38f,-.45f));
            winBody.IkChain(b.otherArm,b.otherFore,b.other,br,new Vector3(1-.38f*clear,-1,-.27f-.49f*clear));
        }
    }
}

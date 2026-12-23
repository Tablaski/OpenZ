using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                         
                                                                                                                                            
                                                                                                                                      
                                                                                                                             
                            
                                                                                                                                          
                                                                                                                                      
                                                                                                                                                
                                                                                                                                 
                                                                                      
               
                                                                                                                                         
                                                                                                                                            
                                                                                                                                           
                                                                                                                    
                                                                                                                                             
                                                                                                                                           
                                                                                                                         
                  
    public partial class BoardingView
    {
        /// <summary>A seated gunner's reach: degrees of the upper body's turn toward square and of its lean toward the box; each wrist's place
        /// and the point its elbow bends toward, in the seat's parent space (the gun v2: CannonTurretYaw, -z = toward the box). The x signs
        /// name his left (+x) and right; in the game each side's x sign follows the side his shoulder is on.</summary>
        public struct SeatReachPose
        {
            public float lean, square; public Vector3 wristL, wristR, elbowL, elbowR;
            public SeatReachPose(float lean, float square, Vector3 wristL, Vector3 wristR, Vector3 elbowL, Vector3 elbowR)
            { this.lean = lean; this.square = square; this.wristL = wristL; this.wristR = wristR; this.elbowL = elbowL; this.elbowR = elbowR; }
        }

                                                                                                                                               
                                                                                                 
        public static readonly Dictionary<string, Dictionary<string, SeatReachPose>> SeatReach = new Dictionary<string, Dictionary<string, SeatReachPose>>
        {
            ["gun_v2"] = new Dictionary<string, SeatReachPose>
            {
                { "sniper", new SeatReachPose(25f, 20f, new Vector3(0.20f, 1.02f, 0.8666f), new Vector3(-0.20f, 1.02f, 0.8708f),
                                              new Vector3(0.285f, 0.993f, 1.188f), new Vector3(-0.33f, 1.047f, 1.176f)) },
            },
        };

        /// <summary>Seconds of game time the reach takes to come in (after he sat down) and to go out (as he gets up), eased.</summary>
        public static float ReachTime = 0.7f;
        /// <summary>Counters (the checks): frames a figure was posed reaching; frames his bones still held the last pose (the Animator does
        /// not write an off-screen figure) and the clip's pose was put back first.</summary>
        public static int ReachFrames, ReachKeptFrames;

        sealed class ReachState
        {
            public Transform thighL, shinL, footL, thighR, shinR, footR;
            public Transform spine, lUp, lLo, lHand, rUp, rLo, rHand; public Transform[] bones; public bool ok;
            public float phase; public int frame = -1;
            public bool cached; public Vector3 tL, tR, eL, eR, up, front;                                   // the last seated frame's targets, in his root's space
            public readonly Quaternion[] clip = new Quaternion[5], wrote = new Quaternion[5]; public bool wroteOk;
        }
        readonly Dictionary<GameObject, ReachState> reachOf = new Dictionary<GameObject, ReachState>();

        static ReachState NewReach(GameObject go, Animator an)
        {
            var s = new ReachState();
            if (an && an.isHuman)
            {
                s.spine = an.GetBoneTransform(HumanBodyBones.Spine);
                s.lUp = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); s.lLo = an.GetBoneTransform(HumanBodyBones.LeftLowerArm); s.lHand = an.GetBoneTransform(HumanBodyBones.LeftHand);
                s.rUp = an.GetBoneTransform(HumanBodyBones.RightUpperArm); s.rLo = an.GetBoneTransform(HumanBodyBones.RightLowerArm); s.rHand = an.GetBoneTransform(HumanBodyBones.RightHand);
            }
            foreach (var x in go.GetComponentsInChildren<Transform>(true))                                   // the BS-01 skeleton's names (as LightV2HatchArms)
            {
                string n = x.name;
                if (!s.spine && n.EndsWith("mixamorigSpine")) s.spine = x;
                else if (!s.lUp && n.EndsWith("mixamorigLeftArm")) s.lUp = x; else if (!s.lLo && n.EndsWith("mixamorigLeftForeArm")) s.lLo = x; else if (!s.lHand && n.EndsWith("mixamorigLeftHand")) s.lHand = x;
                else if (!s.rUp && n.EndsWith("mixamorigRightArm")) s.rUp = x; else if (!s.rLo && n.EndsWith("mixamorigRightForeArm")) s.rLo = x; else if (!s.rHand && n.EndsWith("mixamorigRightHand")) s.rHand = x;
            }
            s.ok = s.spine && s.lUp && s.lLo && s.lHand && s.rUp && s.rLo && s.rHand;
            if (s.ok) s.bones = new[] { s.spine, s.lUp, s.lLo, s.rUp, s.rLo };
            return s;
        }

                                                                                                                                        
                                                                                                                
        void GunReach(Rig r, GameObject go, Animator an, Transform hips, bool seated)
        {
            if (!SeatsV2 || r == null || r.mode != Mode.Cannon || r.standGunner || r.seatKey == null || !go || !r.gunnerSeat || !r.gunnerSeat.parent) return;
            if (!SeatReach.TryGetValue(r.seatKey, out var row) || !row.TryGetValue(FigureType(go) ?? "grunt", out var pose)) return;   // no RobotV3 = the BS-01 grunt
            if (!reachOf.TryGetValue(go, out var st))
            {
                st = NewReach(go, an); st.phase = seated ? 1f : 0f;                                          // seen first on the seat: in the pose at once; boarding: after he sits
                reachOf[go] = st;
                if (reachOf.Count > rigs.Count + 32) ReachPurge();
            }
            if (!st.ok) return;
            if (st.frame != Time.frameCount)
            {
                st.frame = Time.frameCount;
                st.phase = Mathf.MoveTowards(st.phase, seated ? 1f : 0f, Time.deltaTime * SimRate / Mathf.Max(0.01f, ReachTime));
            }
            var b = st.bones;
            bool kept = st.wroteOk;                                                                          // nothing posed him since this wrote (off screen; a second call this frame)
            for (int i = 0; kept && i < b.Length; i++) kept = b[i].localRotation == st.wrote[i];
            if (kept) { for (int i = 0; i < b.Length; i++) b[i].localRotation = st.clip[i]; ReachKeptFrames++; }   // start again from the clip's pose
            else for (int i = 0; i < b.Length; i++) st.clip[i] = b[i].localRotation;
            st.wroteOk = false;
            float w = Mathf.SmoothStep(0f, 1f, st.phase);
            var t = go.transform; var yaw = r.gunnerSeat.parent;
            Vector3 up, front;
            if (seated) { up = yaw.up; front = Vector3.ProjectOnPlane(-yaw.forward, up).normalized; }        // the turret's up and its front (-z: the box)
            else if (st.cached) { up = t.TransformDirection(st.up).normalized; front = t.TransformDirection(st.front).normalized; }   // getting up: his own, as on the seat
            else return;
            if (w > 0f)
            {   // 1. the upper body: turned toward square to the box, then bent toward it
                var s = Vector3.ProjectOnPlane(st.rUp.position - st.lUp.position, up);
                var p = Vector3.Cross(up, front); if (Vector3.Dot(p, s) < 0f) p = -p;
                if (pose.square > 0f && s.sqrMagnitude > 1e-10f)
                    st.spine.rotation = Quaternion.AngleAxis((Vector3.Dot(Vector3.Cross(s, p), up) >= 0f ? 1f : -1f) * pose.square * w, up) * st.spine.rotation;
                if (pose.lean > 0f) st.spine.rotation = Quaternion.FromToRotation(up, Vector3.RotateTowards(up, front, pose.lean * w * Mathf.Deg2Rad, 0f)) * st.spine.rotation;
            }
            Vector3 aL, aR, eL, eR;
            if (seated)
            {   // 2. the wrists' places and the elbows' hints on the turret (+ a driver-hit jolt: his hands go with him)
                SeatPose(r, out var sp, out _, out _);
                var off = hips ? hips.position - (sp + SeatPlaceShift(r, go)) : Vector3.zero;
                float sx = yaw.InverseTransformPoint(st.lUp.position).x >= yaw.InverseTransformPoint(st.rUp.position).x ? 1f : -1f;   // the side his left shoulder is on
                aL = yaw.TransformPoint(ReachSide(pose.wristL, sx)) + off; aR = yaw.TransformPoint(ReachSide(pose.wristR, -sx)) + off;
                eL = yaw.TransformPoint(ReachSide(pose.elbowL, sx)) + off; eR = yaw.TransformPoint(ReachSide(pose.elbowR, -sx)) + off;
                st.tL = t.InverseTransformPoint(aL); st.tR = t.InverseTransformPoint(aR); st.eL = t.InverseTransformPoint(eL); st.eR = t.InverseTransformPoint(eR);
                st.up = t.InverseTransformDirection(up); st.front = t.InverseTransformDirection(front); st.cached = true;
            }
            else { aL = t.TransformPoint(st.tL); aR = t.TransformPoint(st.tR); eL = t.TransformPoint(st.eL); eR = t.TransformPoint(st.eR); }
            if (w <= 0f) return;
            ReachArm(st.lUp, st.lLo, st.lHand, Vector3.Lerp(st.lHand.position, aL, w), Vector3.Lerp(st.lLo.position, eL, w), -up);
            ReachArm(st.rUp, st.rLo, st.rHand, Vector3.Lerp(st.rHand.position, aR, w), Vector3.Lerp(st.rLo.position, eR, w), -up);
            for (int i = 0; i < b.Length; i++) st.wrote[i] = b[i].localRotation;
            st.wroteOk = true; ReachFrames++;
        }

        static Vector3 ReachSide(Vector3 v, float sign) => new Vector3(sign * Mathf.Abs(v.x), v.y, v.z);

        /// <summary>Two bones: upper arm a, forearm b, hand c. The wrist (hand c's joint) to target (as near as the arm reaches), the elbow on the side of the
        /// shoulder-target line where point e is (down if e is on that line); c keeps its turn against b.</summary>
        static void ReachArm(Transform a, Transform b, Transform c, Vector3 target, Vector3 e, Vector3 down)
        {
            Vector3 A = a.position, B = b.position, C = c.position;
            float lu = (B - A).magnitude, ll = (C - B).magnitude; var at = target - A; float d = at.magnitude;
            if (lu < 1e-5f || ll < 1e-5f || d < 1e-5f) return;
            var n = at / d;
            d = Mathf.Clamp(d, Mathf.Abs(lu - ll) + 1e-4f, lu + ll - 1e-4f);
            var h = Vector3.ProjectOnPlane(e - A, n);
            if (h.sqrMagnitude < 1e-10f) h = Vector3.ProjectOnPlane(down, n);
            h.Normalize();
            float ca = (lu * lu + d * d - ll * ll) / (2f * lu * d), sa = Mathf.Sqrt(Mathf.Max(0f, 1f - ca * ca));
            var B2 = A + n * (lu * ca) + h * (lu * sa);
            a.rotation = Quaternion.FromToRotation(B - A, B2 - A) * a.rotation;
            Vector3 B1 = b.position, C1 = c.position;
            b.rotation = Quaternion.FromToRotation(C1 - B1, A + n * d - B1) * b.rotation;
        }

        // A real pilot reuses the board/exit animation and identity. Keep the two handholds
        // and foot wells fixed to the banking vehicle without scaling or stretching limbs.
        void HoverSeat(Rig r)
        {
            if (!r.view || !r.view.TryGetComponent<OzHovercraftView>(out var hull)) return;
            if (!reachOf.TryGetValue(r.crew, out var st))
            {
                reachOf[r.crew] = st = NewReach(r.crew, r.crewAnim);
                if (reachOf.Count > rigs.Count + 32) ReachPurge();
                if (r.crewAnim && r.crewAnim.isHuman)
                {
                    st.thighL = r.crewAnim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                    st.shinL = r.crewAnim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                    st.footL = r.crewAnim.GetBoneTransform(HumanBodyBones.LeftFoot);
                    st.thighR = r.crewAnim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    st.shinR = r.crewAnim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                    st.footR = r.crewAnim.GetBoneTransform(HumanBodyBones.RightFoot);
                }
                else foreach (var t in r.crew.GetComponentsInChildren<Transform>(true))
                {
                    var n = t.name;
                    if(n.EndsWith("mixamorigLeftUpLeg")) st.thighL=t;
                    if(n.EndsWith("mixamorigRightUpLeg")) st.thighR=t;
                    if(n.EndsWith("mixamorigLeftLeg")) st.shinL=t;
                    if(n.EndsWith("mixamorigRightLeg")) st.shinR=t;
                    if(n.EndsWith("mixamorigLeftFoot")) st.footL=t;
                    if(n.EndsWith("mixamorigRightFoot")) st.footR=t;
                }
            }
            if (!st.ok) return;
            var frame = hull.Frame;
            const float size = OzHovercraftView.VisualGrow;
            var up = frame.up; var f = frame.forward; var right = frame.right;
            bool swapped = Vector3.Dot(st.rUp.position-st.lUp.position,right) < 0;
            void Contact(Transform arm,Transform forearm,Transform wrist,Transform thigh,Transform shin,Transform boot,bool port)
            {
                float side = port ? -1 : 1;
                Vector3 grip=(port?hull.GripL:hull.GripR).position;
                Vector3 step=(port?hull.FootL:hull.FootR).position;
                Vector3 elbow=arm.position + (side*.16f*right - .27f*up - .015f*f)*size;
                Vector3 goal=grip+(.009f*up-.071f*f)*size;
                ReachArm(arm,forearm,wrist,goal,elbow,-up);
                // Keep the glove on its own joystick even on wider pilot rigs.
                if (wrist.childCount>0)
                {
                    Vector3 middle=Vector3.zero;
                    for(int i=0;i<wrist.childCount;i++) middle+=wrist.GetChild(i).position-wrist.position;
                    Vector3 toward=grip-wrist.position;
                    if(middle.sqrMagnitude>1e-5f && toward.sqrMagnitude>1e-5f)
                        wrist.rotation=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(middle,toward),48)*wrist.rotation;
                }
                if(thigh && shin && boot)
                {
                    Vector3 knee=step + (.42f*up + .07f*side*right)*size;
                    ReachArm(thigh,shin,boot,step+(.11f*up-.055f*f)*size,knee,f);
                }
            }
            Contact(st.lUp,st.lLo,st.lHand,st.thighL,st.shinL,st.footL,!swapped);
            Contact(st.rUp,st.rLo,st.rHand,st.thighR,st.shinR,st.footR,swapped);
        }

        void ReachPurge()
        {
            var gone = new List<GameObject>();
            foreach (var k in reachOf.Keys) if (!k) gone.Add(k);
            foreach (var k in gone) reachOf.Remove(k);
        }
    }
}

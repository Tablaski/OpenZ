using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                            
                                                                                                     
                                                                                                                                            
                                                                                                                                              
                                                                                                                                              
                                                                                                                                             
                                                                                                                                                   
                                                                                                                                     
                                                                                                                                             
                                                                                                                                           
                                                                                                                                         
                                                                                                                                                
                                                                                                                       
                                                                                                                                   
                                                                                                                                         
                                                                                                                                              
                  
    [DefaultExecutionOrder(82)]
    public sealed class ElectroHatchHold : MonoBehaviour
    {
        /// <summary>The handle (Grip) from the middle of his shoulder joints, in his own model units (x his scale): up, forward along his
        /// facing, to his right. The gun's bottom is 0.71 under the handle, its barrel axis 0.38 under it, the gun 1.58 long.</summary>
        public static float GripUp = 0.15f, GripFwd = 0.60f, GripSide = 0.20f;
        /// <summary>Degrees the barrel points under his facing (0 = level; WeaponHold's carry is 4). Every degree lowers the muzzle end
        /// by about 0.02 model units.</summary>
        public static float AimDownDeg = 0f;
        /// <summary>The elbow hints (model units x his scale): both elbows this far down from the forearm joint; the right one out to his
        /// right, the left one out to his left (his fat body: the elbows stay outside it).</summary>
        public static float ElbowDown = 0.4f, RightElbowOut = 0.35f, LeftElbowOut = 0.2f;
        /// <summary>IK passes (the palm socket and the fist sit off the wrist and turn with the hand: a few passes land them).</summary>
        public static int IkPasses = 3;
        /// <summary>Counters for the checks: frames the hold posed a gun; hatch figures that got the hold.</summary>
        public static int PosedFrames, Bound;

        Transform weapon, grip, foregrip, rSocket, rArm, rFore, rHand, lArm, lFore, lHand, lGrip;
        Vector3 gripLocal, foreLocal;
        Animator anim; WeaponHold hold; bool ok;

        /// <summary>BoardingView.CrewGunShown (once, at the spawn of an Electrobot hatch figure): the hold on this figure, or null when
        /// its rig lacks a part (then WeaponHold's palm hold stays, as before).</summary>
        public static ElectroHatchHold For(GameObject figure)
        {
            if (!figure) return null;
            var h = figure.GetComponent<ElectroHatchHold>(); if (!h) h = figure.AddComponent<ElectroHatchHold>();
            h.Bind();
            if (!h.ok) { h.enabled = false; return null; }
            Bound++;
            return h;
        }

        void Bind()
        {
            weapon = grip = foregrip = rSocket = rArm = rFore = rHand = lArm = lFore = lHand = lGrip = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!weapon && t.name.StartsWith("BS01_Weapon_")) { weapon = t; continue; }               // the same node WeaponHold and FindWeapon take
                switch (t.name)
                {
                    case "Grip": grip = t; break;
                    case "Foregrip": foregrip = t; break;
                    case "RightHandWeapon": rSocket = t; break;                                         // the BS-01 palm socket
                    case "LeftHandGrip": lGrip = t; break;                                              // the BS-01 left fist centre
                    case "mixamorigRightArm": rArm = t; break;
                    case "mixamorigRightForeArm": rFore = t; break;
                    case "mixamorigRightHand": rHand = t; break;
                    case "mixamorigLeftArm": lArm = t; break;
                    case "mixamorigLeftForeArm": lFore = t; break;
                    case "mixamorigLeftHand": lHand = t; break;
                }
            }
            anim = GetComponentInChildren<Animator>();
            if (anim && anim.isHuman)
            {   // humanoid rigs: the bones from the avatar, whatever they are called
                var b = anim.GetBoneTransform(HumanBodyBones.RightUpperArm); if (b) rArm = b;
                b = anim.GetBoneTransform(HumanBodyBones.RightLowerArm); if (b) rFore = b;
                b = anim.GetBoneTransform(HumanBodyBones.RightHand); if (b) rHand = b;
                b = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); if (b) lArm = b;
                b = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm); if (b) lFore = b;
                b = anim.GetBoneTransform(HumanBodyBones.LeftHand); if (b) lHand = b;
            }
            hold = GetComponent<WeaponHold>();
            if (!rSocket) rSocket = rHand;
            ok = weapon && grip && rArm && rFore && rHand && lArm;
            if (!ok) return;
            gripLocal = weapon.InverseTransformPoint(grip.position);                                    // rigid children of the gun: fixed offsets
            foreLocal = foregrip ? weapon.InverseTransformPoint(foregrip.position) : gripLocal;
        }

        void LateUpdate()
        {
            if (!ok || !BoardingView.ElectroHatchGun || !weapon || !weapon.gameObject.activeInHierarchy) return;
            if (anim && !anim.enabled) return;
            if (hold && (hold.Suspended || !hold.enabled)) return;                                     // a sniped, flung body (BoardingView.Fling)
            var up = transform.up;
            var front = Vector3.ProjectOnPlane(-transform.forward, up);                                // robots face -z
            if (front.sqrMagnitude < 1e-6f) return;
            front.Normalize();
            var right = Vector3.Cross(up, front).normalized;                                          // his right side
            float k = Mathf.Abs(transform.lossyScale.y);
            var aim = AimDownDeg != 0f ? Quaternion.AngleAxis(AimDownDeg, right) * front : front;      // + = muzzle down (as WeaponHold's carry)
            var rot = Quaternion.LookRotation(-aim, up);                                               // the gun's -z (barrel) along the aim
            var mid = 0.5f * (lArm.position + rArm.position);                                          // the clip's shoulders of this frame
            var gripT = mid + up * (GripUp * k) + front * (GripFwd * k) + right * (GripSide * k);
            var sc = weapon.lossyScale;
            var pos = gripT - rot * Vector3.Scale(gripLocal, sc);
            var foreT = pos + rot * Vector3.Scale(foreLocal, sc);
            bool left = foregrip && lFore && lHand;
            for (int i = 0; i < IkPasses; i++)
            {
                TwoBone(rArm, rFore, rHand, gripT - (rSocket.position - rHand.position), rFore.position - up * (ElbowDown * k) + right * (RightElbowOut * k));
                if (left) TwoBone(lArm, lFore, lHand, foreT - (lGrip ? lGrip.position - lHand.position : Vector3.zero), lFore.position - up * (ElbowDown * k) - right * (LeftElbowOut * k));
            }
            weapon.SetPositionAndRotation(pos, rot);                                                   // last: the gun is a child of the right hand
            PosedFrames++;
        }

        /// <summary>Analytic two-bone IK (WeaponHold's): upper a, lower b, end c to target, elbow on the hint side.</summary>
        static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            float la = (b.position - a.position).magnitude, lb = (c.position - b.position).magnitude;
            var at = target - a.position; float d = Mathf.Clamp(at.magnitude, 0.01f, la + lb - 0.001f);
            var dir = at.normalized;
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2 * la * d), -1f, 1f), sinA = Mathf.Sqrt(1 - cosA * cosA);
            var hp = hint - a.position; var perp = hp - dir * Vector3.Dot(hp, dir);
            perp = perp.sqrMagnitude < 1e-6f ? Vector3.down : perp.normalized;
            var elbow = a.position + dir * (la * cosA) + perp * (la * sinA);
            a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + dir * d - b.position) * b.rotation;
        }
    }
}

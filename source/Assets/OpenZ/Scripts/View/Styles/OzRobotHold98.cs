using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Q = UnityEngine.Quaternion;
using V = UnityEngine.Vector3;

namespace OpenZ
{
    // Actor-relative shoulder and hand art for the revised robot meshes. The live
    // Animator, RobotLegIK, UnitAim and WeaponHold remain authoritative. Read their
    // resolved state after WeaponHold (80), before type details (85) and cheers (200).
    [DisallowMultipleComponent, DefaultExecutionOrder(82)]
    internal sealed class OzRobotHold98 : MonoBehaviour
    {
        const int Joints = 13, R = 12, L = 8, Prop = 13, Palm = 14, Drawn = 15, Count = 16;
        static readonly string[] Names = {
            "Spine","Spine1","Spine2","Neck","Head",
            "LeftShoulder","LeftArm","LeftForeArm","LeftHand",
            "RightShoulder","RightArm","RightForeArm","RightHand"
        };
        static readonly int[] Parent = { -1,0,1,2,3,2,5,6,7,2,9,10,11 };
        static readonly int Idle = Id("idle"), Shooting = Id("shooting"), AimUp = Id("aim_up"),
            Ready = Id("bazooka_idle"), HeavyAction = Id("bazooka_fire"), Prepare = Id("tough_prepare"),
            HeavyAim = Id("tough_aim"), UpAction = Id("up_shooting"), UpHeavy = Id("up_bazooka_fire"),
            Sit1 = Id("seated_driver"), Sit2 = Id("seated_gunner");
        static int Id(string name) => Animator.StringToHash(name);

        sealed class Sample
        {
            public readonly Q[] rot = new Q[Count];
            public V prop, support;
            public void Blend(Sample a, Sample b, float t)
            {
                for (int j = 0; j < Count; ++j) rot[j] = Q.Lerp(a.rot[j], b.rot[j], t);
                prop = V.Lerp(a.prop, b.prop, t);
                support = V.Lerp(a.support, b.support, t);
            }
        }

        sealed class Motion
        {
            readonly int end;
            readonly Q[] rot;
            readonly V[] prop, support;
            public readonly bool cheer;
            public Motion(BinaryReader reader, int key)
            {
                int n = reader.ReadUInt16();
                if (n < 2 || n > 256) throw new InvalidDataException("Invalid robot clip length.");
                end = n - 1;
                cheer = key == AimUp;
                rot = new Q[n * Count]; prop = new V[n]; support = new V[n];
                for (int i = 0; i < n; ++i)
                {
                    for (int j = 0; j < Count; ++j)
                    {
                        var q = new Q(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
                        q.x /= 32767f; q.y /= 32767f; q.z /= 32767f; q.w /= 32767f;
                        if (Mathf.Abs(1f - Q.Dot(q,q)) > .002f) throw new InvalidDataException("Invalid robot sample.");
                        rot[i * Count + j] = q.normalized;
                    }
                    prop[i] = Point(reader);
                    support[i] = Point(reader);
                }
            }
            static V Point(BinaryReader r) => new V(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * .0001f;
            public void Eval(Sample result, float phase)
            {
                float frame = Mathf.Clamp01(phase) * end;
                int a = Mathf.Min((int)frame, end - 1), b = a + 1;
                float t = frame - a;
                result.prop = V.Lerp(prop[a], prop[b], t);
                result.support = V.Lerp(support[a], support[b], t);
                for (int j = 0; j < Count; ++j)
                    result.rot[j] = Q.Lerp(rot[a * Count + j], rot[b * Count + j], t);
            }
        }

        // Per-type table, shared by both teams and every live instance. Immutable
        // after load. The caller only attaches after the matching skin was applied.
        sealed class Bank
        {
            public readonly Dictionary<int, Motion> clips = new Dictionary<int, Motion>(12);
            public readonly string actor;
            public Bank(string name, TextAsset data)
            {
                actor = name;
                using (var stream = new MemoryStream(data.bytes, false))
                using (var r = new BinaryReader(stream))
                {
                    if (r.ReadUInt32() != 0x32485A4F || r.ReadUInt16() != 1) throw new InvalidDataException("Unknown robot hold file.");
                    int n = r.ReadUInt16();
                    if (n < 1 || n > 24 || r.ReadString() != actor) throw new InvalidDataException("Wrong character.");
                    for (int i = 0; i < n; ++i)
                    {
                        int key = Id(r.ReadString());
                        clips.Add(key, new Motion(r, key));
                    }
                    if (stream.Position != stream.Length || !clips.ContainsKey(Idle) || !clips.ContainsKey(Shooting))
                        throw new InvalidDataException("Incomplete robot hold file.");
                }
            }
        }

        static readonly Dictionary<string, Bank> cache = new Dictionary<string, Bank>(6, StringComparer.OrdinalIgnoreCase);
        static Bank Load(string type)
        {
            if (string.IsNullOrEmpty(type)) return null;
            if (cache.TryGetValue(type, out var existing)) return existing;
            string name;
            switch (type.ToLowerInvariant())
            {
                case "grunt": name = "Grunt"; break;
                case "psycho": name = "Psycho"; break;
                case "tough": name = "Tough"; break;
                case "sniper": name = "Sniper"; break;
                case "laser": name = "Laser"; break;
                case "pyro": name = "Pyro"; break;
                default: return null;
            }
            Bank bank = null;
            try
            {
                var asset = Resources.Load<TextAsset>("OpenZ/RobotV2/Hold/" + name);
                if (!asset) throw new FileNotFoundException(name);
                bank = new Bank(name, asset);
            }
            catch (Exception e)
            {
                Debug.LogError("[OpenZ] Cannot read the revised " + name + " hand pose. " + e.Message);
            }
            cache[type] = bank;
            return bank;
        }

        internal static void Attach(GameObject robot, string type)
        {
            if (!robot) return;
            var component = robot.GetComponent<OzRobotHold98>();
            if (component) component.enabled = false;
            var hold = robot.GetComponent<WeaponHold>();
            var view = robot.GetComponent<UnitView>();
            if (!hold || (view && view.Obj != null && view.Obj.IsHero)) return;
            var data = Load(type);
            if (data == null) return;
            if (!component) component = robot.AddComponent<OzRobotHold98>();
            component.enabled = false;
            component.enabled = component.Bind(view, hold, data);
            if (!component.enabled) Debug.LogWarning("[OpenZ] No matching " + data.actor + " grip rig on " + robot.name);
        }
        internal static void Detach(GameObject robot)
        {
            if (robot && robot.TryGetComponent<OzRobotHold98>(out var c)) c.enabled = false;
        }

        readonly Transform[] bone = new Transform[Joints];
        readonly Q[] before = new Q[Joints], after = new Q[Joints];
        readonly Sample first = new Sample(), second = new Sample(), overlay = new Sample(), upper = new Sample();
        Bank bank;
        UnitView view;
        Animator anim;
        WeaponHold hold;
        UnitAim aim;
        Transform prop;
        bool written, leftOn, heavy;
        internal int LastWrittenFrame { get; private set; } = -1;
        internal bool ReadyForPose => bank != null && isActiveAndEnabled && prop;
        Q initialProp, lastProp;
        V initialPos, lastPos;
        float aimWeight;
        int sampled = -1;
        Q heldFrame;
        Q wristSeat=Q.identity,requestedFrame=Q.identity;
        float switchTime,switchBlend;
        float easeLeft;
        bool trackingBefore, walkingBefore;

                                                                           
                                                                             
                                                                            
        Q FollowFrame(Q delta,Q root,bool reset,bool tracking,float dt,float salute)
        {
            bool going=view && view.Obj!=null && view.Obj.IsMoving;
            Q target=(delta*root).normalized;
            // Align immediately for a live target. If the last shot ends tracking,
            // let both the chest and weapon come back together through the flash.
            // Predicted fire can transfer to another unit without ever leaving
            // tracking. Bound the short hand-off on both shoulders and wrists.
            bool cut=reset || dt>.12f || salute>.001f || !view;
            bool fired=tracking && view && Time.time-view.LastFireAt<.105f;
            if(cut || !tracking || fired) switchTime=0;
            else if(trackingBefore && Mathf.Abs(Q.Dot(requestedFrame,target))<.996195f)
                switchTime=.079f;
            requestedFrame=target;
            // A barrel can fire midway through the walking-to-braced blend.
            // At this small remaining angle the wrist can seat the bore on
            // this frame while the shoulders finish their existing motion.
            bool settling=fired && easeLeft>0 && bank.actor=="Psycho" &&
                Mathf.Abs(Q.Dot(heldFrame,target))>.98481f;
            if(cut || (fired && !settling))
                easeLeft=0f;
            else if(tracking!=trackingBefore || going!=walkingBefore)
                easeLeft=.167f;
            trackingBefore=tracking;
            walkingBefore=going;
            switchBlend=1f;
            if(switchTime>0f)
            {
                switchTime=Mathf.Max(0,switchTime-dt);
                float left=switchTime/.079f;
                switchBlend=left>0f ? 1f-Mathf.Exp(-dt/(.034f*left*left+.005f)) : 1f;
                heldFrame=Q.Slerp(heldFrame,target,switchBlend);
                easeLeft=0;
                return heldFrame*Q.Inverse(root);
            }
            if(easeLeft<=0f){heldFrame=target;return delta;}
            // Ease the first update more than the following ones. Track the
            // latest pose throughout and meet it with zero residual offset.
            easeLeft=Mathf.Max(0f,easeLeft-dt);
            float remaining=easeLeft/.167f;
            float fraction=1f-Mathf.Exp(-dt/(.078f*remaining*remaining+.006f));
            heldFrame=easeLeft>0f?Q.Slerp(heldFrame,target,fraction):target;
            return heldFrame*Q.Inverse(root);
        }
        bool Bind(UnitView v, WeaponHold h, Bank data)
        {
            bank = data; view = v; hold = h; aim = GetComponent<UnitAim>();
            anim = GetComponentInChildren<Animator>(true);
            if (!anim || !anim.avatar || !anim.avatar.isHuman) return false;
            SkinnedMeshRenderer body = null;
            foreach (var renderer in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name == "BS01_Body") { body = renderer; break; }
                if (!body && renderer.rootBone && renderer.rootBone.name == "mixamorigHips") body = renderer;
            }
            if (!body) return false;
            Transform[] bones = body.bones;
            for (int i = 0; i < Joints; ++i)
            {
                string name = "mixamorig" + Names[i];
                Transform joint = null;
                for (int j = 0; j < bones.Length; ++j)
                    if (bones[j] && bones[j].name == name) { joint = bones[j]; break; }
                if (!joint || (i > 0 && joint.parent != bone[Parent[i]])) return false;
                bone[i] = joint;
            }
            prop = null;
            string visual = "BS01_Weapon_" + data.actor;
            // Each authored prop has a same-name child render mesh. Move its
            // outer grip wrapper (the same node as WeaponHold), never the mesh.
            var wrappers = bone[R].GetComponentsInChildren<Transform>(true);
            foreach (var t in wrappers) if (t.name == visual) { prop = t; break; }
            if (!prop) return false;
            heavy = data.actor == "Tough";
            leftOn = !heavy && data.actor != "Laser";
            written = false; sampled = -1; LastWrittenFrame = -1; aimWeight = 0f;
            return true;
        }

        void OnDisable()
        {
            // Recover only transforms which are still ours. An Animator, driver
            // transition or ragdoll may already have taken over since last draw.
            if (!written) return;
            written = false;
            for (int i = 0; i < Joints; ++i)
                if (bone[i] && Mathf.Abs(Q.Dot(bone[i].localRotation, after[i])) > .999999f)
                    bone[i].localRotation = before[i];
            if (prop && Mathf.Abs(Q.Dot(prop.localRotation, lastProp)) > .999999f &&
                (prop.localPosition - lastPos).sqrMagnitude < 1e-10f)
                prop.SetLocalPositionAndRotation(initialPos, initialProp);
        }
        // Only clips with an authored upper-body counterpart are touched. Native
        // down/up, ladder, boarding, grenade, blast and ragdoll states keep control.
        void SampleTime(Motion track, int key, Sample dst, float phase, bool loop)
        {
            // A short, non-looping action can also be played as a repeating
            // burst. Close its last interpolation interval in that case.
            if (loop && key == Shooting && (bank.actor == "Grunt" || bank.actor == "Laser"))
            {
                float t = phase * 5f;
                if (t <= 4f) track.Eval(dst, t * .25f);
                else { track.Eval(dst, 1f); track.Eval(seam, 0f); dst.Blend(dst,seam,t - 4f); }
            }
            else track.Eval(dst,phase);
        }
        readonly Sample seam = new Sample();

        bool Read(AnimatorStateInfo state, Sample dst, out float salute)
        {
            int key = state.shortNameHash;
            float t = state.loop ? Mathf.Repeat(state.normalizedTime, 1f) : Mathf.Clamp01(state.normalizedTime);
            salute = 0f;
            if (heavy && key == Prepare)
            {
                bank.clips[Ready].Eval(dst, 0f);
                bank.clips[HeavyAim].Eval(upper, 0f);
                dst.Blend(dst, upper, Mathf.SmoothStep(0f,1f,t / .74f));
                return true;
            }
            if (!bank.clips.TryGetValue(key, out var motion)) return false;
            SampleTime(motion,key,dst,t,state.loop);
            if (motion.cheer) salute = 1f;
            return true;
        }

        static bool Seated(AnimatorStateInfo state) => state.shortNameHash == Sit1 || state.shortNameHash == Sit2;
        static float BlendTime(Animator animator, int layer) =>
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(animator.GetAnimatorTransitionInfo(layer).normalizedTime));

        bool ReadOverlay(AnimatorStateInfo state, Sample dst)
        {
            int key = state.shortNameHash;
            if (key == UpHeavy && heavy) key = HeavyAction;
            else if (key == UpAction) key = Shooting;
            else return false;
            float phase = state.loop ? Mathf.Repeat(state.normalizedTime, 1f) : Mathf.Clamp01(state.normalizedTime);
            if (!bank.clips.TryGetValue(key, out var track)) return false;
            SampleTime(track,key,dst,phase,state.loop);
            return true;
        }
        void MixOverlay(float weight)
        {
            if (weight <= .001f || anim.layerCount < 2) return;
            weight *= anim.GetLayerWeight(1);
            if (weight <= .001f) return;
            bool a = ReadOverlay(anim.GetCurrentAnimatorStateInfo(1), upper);
            bool transition = anim.IsInTransition(1);
            bool b = transition && ReadOverlay(anim.GetNextAnimatorStateInfo(1), overlay);
            if (!a && !b) return; // quiet walk already includes its own carried pose
            float t = transition ? BlendTime(anim, 1) : 0f;
            if (a && b) upper.Blend(upper, overlay, t);
            else weight *= a ? 1f - t : t;
            first.Blend(first, a ? upper : overlay, weight);
        }

        void LateUpdate()
        {
            if (!hold || !hold.isActiveAndEnabled || hold.Suspended || !anim || !anim.isActiveAndEnabled ||
                !anim.isInitialized || anim.layerCount == 0 || !prop || !prop.gameObject.activeInHierarchy ||
                // A fatal round can be in flight after simulation death. Keep
                // the grip that was already on screen until the visual hit.
                (view && (view.Dying || (view.Obj != null && (view.Obj.IsHero ||
                    (view.Obj.Destroyed && (LastWrittenFrame<Time.frameCount-1 || view.ReactingAny)))))) ||
                OzFarUnits.UnseenBodyOf(view) || (OzFarUnits.On && OzFarUnits.SkipPose(view))) return;
            if (sampled == Time.frameCount) return;
            var a = anim.GetCurrentAnimatorStateInfo(0);
            bool changing = anim.IsInTransition(0);
            var b = changing ? anim.GetNextAnimatorStateInfo(0) : default;
            if (Seated(a) || (changing && Seated(b))) return;

            bool hasA = Read(a, first, out float salute);
            float saluteB = 0f;
            bool hasB = changing && Read(b, second, out saluteB);
            if (!hasA && !hasB) return;
            float t = changing ? BlendTime(anim, 0) : 0f;
            float weight = hasA && hasB ? 1f : hasA ? 1f - t : t;
            if (weight < .0001f) return;
            if (hasB) first.Blend(hasA ? first : second, second, hasA ? t : 1f);
            salute = Mathf.Lerp(salute, saluteB, t);
            MixOverlay(1f - salute);

            // The unaltered live aim already includes yaw, elevation, kick,
            // recovery and sway. Retain the loose carry only out of combat.
            Q root = transform.rotation, sight = prop.rotation;
            // A unit is constructed before its optional UnitAim in UnitView.Bind.
            if (!aim && view) TryGetComponent(out aim);
            bool tracking = aim && aim.isActiveAndEnabled && aim.BeginAimPose();
            float dt = Time.deltaTime;
            bool reset = sampled < 0 || Time.frameCount - sampled > 2;
            if (reset) aimWeight = tracking ? 1f : 0f;
            else aimWeight = Mathf.MoveTowards(aimWeight, tracking ? 1f : 0f, dt * (tracking ? 13f : 5f));
            sampled = Time.frameCount;
            Q rest = root * Q.AngleAxis(-4f, V.right);
            Q delta = sight * Q.Inverse(rest);
            if (heavy || aimWeight > .0001f)
            {
                // Compute the exact post-blend chain. Lerp of an independently
                // sampled world quaternion can be off during a fast cross-fade.
                Q[] q = first.rot;
                Q drawn = root * q[0] * q[1] * q[2] * q[9] * q[10] * q[11] * q[R] * q[Prop];
                Q alignment = sight * Q.Inverse(drawn);
                delta = heavy ? alignment : Q.Slerp(tracking ? Q.identity : delta, alignment, aimWeight);
            }
            if (salute > .0001f) delta = Q.Slerp(delta, Q.identity, salute);
            delta = FollowFrame(delta,root,reset,tracking,dt,salute);

            // Pivots remain on their native bones. Never translate a limb, the
            // torso, pelvis or feet. Interpolate on the drawn clip clock.
            initialPos = prop.localPosition;
            initialProp = prop.localRotation;
            for (int j = 0; j < Joints; ++j) before[j] = bone[j].localRotation;
            var targetSpine = (Q.Inverse(bone[0].parent.rotation) * delta * root * first.rot[0]).normalized;
            // For a high look, lift the arms instead of tipping the whole torso
            // backwards. The shoulder joints share a line through the upper chest.
            // Opposing turns about that line leave both wrist offsets unchanged.
            if (aimWeight > .0001f && salute < .9999f &&
                (bank.actor == "Grunt" || bank.actor == "Psycho"))
            {
                Q worldSpine = delta * root * first.rot[0];
                V span = (bone[9].localPosition - bone[5].localPosition).normalized;
                V axis = worldSpine * first.rot[1] * first.rot[2] * span;
                V up = root * V.up;
                V from = V.ProjectOnPlane(delta * up, axis), to = V.ProjectOnPlane(up, axis);
                if (from.sqrMagnitude > .01f && to.sqrMagnitude > .01f)
                {
                    float excess = V.SignedAngle(from,to,axis) - 12f;
                    if (excess > 0f)
                    {
                        float bend = Mathf.Min(36f, excess * excess / (excess + 3f)) * aimWeight * (1f - salute);
                        targetSpine = (Q.Inverse(bone[0].parent.rotation) * Q.AngleAxis(bend,axis) * worldSpine).normalized;
                        Q turn = Q.AngleAxis(-bend,span);
                        first.rot[5] = (turn * first.rot[5]).normalized;
                        first.rot[9] = (turn * first.rot[9]).normalized;
                    }
                }
            }
            for (int j = 0; j < Joints; ++j)
            {
                Q target = j == 0 ? targetSpine : first.rot[j];
                after[j] = weight >= .99999f ? target : Q.Slerp(before[j], target, weight);
                bone[j].localRotation = after[j];
            }

            // Right wrist owns the visible prop. The palm marker (an art offset
            // independent of the legacy grip names) then guides the other hand.
            // This order also follows scaled parents in the original prefab.
            var wrist = bone[R];
            Q display = wrist.rotation * first.rot[Prop];
            if (tracking && (bank.actor == "Psycho" || bank.actor == "Pyro") && salute < .001f && aim.TryBoreTarget(out V boreTarget))
            {
                // The authored case hangs twelve degrees below its bores. Correct
                // the wrist before solving the support hand. Iterate for the offset
                // between the wrist pivot and the centre of the six barrel tips.
                Q old = wrist.rotation;
                V offset = wrist.TransformPoint(first.prop) - wrist.position;
                bool burner=bank.actor=="Pyro";
                V tip = display * V.Scale(burner?OzRobotStyle.PyroTip:OzPsychoGun.Tip, prop.lossyScale);
                V barrel = display * (burner?V.back:OzPsychoGun.Bore * V.back);
                Q change = Q.identity;
                for (int pass = 0; pass < 3; pass++)
                {
                    V to = boreTarget - wrist.position - change * (offset + tip);
                    if (to.sqrMagnitude < .04f || V.Dot(to,barrel) <= 0f) break;
                    change = Q.RotateTowards(Q.identity,Q.FromToRotation(barrel,to),22f);
                }
                Q seat = Q.Slerp(Q.identity,change,aimWeight*weight);
                if(switchBlend<1f) seat=Q.Slerp(old*wristSeat*Q.Inverse(old),seat,switchBlend);
                wrist.rotation = seat * old;
                wristSeat=Q.Inverse(old)*wrist.rotation;
                after[R] = wrist.localRotation;
                display = seat * display;
            }
            else if (!tracking && easeLeft>0 && aimWeight>0 &&
                     (bank.actor=="Psycho" || bank.actor=="Pyro"))
            {
                // Return the local sight correction with the shoulders rather
                // than twisting the gun and the supporting glove off in a frame.
                float remain=easeLeft/.167f;
                wristSeat=Q.Slerp(Q.identity,wristSeat,Mathf.Exp(-dt/(.078f*remain*remain+.006f)));
                wrist.rotation=wrist.rotation*wristSeat;
                after[R]=wrist.localRotation;
                display=wrist.rotation*first.rot[Prop];
            }
            else wristSeat=Q.identity;
            V point = wrist.TransformPoint(first.prop);
            if (heavy)
            {
                // The old pivot is at the centre of a narrow dark detail. Bring the
                // glove up to the silhouette, keeping the carried object on the shoulder.
                // Work in the prop frame so the support follows every pitch and turn.
                V lift = first.rot[Prop] * new V(0f, .039f, -.014f) * weight;
                V recoil = WeaponsV2.HoldKick(hold, -(sight * V.forward));
                Q wristRot = wrist.rotation;
                Bend(10, wrist.TransformPoint(lift) + recoil);
                wrist.rotation = wristRot;
                after[R] = wrist.localRotation;
                // This sample is rebuilt on every update. Never change the shared bank.
                first.prop -= lift;
                point = wrist.TransformPoint(first.prop);
            }
            if (weight < .99999f)
            {
                // Both transforms share this parent. Blend the two local offsets
                // instead of detaching the prop into world space during a cut.
                Q rot = Q.Inverse(prop.parent.rotation) * display;
                V pos = prop.parent.InverseTransformPoint(point);
                prop.SetLocalPositionAndRotation(V.Lerp(initialPos,pos,weight), Q.Slerp(initialProp,rot,weight));
            }
            else prop.SetPositionAndRotation(point,display);
            lastProp = prop.localRotation;
            lastPos = prop.localPosition;

            if (leftOn && weight > .001f)
            {
                V support = prop.TransformPoint(first.support);
                Q glove = prop.rotation * first.rot[Palm];
                if (weight < .99999f)
                {
                    support = V.Lerp(bone[L].position, support, weight);
                    glove = Q.Slerp(bone[L].rotation, glove, weight);
                }
                Bend(6, support);
                bone[L].rotation = glove;
                after[L] = bone[L].localRotation;
            }
            written = true;
            LastWrittenFrame = Time.frameCount;
        }

        // Translate only the *target*. Follow with two rigid links in the authored
        // elbow plane. Ordinary full-weight frames early out below half a millimetre.
        void Bend(int arm, V goal)
        {
            Transform a = bone[arm], b = bone[arm+1], c = bone[arm+2];
            V w = c.position;
            if ((w - goal).sqrMagnitude <= .00000025f) return;
            V start = a.position, elbow = b.position;
            V to = goal - start, u = elbow - start, f = w - elbow;
            float reach = to.magnitude, l1 = u.magnitude, l2 = f.magnitude;
            if (reach < .0001f || l1 < .0001f || l2 < .0001f) return;
            var dir = to / reach;
            var pole = u - dir * V.Dot(dir, u);
            if (pole.sqrMagnitude < 1e-8f) return;
            float d = Mathf.Clamp(reach, Mathf.Abs(l1-l2)+.0001f, l1+l2-.0001f);
            float along = (l1*l1 + d*d - l2*l2) / (2f*d);
            V pivot = dir * along + pole.normalized * Mathf.Sqrt(Mathf.Max(0f,l1*l1 - along*along));
            Q q = Q.FromToRotation(u,pivot);
            a.rotation = q * a.rotation;
            b.rotation = Q.FromToRotation(q * f,dir * d - pivot) * b.rotation;
            after[arm] = a.localRotation;
            after[arm+1] = b.localRotation;
        }
    }
}

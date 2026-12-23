using System;
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    public sealed partial class OzL16LoungerSet
    {
        // Use the authored two-person lounge kit without claiming L16's ending or window.
        internal void DesertSet(Vector3 at, float gap)
        {
            scene = "L01";
            buildTried = true;
            built = Build();
            if (!built) throw new InvalidOperationException("The L01 seats are unavailable");
            Arrange(gap, false, at, Quaternion.identity);
            foreach (var pair in pieces)
                if (pieceDefs[pair.Key].kind != "lounger") pair.Value.gameObject.SetActive(false);
            if (cam) cam.enabled = false;
        }
    }

    public sealed partial class OzL01Film
    {
        OzL16LoungerSet set;
        readonly Player[] players = new Player[2];

        sealed class Player
        {
            public Transform walker, spine;
            public Transform head,can,jaw;
            public Quaternion baseSpine,baseHead;
            public float sole;
            public Vector3 eyeForward;
            public OzHeroLegs.Program walk,stand;
            public readonly Transform[] legs = new Transform[9];
            public readonly Quaternion[] pose = new Quaternion[9];
            public Arm grasp,free;
            public Transform lastDrink;
            public Pose lastGrip, presented;
            public float gripClock;
            public OzL16LoungerSet.Robot seated;
            public readonly Arm[] arms = new Arm[2];
        }
        sealed class Arm
        {
            readonly Transform upper, fore, hand;
            readonly float outward;
            public Arm(Transform root, string side)
            {
                upper = L16AnimalKit.Find(root, side + "Arm");
                fore = L16AnimalKit.Find(root, side + "ForeArm");
                hand = L16AnimalKit.Find(root, side + "Hand");
                if (!upper || !fore || !hand) throw new InvalidOperationException("Missing lounge arm chain " + side);
                outward = side == "Left" ? 1f : -1f;
                restA = upper.localRotation;
                restB = fore.localRotation;
                restHand = hand.localRotation;
            }
            readonly Quaternion restA,restB,restHand;
            // The drink follows a relaxed two-link carry. Roll the forearm about its own
            // axis before making the small final wrist pitch. Forcing a world yaw on the
            // palm instead would twist the glove backwards as the robot turns.
            public void Carry(Transform can, Quaternion face, float swing, float sway, float tuck, float lower)
            {
                upper.localRotation=restA;
                fore.localRotation=restB;
                hand.localRotation=restHand;
                // Bring Brad's can across his own chest as he clears the hatch. The
                // camera sees Alan's face just below this elbow during his first line.
                var elbow=face*new Vector3(outward*(.16f-.14f*tuck-.22f*lower),-1f,
                    .04f+.105f*swing-.17f*lower);
                var wrist=face*new Vector3(-outward*(.21f+.075f*tuck+.59f*lower),
                    .12f+.075f*sway-.494f*lower,-1f+.24f*lower);
                upper.rotation=Quaternion.FromToRotation(fore.position-upper.position,elbow)*upper.rotation;
                fore.rotation=Quaternion.FromToRotation(hand.position-fore.position,wrist)*fore.rotation;
                var axis=wrist.normalized;
                var up=Quaternion.AngleAxis(4f*sway-17f*lower,face*Vector3.right)*Vector3.up;
                float roll=Vector3.SignedAngle(Vector3.ProjectOnPlane(can.forward,axis),
                                               Vector3.ProjectOnPlane(up,axis),axis);
                fore.rotation=Quaternion.AngleAxis(roll,axis)*fore.rotation;
                hand.rotation=Quaternion.FromToRotation(can.forward,up)*hand.rotation;
            }

            // The open hand swings from the shoulder. Blend the joints, never a straight
            // interpolation of the palm through the chest on the way up to his temple.
            public void Loose(Quaternion face, float swing, Vector3 temple, float scratch)
            {
                upper.localRotation=restA;
                fore.localRotation=restB;
                hand.localRotation=restHand;
                Vector3 down=face*new Vector3(outward*.18f,-1f,.12f+.24f*swing);
                upper.rotation=Quaternion.FromToRotation(fore.position-upper.position,down)*upper.rotation;
                fore.rotation=Quaternion.FromToRotation(hand.position-fore.position,
                    face*new Vector3(-outward*.045f,-1f,-.21f+.24f*swing))*fore.rotation;
                if(scratch<=0f)return;
                var q0=upper.localRotation; var q1=fore.localRotation; var q2=hand.localRotation;
                Gesture(temple,face,1f);
                upper.localRotation=Quaternion.Slerp(q0,upper.localRotation,scratch);
                fore.localRotation=Quaternion.Slerp(q1,fore.localRotation,scratch);
                hand.localRotation=Quaternion.Slerp(q2,hand.localRotation,scratch);
            }


            public void Reach(Vector3 target, Quaternion face, Quaternion grip)
            {
                upper.localRotation = restA; fore.localRotation = restB; hand.localRotation = restHand;
                var ray = target - upper.position;
                float a = Vector3.Distance(upper.position,fore.position), b = Vector3.Distance(hand.position,fore.position);
                float d = Mathf.Clamp(ray.magnitude,Mathf.Abs(a-b)+.002f,a+b-.002f);
                var axis = ray.normalized;
                var pole = Vector3.ProjectOnPlane(face*new Vector3(outward*.68f,-.41f,.84f),axis).normalized;
                float u = (a*a+d*d-b*b)/(2*d);
                var bend = axis*u + pole*Mathf.Sqrt(Mathf.Max(0,a*a-u*u));
                upper.rotation = Quaternion.FromToRotation(fore.position-upper.position,bend)*upper.rotation;
                fore.rotation = Quaternion.FromToRotation(hand.position-fore.position,upper.position+axis*d-fore.position)*fore.rotation;
                hand.rotation = grip;
            }
            public void Gesture(Vector3 target,Quaternion face,float contact)
            {
                Reach(target,face,Quaternion.identity);
                hand.localRotation = restHand;
                var fingers = hand.Find("HAND_R");
                if (!fingers || contact <= 0f) return;
                Vector3 touch = face*new Vector3(.125f,.073f,-.025f);
                var delta = Quaternion.FromToRotation(fingers.position-hand.position,touch);
                hand.rotation = Quaternion.Slerp(Quaternion.identity,delta,contact) * hand.rotation;
            }
            // Rotate the rig after the clip evaluates. Keep the elbow bent, and keep the grasp
            // and the drink parented to the same animated hand through the entire recoil.
            public void RestDrink(float weight)
            {
                if (weight <= 0f) return;
                // Lower the elbow arc while preserving the original can, palm and finger orientation.
                Quaternion grip = hand.rotation;
                Vector3 v = hand.position - fore.position;
                fore.rotation = Quaternion.FromToRotation(v, v - Vector3.up * (.20f * weight)) * fore.rotation;
                hand.rotation = grip;
            }
// Match directions along the two links instead of forcing an upright can
            // against a vertical forearm. Brad keeps a bent elbow and a free wrist.
            public void Startle(float lift, float follow, bool holding, float splay)
            {
                if (lift<=0f && follow<=0f) return;
                Vector3 reach=hand.position-fore.position;
                Quaternion grip=hand.rotation, elbow=fore.rotation;
                Vector3 elbowDir=holding ? new Vector3(-.84f,.47f,-.21f)
                    : new Vector3(outward*.73f,.57f,Mathf.Lerp(-.28f,.60f,splay));
                upper.rotation=Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(fore.position-upper.position,elbowDir),lift)*upper.rotation;
                if (holding)
                {
                    Vector3 raised=new Vector3(.15f,.39f,-1f);
                    var arc=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(reach,raised),follow);
                    fore.rotation=arc*elbow;
                    hand.rotation=Quaternion.Slerp(Quaternion.identity,arc,.32f)*grip;
                    return;
                }
                Vector3 open=new Vector3(outward*.12f,1f,Mathf.Lerp(-.17f,.50f,splay));
                fore.rotation=Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(hand.position-fore.position,open),follow)*fore.rotation;
                hand.localRotation=Quaternion.Slerp(hand.localRotation,restHand,follow);
            }

            // The fallen drink is just beyond normal seated reach. Let Alan lean
            // forward from the hips, shifting his weight only the last few cm.
            public void PickUp(Transform hips, Transform can, Vector3 socket, Vector3 centre, float blend)
            {
                if (blend<=0f) return;
                Vector3 palm=hand.position-can.position-can.rotation*socket;
                var axis=Vector3.right;
                var align=Quaternion.FromToRotation(can.forward,axis);
                var along=Vector3.ProjectOnPlane(upper.position-centre,axis);
                var twist=Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(align*palm,axis),along,axis),axis);
                var rotation=twist*align;
                var at=centre+rotation*palm;
                var delta=at-upper.position;
                float length=Vector3.Distance(upper.position,fore.position)+Vector3.Distance(fore.position,hand.position);
                hips.position+=delta.normalized*(Mathf.Clamp(delta.magnitude-length+.012f,0f,.26f)*blend);
                var a=upper.localRotation; var b=fore.localRotation; var c=hand.localRotation;
                Reach(at,Quaternion.identity,rotation*hand.rotation);
                upper.localRotation=Quaternion.Slerp(a,upper.localRotation,blend);
                fore.localRotation=Quaternion.Slerp(b,fore.localRotation,blend);
                hand.localRotation=Quaternion.Slerp(c,hand.localRotation,blend);
            }

            // An underhand cast from the inside arm. Turn the glove with the
            // forearm, so its original grip on the rim survives the wrist flick.
            public void Cast(float t, float weight)
            {
                if (weight<=0f) return;
                float draw=Ease(-.50f,-.22f,t);
                float flick=Ease(-.215f,.135f,t);
                var elbow=new Vector3(outward*(.54f+.18f*draw-.44f*flick),-1f+.95f*flick,-.40f+.24f*draw-.78f*flick);
                var wrist=new Vector3(outward*(-.04f+.14f*draw-.65f*flick),.30f-.29f*draw+.72f*flick,-1f);
                var aim=Quaternion.FromToRotation(hand.position-fore.position,wrist)*fore.rotation;
                upper.rotation=Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(fore.position-upper.position,elbow),weight)*upper.rotation;
                fore.rotation=Quaternion.Slerp(fore.rotation,aim,weight);
                Lap(Ease(.17f,.74f,t),-.04f+.04f*Mathf.Sin(3f*t));
            }

            public void Shrug(float amount)
            {
                var reach=hand.position-fore.position;
                fore.rotation=Quaternion.FromToRotation(reach,reach+Vector3.up*(.15f*amount))*fore.rotation;
            }

            // After the flinch, fold the elbows in. The open fingers come to rest
            // just above the thighs, not out to the sides at shoulder height.
            public void Lap(float weight, float shift)
            {
                if (weight<=0f) return;
                Vector3 elbow=new Vector3(outward*.39f,-1f,-.25f);
                Vector3 wrist=new Vector3(-outward*.34f,-.30f+shift,-1f);
                upper.rotation=Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(fore.position-upper.position,elbow),weight)*upper.rotation;
                fore.rotation=Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(hand.position-fore.position,wrist),weight)*fore.rotation;
                hand.localRotation=Quaternion.Slerp(hand.localRotation,restHand,weight);
            }
        }

        void BuildActors()
        {
            var seats = new GameObject("Holiday chairs");
            seats.transform.SetParent(transform, false);
            set = seats.AddComponent<OzL16LoungerSet>();
            set.DesertSet(chairs, 2f);
            for (int i = 0; i < 2; i++)
            {
                string who = i == 0 ? "alan" : "brad";
                var p = players[i] = new Player { seated = set.Find(who) };
                if (p.seated == null || !p.seated.gripOk) throw new InvalidOperationException("Missing seated rig for " + who);
                p.arms[0] = new Arm(p.seated.root, "Left");
                p.arms[1] = new Arm(p.seated.root, "Right");
                p.eyeForward=p.seated.head.InverseTransformDirection(-p.seated.root.forward);
                BuildWalker(p,who,i);
                Clip(i, i == 0 ? "lie_can_loop" : "end_lie_can_loop", 0);
                p.seated.graph.Evaluate(0);
                p.seated.root.gameObject.SetActive(false);

            }
            set.Root.gameObject.SetActive(false);
            LoadBay();
            PrepareSpill();
        }

        void Clip(int i, string name, float fade = 0.15f)
        {
            if (!set.Play(players[i].seated, name, fade))
                throw new InvalidOperationException("L01 missing clip " + name);
        }

        // Copy the standing L16 skeleton before its first recline pose. This preserves the
        // actual Rocket Fuel mesh, grip morph, calibrated socket and per-hero scale.
        void BuildWalker(Player p, string who, int i)
        {
            var r = p.seated;
            var w = p.walker = Instantiate(r.root, transform, false);
            w.name = "Egress_" + who;
            // Keep the entire walkout at the same scale, including foot height and stride.
            w.localScale = Vector3.one * (.92f*r.root.lossyScale.x);
            var anim = w.GetComponentInChildren<Animator>(true);
            if (anim) anim.enabled = false;  // no grunt retargeting on these skeletons
            foreach (var col in w.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var render in w.GetComponentsInChildren<Renderer>(true))
            {
                render.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                if (render is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            }
            Transform Joint(string key)
            {
                var joint = L16AnimalKit.Find(w,key);
                if (!joint) throw new InvalidOperationException("Missing " + who + " egress joint " + key);
                return joint;
            }
            var gait = OzHeroLegs.Load(who);
            p.walk = gait.Find("walk"); p.stand = gait.Find("stand");
            if (p.walk == null || p.stand == null || p.walk.NBones != 9 || p.stand.NBones != 9)
                throw new InvalidOperationException("Missing " + who + " egress legs");
            for (int b=0;b<9;b++) p.legs[b] = Joint(gait.Bones[b]);
            p.sole = gait.J.soleLift - gait.J.soleY*w.lossyScale.y;
            p.spine = Joint("Spine02"); p.head = Joint("Head");
            p.baseSpine = p.spine.localRotation; p.baseHead = p.head.localRotation;
            p.grasp = new Arm(w, i == 0 ? "Left" : "Right");
            p.free = new Arm(w, i == 0 ? "Right" : "Left");
            var body = Joint(r.def.bodyNode).GetComponent<SkinnedMeshRenderer>();
            if (!body || r.grip[i] < 0) throw new InvalidOperationException("No grip morph for " + who);
            body.SetBlendShapeWeight(r.grip[i], 100f);
            for (int k=0;k<2;k++)
            {
                var item = L16AnimalKit.Find(w,k == 0 ? "FUEL_CAN" : "FUEL_CAN_R");
                if (item) item.gameObject.SetActive(i == k);
            }
            p.can = Joint(r.seat[i].node);
            p.jaw = Joint("MOUTH");
            // Resolve the fitted seat again after disabling the source Animator.
            var seat = r.seat[i];
            p.can.SetLocalPositionAndRotation(new Vector3(seat.px,seat.py,seat.pz),
                new Quaternion(seat.qx,seat.qy,seat.qz,seat.qw));
            w.gameObject.SetActive(false);
        }

        // All poses depend on the film clock. A slow machine, a pause and a fixed-step
        // recording get the same gait and the same planted final step.
        void Walk(int i)
        {
            float t = now - Exit - i * .92f;
            var p = players[i];
            var w = p.walker;
            if (!w.gameObject.activeSelf) w.gameObject.SetActive(true);
            float side = i == 0 ? -1f : 1f;
            Vector3 a = ramp.AislePoint(-1,0), sill = ramp.RampPoint(0,0), tip = ramp.RampPoint(1,0);
            Vector3 delta = ship.right * (i == 0 ? -1.26f : 1f) - ship.forward * (i == 0 ? 1.64f : 1.18f);
            float exitA = i==0 ? .51f : .45f, endDeck = i==0 ? 2.45f : 2.31f;
            float stop = i==0 ? 4.07f : 3.78f;
            float u = U(0,exitA,t), v = U(exitA,endDeck,t);
            // Leave the ramp along its centre. Ease into the splayed final step,
            // slowing to zero only on the last quarter of the ground leg.
            float s = U(endDeck,stop,t);
            float q = (s < .75f ? s : s - 2f*(s-.75f)*(s-.75f)) / .875f;
            Vector3 pt = t < exitA ? Vector3.Lerp(a,sill,u) : Vector3.Lerp(sill,tip,v);
            // The door starts shut with both travellers already in the lit aisle.
            // Track the first step inside the aisle, preserving the existing sill crossing.
            if (t < 0f)
            {
                float back = -t;
                float distance = Vector3.Distance(a,sill)/exitA;
                if (back > .47f) distance *= .47f + (back-.47f)*.76f;
                else distance *= back;
                pt = a + ship.forward*distance;
            }
            // Offset their lanes slightly as soon as both have cleared the door jamb.
            pt += ship.right * side * .17f * Ease(.2f,.98f,t) * (1f-q);
            pt += delta*q;
            if (s > 0) pt.y = Mathf.Lerp(tip.y,Ground(pt),Ease(0,.27f,s));
            float length = Vector3.Distance(a,sill)*u + Vector3.Distance(sill,tip)*v + delta.magnitude*q;
            if(t<0f)length=-Vector3.Distance(a,pt);
            float settle = Ease(stop-.31f,stop,t);
            float phase = Mathf.Repeat(p.walk.EntryPhase + length/(p.walk.Stride*w.lossyScale.y),1f);
            float cycle = phase*Mathf.PI*2;
            float turn = Ease(endDeck-.24f,endDeck+.25f,t) * (1f-Ease(stop-.48f,stop,t));
            var face = Quaternion.Slerp(ship.rotation,Quaternion.LookRotation(-delta),turn);
            var tilt = Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(-ship.forward,tip-sill),
                Ease(exitA-.26f,exitA+.38f,t)*(1f-Ease(endDeck-.4f,endDeck+.19f,t)));
            w.SetPositionAndRotation(pt,tilt*face);
            p.walk.Sample(phase,p.pose,out var hip);
            var h = p.legs[0];
            h.localPosition = Vector3.Lerp(hip,p.stand.P[0],settle) + h.parent.InverseTransformVector(Vector3.up*p.sole);
            for (int b=0;b<9;b++) p.legs[b].localRotation = Quaternion.Slerp(p.pose[b],p.stand.Q[b],settle);

            // The shoulders duck under the sill, then roll off the planted foot. The
            // uncertain look lags the head turn of the other robot by nearly a second.
            float duck = 1f-Ease(.54f,1.56f,t);
            float lurch = Mathf.Sin(4.5f*t+.7f*i);
            float glance = Ease(1.09f,1.81f,t)-Ease(2.40f,3.04f,t);
            float scratch = i == 0 ? Ease(3.12f,3.73f,t)*(1f-Ease(4.60f,5.08f,t)) : 0f;
            p.spine.localRotation = p.baseSpine;
            p.spine.rotation = Quaternion.AngleAxis(4.2f*lurch + 5.2f*scratch,face*Vector3.forward) *
                Quaternion.AngleAxis(-(i==0 ? 31f : 38f)*duck - 3f,face*Vector3.right) * Quaternion.Inverse(tilt) * p.spine.rotation;
            p.head.localRotation = p.baseHead;
            float yaw = side * (-29f*glance + 26f*Ease(3.04f,3.75f,t)) + 4f*lurch;
            float address = Ease(10.81f,11.38f,now)*(1f-Ease(13.13f,13.90f,now));
            // Look at each other for the question, compensating for the last splayed step.
            yaw = Mathf.Lerp(yaw, side*(i==0 ? 32f+29f*turn : 25f+24f*turn), address);
            p.head.rotation = Quaternion.AngleAxis(yaw,Vector3.up) *
                Quaternion.AngleAxis(11f*duck - 10f*scratch + 4f*Mathf.Cos(3f*t),face*Vector3.right)*p.head.rotation;
            float swing = Mathf.Sin(cycle)*(1f-settle);
            float lower=i==0 ? 0f : .45f+.55f*(1f-Ease(2.45f,3.54f,t));
            p.grasp.Carry(p.can,face,swing,lurch,duck,lower);
            var temple = p.head.position + face*new Vector3(-.32f,.22f+.032f*Mathf.Sin(21f*t),-.055f);
            p.free.Loose(face,swing,temple,scratch);
            var r=p.seated;
            float talking=i==0 && Speaker=="ALAN" ? Mathf.Clamp01(CampMouth) : 0f;
            p.jaw.localRotation=r.mouthRest*Quaternion.Euler(talking*r.jawSign*r.jawDeg,0,0);
        }

        void Action()
        {
            if (now >= Door && now < Lounge)
            {
                ramp.BriefingRamp(Ease(Door, Exit, now));
                Walk(0); Walk(1);
            }
            // In the wide cut the final pair are still rolling behind the chairs.
            if (now >= Door && now <= Lounge+1.15f) RollCargo();
            if (Crossed(Lounge))
            {
                foreach (var p in players)
                {
                    p.walker.gameObject.SetActive(false);
                    p.seated.root.gameObject.SetActive(true);
                }
                set.Root.gameObject.SetActive(true);
                Clip(0, "hold_drink", 0f);
                Clip(1, "sip", 0f);
                foreach (var actor in players) actor.seated.graph.Evaluate(0f);
            }
            if (now < Lounge) return;
            if (Crossed(14.42f)) Clip(0, "hold_worried", .75f);
            if (Crossed(18.9f)) Clip(1, "head_to_alan", 0.26f);
            if (Crossed(Signal)) Clip(1, "sit_up_look_back", .14f);
            if (Crossed(Burst))
            {
                Clip(0, "freeze_look", .13f); Clip(1, "freeze_look", .30f);
                SandBurst();
            }
            float talk = CampMouth;
            float gasp = Ease(Burst, Burst + 0.12f, now) * (1f - Ease(Burst + 0.52f, Burst + 1.35f, now));
            set.Jaw("alan", Speaker == "ALAN" ? talk : gasp);
            set.Jaw("brad", Speaker == "BRAD" ? talk : gasp);
            if (Crossed(PullBack))
            {
                set.Root.gameObject.SetActive(false);
                ship.gameObject.SetActive(false);
                Reveal();
            }
        }

        void LateUpdate()
        {
            // Atmosphere.Update writes the switch even as the briefing clock holds.
            // Keep Red in orbit through warm-up, then hand the sky back inside cloud.
            if (!set || (redFilm && !released && (now + RedLead) * RedOrbitRate < 3.71f)) SpacePass();
            if (released || !set) return; // the blue landing has no actors in the main view
            FinishCampPose();
            if (drawCamp && now>=Lounge && now<PullBack) MatchDrinkPose();
            DrawLandingSet();
            RenderCampAfterPose();
        }

        // The camp camera is rendered ahead of the normal skinning pass. Leave
        // the grip latched through the draw. FinishCampPose resets the authored
        // socket on the next tick, before evaluating the next arm gesture.
        void MatchDrinkPose()
        {
            foreach (var actor in players)
            {
                var r=actor.seated;
                var item=r.can[r.hand=="R"?1:0];
                if (!item || !item.gameObject.activeInHierarchy)
                {
                    actor.lastDrink=null;
                    continue;
                }
                var current=new Pose(item.position,item.rotation);
                float delta=elapsedFilm-actor.gripClock;
                bool reset=actor.lastDrink!=item || delta<0f || delta>.15f;
                if (reset || delta>.00001f)
                {
                    actor.presented=reset ? current : actor.lastGrip;
                    actor.lastGrip=current;
                    actor.lastDrink=item;
                    actor.gripClock=elapsedFilm;
                }
                item.SetPositionAndRotation(actor.presented.position,actor.presented.rotation);
            }
        }

        void FinishCampPose()
        {
            if (now >= Lounge && set.Root.gameObject.activeSelf)
            {
                // A controller change may return the can to its prefab offset. Use the actual
                // seat recorded with each grip shape, including after the cinematic doubles swap.
                foreach (var actor in players)
                {
                    var r = actor.seated;
                    int k = r.hand == "R" ? 1 : 0;
                    var m = r.seat[k];
                    var can = r.can[k];
                    if (can && m != null && (can.gameObject.activeSelf || elapsedFilm>=37.70f))
                    {
                        can.localPosition = new Vector3(m.px, m.py, m.pz);
                        can.localRotation = new Quaternion(m.qx, m.qy, m.qz, m.qw);
                    }
                }
                float rest = Ease(15.88f, 16.65f, now) * (1f - Ease(21.28f, Signal + .12f, now));
                players[1].arms[1].RestDrink(rest);
            }
if (now<Lounge || !set.Root.gameObject.activeSelf) return;
            var alan=players[0];
// Roll the gaze toward Brad as the mouth clears the can. The initial
            // two-shot is nearly frontal, so keep both goggles in view, then
            // follow Brad through the closer lens without breaking the eye line.
            float ask=Ease(14.49f,14.96f,now)*(1f-Ease(21.54f,22.26f,now));
            float wonder=Ease(16.03f,16.76f,now)*(1f-Ease(17.68f,18.78f,now));
            if (ask>0f)
            {
                var h=alan.seated.head;
                float bob=Mathf.Sin(3.2f*now)*2.1f+Mathf.Sin(1.7f*now)*1.5f;
                float glance=Ease(15.73f,16.57f,now)*(1f-Ease(18.71f,19.37f,now));
                float yaw=31f-13f*glance+3.1f*wonder+bob;
                float nod=Ease(15.09f,15.37f,now)*(1f-Ease(15.37f,15.81f,now));
                h.rotation=Quaternion.AngleAxis(yaw*ask,Vector3.up)*h.rotation;
                h.rotation=Quaternion.AngleAxis((3f*wonder-4.8f*nod)*ask,h.right)*h.rotation;
            }
            // Let the free hand fall to the knee as the sip ends. Alan turns
            // that palm up only for the question, then lets it settle again.
            float lap=Ease(14.27f,14.86f,now)*(1f-Ease(Signal+.07f,Burst,now));
            alan.arms[1].Lap(lap*(.93f-.78f*wonder),.042f*Mathf.Sin(3.3f*now));
            alan.arms[1].Shrug(wonder*(.86f+.14f*Mathf.Sin(4.5f*now)));
            if (now<Burst) return;
            float elapsed=now-Burst+CampExtra;
            if (!retrieved) SpillDrink(elapsed);
            for (int i=0;i<2;++i)
            {
                var actor=players[i];
                float t=elapsed-.075f*i;
                float arm=Ease(.02f,.27f,t)*(1f-Ease(4.44f,5.32f,t));
                float hand=Ease(.055f,.31f,t)*(1f-Ease(4.55f,5.41f,t));
                // Alan stammers with his hands up. Give each wrist a different
                // hesitation and lower both through the return to the wide shot.
                float age=CampExtra;
                float weight=Ease(0f,.27f,age)*(1f-Ease(3.21f,3.75f,age));
                float glance=i==0 && Speaker=="ALAN" ? Mathf.Clamp01(CampMouth) : 0f;
                arm-=weight*(.145f+.069f*Mathf.Sin(age*5.7f+1.9f*i)-.043f*glance);
                hand-=weight*(.095f+.050f*Mathf.Sin(age*6.4f+1.1f*i)-.031f*glance);
                float settle=Ease(4.79f,5.76f,t);
                if (i==0)
                {
                    float shift=.046f*Mathf.Sin(t*2.7f);
                    actor.arms[0].Lap(settle*(1f-Ease(37.70f,38.28f,elapsedFilm)),shift);
                    actor.arms[1].Lap(settle,-shift);
                }
                else actor.arms[1].RestDrink(.34f*settle*(1f-Ease(39.49f,40.02f,elapsedFilm)));
                float fan=i==0 ? Ease(.04f,.47f,t)*(1f-Ease(4.00f,4.52f,t)) : 0f;
                actor.arms[0].Startle(arm,hand,false,0f);
                actor.arms[1].Startle(arm,hand,i==1,fan);

                // The officer is behind the chairs. Share the look between
                // upper trunk, neck and head instead of spinning a single joint.
                var head=actor.seated.head;
                float turn=Ease(.04f,.49f,t);
                float nod=Ease(Order+.14f+i*.17f,Order+.38f+i*.17f,now)
                    *(1f-Ease(Order+.38f+i*.17f,Order+.76f+i*.17f,now));
                float depth=Mathf.Lerp(1.32f,2.15f,Ease(35.74f,36.16f,elapsedFilm));
                var aim=chairs+new Vector3(0,2.29f-.40f*nod,depth)-head.position;
                var point=Quaternion.FromToRotation(head.rotation*actor.eyeForward,aim);
                var neck=head.parent;
                var upper=neck.parent;
                float pitch=turn*(i==0?.93f:.85f);
                upper.rotation=Quaternion.Slerp(Quaternion.identity,point,.22f*pitch)*upper.rotation;
                neck.rotation=Quaternion.Slerp(Quaternion.identity,point,.34f*pitch)*neck.rotation;
                head.rotation=Quaternion.Slerp(Quaternion.identity,point,.44f*pitch)*head.rotation;
                if (elapsedFilm>=37.70f) Dismiss(i,actor,upper);
            }
        }

// Keep the existing fitted can, including its world scale and materials.
        // SetHand can run again when a non-looping clip enters its idle, so the
        // now-empty hand must stay open for that clip too.
        Transform spill;
        MeshRenderer spillShade;
        Vector3 spillStart, spillOffset;
        Quaternion spillRotation;
        float hitAfter, spillRadius;
        bool dropped;

        void PrepareSpill()
        {
            var can=players[0].seated.can[0];
            spill=Instantiate(can,set.Root,false);
            spill.name="Alan's dropped Rocket Fuel";
            spill.localScale=can.lossyScale;
            spill.gameObject.SetActive(false);
            var bounds=can.GetComponent<MeshFilter>().sharedMesh.bounds;
            spillRadius=spill.lossyScale.x*bounds.extents.x;
            spillOffset=Vector3.Scale(bounds.center,spill.lossyScale);
            spillShade=CanShadow();
            spillShade.transform.SetParent(set.Root,false);
        }

        void SpillDrink(float age)
        {
            var p=players[0];
            var r=p.seated;
            var can=r.can[0];
            const float g=9.81f, toss=.32f;
            if (!dropped)
            {
                // In the inset the rigid prop draws before Unity skins the next
                // pose. Start from the last on-screen grip, before the arms lift.
                var release=p.lastDrink==can ? p.lastGrip : new Pose(can.position,can.rotation);
                spillRotation=release.rotation;
                spillStart=release.position+spillRotation*spillOffset;
                float h=Mathf.Max(.01f,spillStart.y-Ground(spillStart)-spillRadius);
                hitAfter=(toss+Mathf.Sqrt(toss*toss+2f*g*h))/g;
                spill.gameObject.SetActive(true);
                dropped=true;
            }
            if (can.gameObject.activeSelf) can.gameObject.SetActive(false);
            int k=r.grip[0];
            float close=100f*(1f-Ease(0f,.11f,age));
            r.gripTo[0]=0f; r.gripW[0]=close;
            r.body.SetBlendShapeWeight(k,close);
            if (spillLanded) return;

            // Fall clear of Alan's knee, land broadside, then make two short
            // rebounds and a decelerating roll in the sand. Use real film time
            // through the retimed reply so the falling can never hangs mid-air.
            float t=Mathf.Min(age,hitAfter);
            float u=t/hitAfter;
            var p0=spillStart+new Vector3(.61f*t,toss*t-.5f*g*t*t,-.82f*t);
            var side=Quaternion.FromToRotation(spillRotation*Vector3.forward,Vector3.right)*spillRotation;
            var orientation=Quaternion.AngleAxis(360f*u,Vector3.forward)*Quaternion.Slerp(spillRotation,side,u);
            if (age>=hitAfter)
            {
                float bounce=(g*hitAfter-toss)*.29f;
                float s=age-hitAfter;
                float end=2f*bounce/g;
                float air=s;
                if (s>end) { air=s-end; bounce*=.28f; }
                float y=Mathf.Max(0f,bounce*air-.5f*g*air*air);
                float slide=Mathf.Min(.68f,s);
                float run=.52f*slide*(1f-.5f*slide/.68f);
                p0.x+=.60f*run; p0.z-=run;
                p0.y=Ground(p0)+spillRadius+y;
                orientation=Quaternion.AngleAxis(-run/Mathf.Max(.01f,spillRadius)*Mathf.Rad2Deg,Vector3.right)*side;
                spillLanded=s>=.68f;
            }
            spill.SetPositionAndRotation(p0-orientation*spillOffset,orientation);
            float floor=Ground(p0);
            float alpha=1f-Ease(.005f,.49f,p0.y-floor-spillRadius);
            spillShade.enabled=alpha>.01f;
            if (!spillShade.enabled) return;
            var patch=spillShade.transform;
            patch.SetPositionAndRotation(new Vector3(p0.x,floor+.012f,p0.z),Quaternion.Euler(90f,0f,0f));
            patch.localScale=new Vector3(.48f,.27f,1f)*(1.55f-.55f*alpha);
            detailTint.Clear();
            detailTint.SetVector("_Shadow",new Vector4(.97f*alpha,0,0,0));
            spillShade.SetPropertyBlock(detailTint);
        }
        // The camp clock includes Alan's stretched reaction. These marks match
        // the two impacts in the final wide and keep contact at any frame rate.
        sealed class LastCan
        {
            public Transform item;
            public MeshRenderer shade;
            public Vector3 source, target, roll, axle, offset;
            public Quaternion release, side;
            public float radius, half, speed;
        }
        readonly LastCan[] parting={new LastCan(),new LastCan()};
        bool retrieved;

        static void Fingers(OzL16LoungerSet.Robot r,int k,float grip)
        {
            r.gripTo[k]=r.gripW[k]=grip;
            r.body.SetBlendShapeWeight(r.grip[k],grip);
        }

        void Dismiss(int i,Player actor,Transform upper)
        {
            var r=actor.seated;
            var arm=actor.arms[i];
            var can=r.can[i];
            float clock=elapsedFilm;
            if (i==0 && clock<39.91f)
            {
                // Reach for the actual can on the sand during the officer's
                // close-up. Exchange it for the fitted socket at contact.
                float bend=Ease(37.70f,38.51f,clock)*(1f-Ease(38.67f,39.86f,clock));
                var back=upper.parent.parent;
                var hips=back.parent;
                var lean=Quaternion.AngleAxis(14f*bend,Vector3.up)*
                    Quaternion.AngleAxis(-76f*bend,new Vector3(.90f,0,.68f));
                // Hips is the clip's keyed translation. Keep every spine link at its fitted length.
                var waist=back.position-hips.position;
                hips.position+=lean*waist-waist;
                back.rotation=lean*back.rotation;
                float reach=Ease(38.01f,38.51f,clock)*(1f-Ease(38.67f,39.54f,clock));
                arm.PickUp(hips,can,spillOffset,spill.position+spill.rotation*spillOffset,reach);
                Fingers(r,0,100f*Ease(38.48f,38.61f,clock));
            }
            if (i==0 && !retrieved && clock>=38.57f)
            {
                retrieved=true;
                spill.gameObject.SetActive(false);
                spillShade.enabled=false;
                can.gameObject.SetActive(true);
            }
            float t=clock-(i==0?40.64f:40.85f);
            arm.Cast(t,Ease(39.47f,40.02f,clock));
            if (t<0f) return;
            float duration=i==0?.86f:.84f;
            var f=parting[i];
            if (!f.item)
            {
                // MatchDrinkPose displays the socket from the preceding
                // skinning pass. Launch from that exact sample on this frame.
                var pose=actor.lastDrink==can ? actor.lastGrip : new Pose(can.position,can.rotation);
                var mesh=can.GetComponent<MeshFilter>().sharedMesh.bounds;
                f.item=i==0 ? spill : Instantiate(can,set.Root,false);
                f.item.name=i==0 ? "Alan's final toss" : "Brad's final toss";
                f.item.localScale=can.lossyScale;
                f.item.gameObject.SetActive(true);
                f.offset=Vector3.Scale(mesh.center,f.item.lossyScale);
                f.radius=mesh.extents.x*f.item.lossyScale.x;
                f.half=mesh.extents.z*f.item.lossyScale.z;
                f.shade=i==0 ? spillShade : CanShadow();
                f.shade.transform.SetParent(set.Root,false);
                f.release=pose.rotation;
                f.source=pose.position+f.release*f.offset;
                f.target=chairs+new Vector3(i==0?-2.02f:2.02f,0f,-1.43f);
                f.target.y=Ground(f.target)+f.radius;
                f.speed=(f.target.y-f.source.y)/duration+4.905f*duration;
                f.roll=Vector3.ProjectOnPlane(f.target-f.source,Vector3.up).normalized;
                f.axle=Vector3.Cross(Vector3.up,f.roll);
                f.side=Quaternion.FromToRotation(f.release*Vector3.forward,f.axle)*f.release;
            }
            if (can.gameObject.activeSelf) can.gameObject.SetActive(false);
            Fingers(r,i,100f*(1f-Ease(.025f,.14f,t)));
            ThrowDrink(f,t,duration);
        }

        void ThrowDrink(LastCan can,float t,float duration)
        {
            const float g=9.81f;
            Vector3 p;
            Quaternion spin;
            if (t<duration)
            {
                float u=t/duration;
                p=Vector3.Lerp(can.source,can.target,u);
                p.y=can.source.y+can.speed*t-.5f*g*t*t;
                spin=Quaternion.AngleAxis(360f*u,can.axle)*Quaternion.Slerp(can.release,can.side,u);
            }
            else
            {
                // Broadside into soft sand. Bleed angular speed at impact,
                // then match travel to circumference for the roll to rest.
                float age=t-duration;
                float bounce=(g*duration-can.speed)*.26f;
                float air=age;
                if (air>2f*bounce/g) { air-=2f*bounce/g; bounce*=.28f; }
                float time=Mathf.Min(.68f,age);
                float slide=.91f*time*(1f-.5f*time/.68f);
                p=can.target+can.roll*slide;
                p.y=Ground(p)+can.radius+Mathf.Max(0f,air*(bounce-.5f*g*air));
                spin=Quaternion.AngleAxis(slide/can.radius*Mathf.Rad2Deg,can.axle)*can.side;
            }
            // Never push a rim under the sand, even on a sloping patch.
            float floor=Ground(p);
            float axis=Mathf.Abs((spin*Vector3.forward).y);
            float extent=can.half*axis+can.radius*Mathf.Sqrt(Mathf.Max(0f,1f-axis*axis));
            p.y=Mathf.Max(p.y,floor+extent);
            can.item.SetPositionAndRotation(p-spin*can.offset,spin);
            float alpha=1f-Ease(.005f,.49f,p.y-floor-extent);
            can.shade.enabled=alpha>.01f;
            if (!can.shade.enabled) return;
            var patch=can.shade.transform;
            patch.SetPositionAndRotation(new Vector3(p.x,floor+.012f,p.z),
                Quaternion.LookRotation(can.roll,Vector3.up)*Quaternion.Euler(90f,0f,0f));
            patch.localScale=new Vector3(.46f,.26f,1f)*(1.55f-.55f*alpha);
            detailTint.Clear();
            detailTint.SetVector("_Shadow",new Vector4(.97f*alpha,0,0,0));
            can.shade.SetPropertyBlock(detailTint);
        }

        bool spillLanded;
    }
}

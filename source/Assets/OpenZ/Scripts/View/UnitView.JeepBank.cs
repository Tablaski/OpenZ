// SPDX-License-Identifier: GPL-3.0
using UnityEngine;

namespace OpenZ
{
    public partial class UnitView
    {
        // The narrow L02 bank runs through a tire between the samples
        // used for the vehicle's broad terrain plane. Add suspension
        // travel to this art rig only. The mover and its hull transform,
        // driver exit sockets, Nav, wheel spin and steering stay intact.
        sealed class SandAxles91
        {
            readonly Transform frame, springs;
            readonly Transform[] pivots = new Transform[4];
            readonly Vector3[] basePos = new Vector3[4];
            readonly float[] travel = new float[4];
            readonly float[] next = new float[4];
            readonly Renderer mesh;
            readonly bool rig;
            bool live;
            float bodyLift, pitch, roll, sampled;
            Vector3 last;
            Quaternion attitude;
            float lastS;

            public SandAxles91(Transform unit)
            {
                frame = unit.Find("Model/JeepRoot");
                if (!frame)
                {
                    var child = unit.GetComponentInChildren<VehicleMotion>();
                    if (child) frame = child.transform.Find("Model/JeepRoot");
                }
                if (!frame) return;
                springs = frame.Find("Suspension");
                pivots[0] = frame.Find("Steer_FL");
                pivots[1] = frame.Find("Steer_FR");
                pivots[2] = frame.Find("Wheel_RL");
                pivots[3] = frame.Find("Wheel_RR");
                if (!springs) return;
                for (int i=0;i<4;i++)
                {
                    var h=pivots[i];
                    if (!h) return;
                    basePos[i]=h.localPosition;
                    // Accept the articulated AtomJeep only. Wheels turn
                    // about X. Use the steer node for the front pair.
                    if (Mathf.Abs(basePos[i].y-.6816f)>.003f ||
                        Mathf.Abs(Mathf.Abs(basePos[i].x)-1.0262f)>.003f ||
                        Mathf.Abs(basePos[i].z-(i<2 ? -1.0053f : .6659f))>.003f) return;
                }
                var chassis=springs.Find("Chassis");
                if (chassis) mesh=chassis.GetComponent<Renderer>();
                if (!mesh) mesh=pivots[2].GetComponent<Renderer>();
                rig=mesh;
            }

            // Support of the rolling tread along the gravity vector.
            // Dimensions fitted to each of the four original mesh rings.
            // The broad contact arc matters on the edge of a triangle.
            static float Tread(TrackSurface surface, Vector3 hub, Vector3 axle, float s)
            {
                Vector3 down=(axle*axle.y-Vector3.up).normalized;
                Vector3 along=Vector3.Cross(axle,Vector3.up).normalized;
                float high=float.NegativeInfinity;
                void Sample(Vector3 p)
                {
                    if (surface.RenderY(p.x,p.z,out float h)) high=Mathf.Max(high,h-p.y);
                }
                void Strip(Vector3 mid,float radius,float near,float far)
                {
                    Sample(mid+down*(radius*s));
                    Vector3 a=mid+down*(near*s), b=mid+down*(far*s);
                    Sample(a+along*(.154f*s)); Sample(a-along*(.154f*s));
                    Sample(b+along*(.305f*s)); Sample(b-along*(.305f*s));
                }
                Strip(hub,.686f,.6685f,.6145f);
                Strip(hub+axle*(.230f*s),.661f,.64282f,.58642f);
                Strip(hub-axle*(.230f*s),.661f,.64282f,.58642f);
                return high;
            }

            void Release()
            {
                if (!live) return;
                for(int i=0;i<4;i++) if(pivots[i])pivots[i].localPosition=basePos[i];
                live=false;
            }

            public void Step(ZGame game, float dt, bool visible)
            {
                if(!rig || !mesh || !frame || !springs) return;
                if(!visible || !mesh.isVisible) {Release();return;}
                var surface=game.UnitContactSurface();
                if(surface==null || !surface.RenderHeights) {Release();return;}
                var pos=frame.position; var q=frame.rotation;
                float s=Mathf.Abs(frame.lossyScale.y);
                if(!(s>.15f && s<2f)) {Release();return;}
                bool sample=!live || (pos-last).sqrMagnitude>1e-8f || Mathf.Abs(Quaternion.Dot(q,attitude))<.999999f ||
                            Mathf.Abs(s-lastS)>.0001f || Time.time-sampled>.12f;
                if(sample)
                {
                    // A distinct deck, repair apron, submerged path, moving
                    // support or crater keeps the normal vehicle solver.
                    float height=game.UnitGroundY(pos.x,pos.z);
                    if (!surface.RenderY(pos.x,pos.z,out float draw) || Mathf.Abs(draw-height)>.006f) {Release();return;}
                    for(int i=0;i<4;i++)
                    {
                        if(!pivots[i]) {Release();return;}
                        var hub=frame.TransformPoint(basePos[i]);
                        if(!surface.RenderY(hub.x,hub.z,out float gy) || Mathf.Abs(gy-height)>.46f*s ||
                           Mathf.Abs(game.UnitGroundY(hub.x,hub.z)-gy)>.006f) {Release();return;}
                        float d=Tread(surface,hub,pivots[i].right,s);
                        if (!(Mathf.Abs(d)<.42f*s)) {Release();return;}
                        next[i]=d;
                    }
                    sampled=Time.time;last=pos;attitude=q;lastS=s;
                }
                float k=live ? 1f-Mathf.Exp(-16f*Mathf.Max(dt,0f)) : 1f;
                for(int i=0;i<4;i++)
                {
                    float d=next[i];
                    float ride=Mathf.Clamp(Mathf.Lerp(travel[i],d,k),d-.006f*s,d+.006f*s);
                    if(!live || sample || Mathf.Abs(travel[i]-ride)>.0001f)
                    {
                        var hub=frame.TransformPoint(basePos[i]);
                        pivots[i].position=hub+Vector3.up*ride;
                    }
                    travel[i]=ride;
                }
                // Follow the average of all four contact patches. Wheel
                // compression takes the residual. Keep the existing spring,
                // lean, recoil and steering animation from VehicleMotion.
                float front=(travel[0]+travel[1])*.5f, rear=(travel[2]+travel[3])*.5f;
                float lr=(travel[0]+travel[2]-travel[1]-travel[3])*.5f;
                float pitchGoal=Mathf.Atan2(front-rear,1.6712f*s)*Mathf.Rad2Deg;
                float rollGoal=Mathf.Atan2(lr,2.0524f*s)*Mathf.Rad2Deg;
                bodyLift=Mathf.Lerp(bodyLift,(front+rear)*.5f,k);
                pitch=Mathf.Lerp(pitch,Mathf.Clamp(pitchGoal,-10f,10f),k);
                roll=Mathf.Lerp(roll,Mathf.Clamp(rollGoal,-10f,10f),k);
                springs.position+=Vector3.up*bodyLift;
                springs.localRotation=Quaternion.Euler(pitch,0,roll)*springs.localRotation;
                live=true;
            }
        }

        SandAxles91 sandAxles91;
        void BankSuspension91(float dt)
        {
            if (!motion || !motion.HasBody || (game.level!="L01" && game.level!="L02" && game.level!="L03")) return;
            bool visible=!ozFar && !exitGrowing && !exitLane && !Dying && !Obj.Destroyed;
            if (visible && sandAxles91==null) sandAxles91=new SandAxles91(transform);
            sandAxles91?.Step(game,dt,visible);
        }
    }
}

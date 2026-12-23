// OpenZ (GPL-3.0). Contact geometry for the wider second-generation boots.
// The bound ankle and toe joints stay on the original animator. Keep one
// rigid sole plane under both, without changing stride distance or body height.
using UnityEngine;
using Q = UnityEngine.Quaternion;
using V = UnityEngine.Vector3;

namespace OpenZ
{
    public partial class RobotLegIK
    {
        internal bool FitBoot(int side, bool continuous, float scale, ref V end, out Q foot, out Q toe)
        {
            foot=toe=Q.identity;
            var scene=game;
            if (!StanceLock || !ToeFloor || !scene || !view || view.Dying || view.AnticPosesLegs ||
                view.Obj==null || view.Obj.IsHero || view.Obj.Destroyed || view.Obj.Type=="grunt" ||
                valid89<0 || (valid89==0 && !Bind89())) return false;
            ref var b=ref (side==0 ? ref bootL89 : ref bootR89);
            if(!b.foot || !b.toe) return false;
            string type=view.Obj.Type;
            // Measured usable length forward of the ankle and tread half width
            // in unscaled metres. The three similar chassis share a tread.
            float length=type=="electrobot"?.573f:type=="sniper"?.43f:type=="tough"?.512f:.487f;
            float width=type=="sniper"?.15f:type=="tough"?.238f:.213f;
            var basis=view.transform.rotation;
            float sign=side==0?1f:-1f;
            V front=b.foot.rotation * Q.Inverse(b.footBind) * V.back;
            V local=Q.Inverse(basis)*front;
            float heading=Mathf.Clamp(Mathf.Atan2(sign*local.x,Mathf.Max(.22f,-local.z))*Mathf.Rad2Deg,-5f,22f);
            b.heading=continuous ? Mathf.MoveTowards(b.heading,heading,195f*Time.deltaTime) : heading;
            Q facing=Q.AngleAxis(-sign*b.heading,V.up)*basis;
            V dir=facing*V.back, right=facing*V.right;
            V position=end;
            float y=StepY(position.x,position.z);
            float lift=(position.y-y)/scale-b.sole;
            if(!float.IsFinite(lift) || lift < -.27f) return false;
            // A new standing clip may raise both ankles together during its
            // blend. Follow the animator's existing landing weight through the
            // final hinge so the outgoing stride settles onto the actual floor.
            if(!view.Obj.IsMoving && landW>0f && lift>0f)
            {
                lift*=1f-Smooth(landW);
                end.y=y+(b.sole+lift)*scale;
            }
            // Follow a bank while planted. A bridge edge, stair or vertical
            // wall is not a continuous surface and must not twist the leg.
            float weight=1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(lift/.18f));
            V normal=V.up;
            float Hill(V v,float extent)
            {
                float offset=extent*scale;
                float h=StepY(position.x+offset*v.x,position.z+offset*v.z);
                float rise=(h-y)/offset;
                if (view.EntryDeck.Active) return Mathf.Clamp(rise, -.45f, .45f);
                return Mathf.Abs(rise)>.52f ? 0f : Mathf.Clamp(rise,-.29f,.29f);
            }
            if(weight>.0001f)
            {
                float forward=(Hill(dir,length)+Hill(dir,-.185f))*.5f;
                float cross=Hill(right,sign*width);
                normal=(V.up-weight*(forward*dir+cross*right)).normalized;
            }
            // Keep the intended toe roll during the swing. Limit it by the
            // available space under the tip and heel while touching down.
            float clearance=Mathf.Max(0,lift);
            float pitch=Mathf.Asin(Mathf.Clamp(V.Dot(front,normal),-1f,1f))*Mathf.Rad2Deg;
            pitch=Mathf.Clamp(pitch,-Mathf.Min(17f,clearance*51f/length),Mathf.Min(23f,clearance*195f));
            Q pose=Q.FromToRotation(V.up,normal)*facing*Q.AngleAxis(pitch,V.right);
            end.y=Mathf.Max(end.y,y+scale*(b.sole+.0025f)/normal.y);
            if (view.EntryDeck.Active)
                end.y += EntryBoot(end, pose, scale, b.sole, length, width);
            else if(scene.level=="L02" && lift<.22f)
            {
                var terrain=scene.UnitContactSurface();
                if(terrain!=null && terrain.RenderHeights && terrain.RenderY(end.x,end.z,out float mid)
                   && Mathf.Abs(y-mid)<.006f)
                {
                    var origin=end-pose*V.up*(b.sole*scale);
                    var x=pose*V.right*(width*scale);
                    var z=pose*V.back*scale;
                    float gap=0f;
                    void Touch(V p)
                    {
                        if(terrain.RenderY(p.x,p.z,out float height) && Mathf.Abs(height-mid)<.23f*scale)
                            gap=Mathf.Max(gap,height-p.y);
                    }
                    var heel=origin-z*.18f; var tip=origin+z*length; var ball=origin+z*.20f;
                    Touch(heel-x*.86f); Touch(heel+x*.86f);
                    Touch(ball-x); Touch(ball+x);
                    Touch(tip-x*.83f); Touch(tip+x*.83f); Touch(tip);
                    end.y+=Mathf.Min(gap,.15f*scale);
                }
            }
            foot=pose*b.footBind;
            toe=pose*b.toeBind;
            return true;
        }
    }
}

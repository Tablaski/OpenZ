using UnityEngine;
using UnityEngine.Rendering;
using OpenZ.Sim;

namespace OpenZ
{
    // One world-space visual pool per FX scene. No rigid bodies, hit boxes, simulation
    // events or shared random draws. A retiring piece never follows the moving hull.
    sealed class OzHoverDebris : MonoBehaviour
    {
        const int Capacity=96;
        const float Radius=.046f, Half=.117f;
        struct Chip
        {
            public Vector3 point,velocity,axis;
            public Quaternion rotation;
            public float speed,age,life,rest,restY;
            public int hits;
            public bool landed;
        }
        readonly Chip[] chips = new Chip[Capacity];
        readonly Matrix4x4[] poses = new Matrix4x4[Capacity];
        int count;
        Mesh mesh;
        Material brass;
        bool instanced;
        ZGame game;
        OpenZFxPlayer fx;
        Color ring;
        static OzHoverDebris live;
        internal static void ClearFor(ZGame owner)
        {
            if (live && live.game == owner) live.count = 0;
        }


        internal static void Scatter(OpenZFxPlayer owner,ZGame world,UnitView view,Transform frame,Transform pin,int serial)
        {
            if(!live || live.fx!=owner)
            {
                if(!owner.TryGetComponent(out live)) live=owner.gameObject.AddComponent<OzHoverDebris>();
                live.fx=owner;
                live.Prepare();
            }
            if(!live.brass || !live.isActiveAndEnabled) return;
            if(live.game!=world)
            {
                live.count=0;
                live.game=world;
                live.ring=OpenZFxCatalog.RippleColorFor(world.level);
            }
            live.Launch(view,frame,pin.position,serial);
        }

        void Prepare()
        {
            if(brass) return;
            var shader=Shader.Find("OpenZ/TeamLit");
            if(!shader) return;
            instanced=SystemInfo.supportsInstancing;
            mesh=MakeChip();
            brass=new Material(shader){name="Hover | warm spent brass",enableInstancing=instanced,hideFlags=HideFlags.DontSave};
            brass.SetFloat("_TeamMode",0);
            brass.SetFloat("_UseVertexColor",1);
            brass.SetFloat("_VertexColorSRGB",1);
            brass.SetFloat("_Metallic",.32f);
            brass.SetFloat("_Smoothness",.58f);
            brass.SetFloat("_AmbientBoost",1.6f);
            brass.SetColor("_EmissionColor",new Color(.056f,.019f,.003f));
        }

        static Mesh MakeChip()
        {
            // Game-scale glint, rolled lip, amber side and a dark recessed end.
            const int N=7, Rows=7;
            var v=new Vector3[N*Rows];
            var colors=new Color32[N*Rows];
            var index=new int[(Rows-1)*N*6];
            int next=0;
            void Band(int row,float radius,float height,byte r,byte g,byte b)
            {
                for(int i=0;i<N;i++)
                {
                    float a=2*Mathf.PI*i/N;
                    int j=row*N+i, k=row*N+(i+1)%N;
                    v[j]=new Vector3(Mathf.Cos(a)*radius,height,Mathf.Sin(a)*radius);
                    colors[j]=new Color32(r,g,b,255);
                    if(row==0) continue;
                    if(row>1) {index[next++]=j-N; index[next++]=j; index[next++]=k-N;}
                    if(row<Rows-1) {index[next++]=k-N; index[next++]=j; index[next++]=k;}
                }
            }
            Band(0,0,-Half,199,112,37);
            Band(1,Radius,-Half,255,209,94);
            Band(2,Radius,-Half+.023f,255,222,130);
            Band(3,Radius*.86f,-Half+.030f,174,88,21);
            Band(4,Radius*.92f,Half-.009f,252,174,54);
            Band(5,Radius*.83f,Half,255,219,117);
            Band(6,0,Half-.007f,57,29,14);
            var m=new Mesh {name="Hover | tumbling brass",hideFlags=HideFlags.DontSave,vertices=v,colors32=colors};
            m.SetTriangles(index,0,next,0);
            m.RecalculateNormals();
            m.UploadMeshData(true);
            return m;
        }

        void Launch(UnitView view,Transform frame,Vector3 pin,int serial)
        {
            if(count==Capacity)
            {
                return;
            }
            var obj=view.Obj;
            // Pure visual variation indexed by this actor and its local pulse number.
            uint bits=unchecked((uint)obj.Id*0x9E3779B9u+(uint)serial*0x51F6B40Du);
            bits=unchecked((bits^(bits>>16))*0x7FEB352Du);
            bits^=bits>>15;
            float f=(bits&255u)/255f, g=((bits>>8)&255u)/255f, h=((bits>>16)&255u)/255f;
            float sign=Vector3.Dot(pin-frame.position,frame.right)<0?-1f:1f;
            var outboard=sign*frame.right;
            var drift=Vector3.ClampMagnitude(ZGame.PxToWorld(obj.HoverVelocityX,obj.HoverVelocityY),9f);
            ref Chip c=ref chips[count++];
            c=default;
            c.point=pin+(outboard*.354f+frame.up*.051f-frame.forward*.215f)*OzHovercraftView.VisualGrow;
            c.velocity=outboard*(1.65f+.91f*f)+Vector3.up*(1.55f+1.24f*h)-frame.forward*(.25f+1.48f*g)+.58f*drift;
            c.axis=(frame.forward*sign+frame.up*(.84f-1.6f*g)+frame.right*(1.27f*h-.61f)).normalized;
            c.rotation=frame.rotation*Quaternion.Euler(25f+36f*f,0,sign*(69f-28f*g));
            c.speed=675f+419f*g;
            c.life=1.73f+.44f*f;
        }

        bool Advance(ref Chip c,float dt)
        {
            c.age+=dt;
            if(c.age>=c.life) return false;
            if(c.landed)
            {
                if(c.rest<.078f)
                {
                    float ease=Mathf.Min(1,dt/(.078f-c.rest));
                    c.rotation=Quaternion.Slerp(c.rotation,Quaternion.FromToRotation(c.rotation*Vector3.up,c.axis)*c.rotation,ease);
                    c.point.y=Mathf.Lerp(c.point.y,c.restY,ease);
                    c.rest+=dt;
                }
                return true;
            }
            const float Gravity=13.7f;
            c.point+=c.velocity*dt;
            c.point.y-=Gravity*dt*dt*.5f;
            c.velocity.y-=Gravity*dt;
            c.rotation=Quaternion.AngleAxis(c.speed*dt,c.axis)*c.rotation;
            // The first arc clears this same deck, so defer contact sampling while it climbs.
            if(c.velocity.y>0) return true;
            float floor=game.GroundY(c.point.x,c.point.z);
            bool lava=OzLava.SurfaceAt(c.point,out float hot) && hot>floor;
            float wet=0;
            bool water=!lava && OzWaterLanding.OpenWaterAt(c.point,floor,out wet);
            if(lava) floor=hot;
            if(water) floor=wet;
            var up=c.rotation*Vector3.up;
            float extent=Radius*Mathf.Sqrt(Mathf.Max(0,1-up.y*up.y))+Half*Mathf.Abs(up.y);
            if(c.point.y>floor+extent) return true;
            var p=c.point;
            if(lava)
            {
                p.y=floor+.033f;
                fx.EmitChannel("m12_smoke",p,Vector3.up*.71f,.41f,.28f,new Color(.63f,.50f,.39f),.31f);
                return false;
            }
            bool ice=OzL10IceWalk.Solid(p);
            if(water && !ice)
            {
                p.y=floor+OpenZFxCatalog.RippleLift*.64f;
                fx.EmitChannel("m12_ripple",p,Vector3.zero,.36f,.42f,ring,.63f);
                if(fx.HasChannel(OzWaterSplash.Mist))
                    fx.EmitChannel(OzWaterSplash.Mist,p,Vector3.up*.88f,.23f,.22f,ring,.58f);
                return false;
            }
            bool hard=ice || OpenZFxPlayer.ClassAt(p)==ZClass.Road;
            float rebound=-c.velocity.y*(hard?.44f:.33f);
            if(++c.hits<=2 && rebound>.59f)
            {
                c.point.y=floor+extent+.002f;
                c.velocity*=ice?.86f:hard?.65f:.47f;
                c.velocity.y=rebound;
                c.axis=(Vector3.Cross(Vector3.up,c.velocity)+c.axis*.58f).normalized;
                c.speed*=hard?.61f:.43f;
                return true;
            }
            var lay=Vector3.ProjectOnPlane(up,Vector3.up);
            if(lay.sqrMagnitude<.0001f) lay=Vector3.right;
            // Ease the last few degrees of rotation and lower the center onto its side.
            c.axis=lay.normalized;
            c.point.y=floor+extent;
            c.restY=floor+Radius;
            c.landed=true;
            return true;
        }

        void LateUpdate()
        {
            if(count==0) return;
            if(!fx || !game || !fx.isActiveAndEnabled || OzMotion.Reduced) {count=0;return;}
            float dt=game.paused?0:Mathf.Min(.075f,Time.deltaTime);
            int steps=Mathf.CeilToInt(dt*60f);
            float step=steps==0?0:dt/steps;
            for(int i=0;i<count;)
            {
                ref var c=ref chips[i];
                bool shown=true;
                for(int j=0;j<steps && shown;j++) shown=Advance(ref c,step);
                if(!shown)
                {
                    chips[i]=chips[--count];
                    continue;
                }
                float fade=Mathf.SmoothStep(0,1,(c.life-c.age)/.28f);
                poses[i++]=Matrix4x4.TRS(c.point,c.rotation,Vector3.one*fade);
            }
            if(count==0) return;
            var rp=new RenderParams(brass) {layer=gameObject.layer,shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false,lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
            if(instanced) Graphics.RenderMeshInstanced(rp,mesh,0,poses,count);
            else for(int i=0;i<count;i++) Graphics.RenderMesh(rp,mesh,0,poses[i]);
        }

        void OnDisable(){count=0;}
        void OnDestroy()
        {
            if(live==this) live=null;
            if(mesh) Destroy(mesh);
            if(brass) Destroy(brass);
        }
    }
}

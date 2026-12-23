// OpenZ (GPL-3.0). Camera-mounted gunfire only.
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public partial class OpenZFxPlayer
    {
        // Unity's stretched particles lengthen with speed. With the eye behind the
        // barrel their tail can pass the muzzle and even wrap behind the camera.
        // Parameterize the visible interval on the actual shot instead.
        internal static bool SightFlash { get; private set; }
        struct SightRound
        {
            public LineRenderer light, core;
            public Vector3 start, axis;
            public Transform socket;
            public Vector3 localTip;
            public int born; public bool sky;
            public float span, travel, fired, length, radius, bloom;
        }
        SightRound[] sight;
        int nextSight;
        MaterialPropertyBlock sightTint;
        void PrepareSightTraces()
        {
            var material=Resources.Load<Material>("OpenZ/WeaponsV2/M_WV2_Beam");
            if (!material) return;
            sightTint=new MaterialPropertyBlock();
            LineRenderer Strip(string name)
            {
                var obj=new GameObject(name);
                obj.transform.SetParent(transform,false);
                var lr=obj.AddComponent<LineRenderer>();
                lr.enabled=false;
                lr.sharedMaterial=material;
                lr.useWorldSpace=true;
                lr.shadowCastingMode=ShadowCastingMode.Off;
                lr.receiveShadows=false;
                lr.lightProbeUsage=LightProbeUsage.Off;
                lr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                lr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                lr.alignment=LineAlignment.View;
                lr.textureMode=LineTextureMode.Stretch;
                lr.numCapVertices=2;
                lr.positionCount=2;
                lr.startColor=new Color(1f,1f,1f,.18f);
                lr.endColor=Color.white;
                lr.widthCurve=AnimationCurve.Linear(0,.6f,1,1);
                return lr;
            }
            sight=new SightRound[20];
            for(int i=0;i<sight.Length;i++)
            {
                sight[i].light=Strip("Shot spill");
                sight[i].core=Strip("Shot core");
            }
        }
        bool SightTrace(string channel, Vector3 start, Vector3 end, float seconds, bool sky)
        {
            if(sight==null)return false;
            ref var r=ref sight[nextSight];
            nextSight=(nextSight+1)%sight.Length;
            bool green=channel=="wv2_laser", sniper=channel=="wv2_sniper_tracer", bolt=channel=="m12_bolt";
            // A rounded LineRenderer cap still resolves to a large polygon
            // in a close, nearly end-on sight. Feather the actual UV span.
            r.sky=sky;
            // Feather both ends as well as the sides. Extra cap vertices on a
            // strip nearly parallel to the eye produce rectangular neon rims.
            r.light.numCapVertices=r.core.numCapVertices=0;
            sightTint.SetFloat("_SightFeather",1f);
            r.start=start;
            r.span=(end-start).magnitude;
            r.axis=(end-start)/r.span;
            r.born=Time.frameCount;
            r.socket=OzFpsView.FlashRoot;
            if(r.socket)r.localTip=r.socket.InverseTransformPoint(start);
            r.fired=Time.time;
            r.travel=Mathf.Max(.010f,seconds);
            r.length=green ? 2.45f:sniper ? 1.95f:bolt ? 1.15f:.97f;
            r.radius=green ? .051f : sniper ? .031f : bolt ? .04f : .03f;
            r.bloom=green ? 4.65f : 2.86f;
            sightTint.SetVector("_Color",green ? new Vector4(.012f,1.05f,.036f,1) : new Vector4(1,.38f,.085f,1)*.52f);
            r.light.SetPropertyBlock(sightTint);
            sightTint.SetVector("_Color",green ? new Vector4(.42f,3.8f,.55f,1) : new Vector4(3.21f,2.38f,1.10f,1));
            r.core.SetPropertyBlock(sightTint);
            PlaceSight(ref r,0f);
            r.core.enabled=r.light.enabled=true;
            return true;
        }

        // The weapon recoils in LateUpdate after the combat events. Re-seat
        // only the short birth segment. Never drag a flying round with the eye.
        internal void SeatSight(Transform root)
        {
            if(sight==null || !root) return;
            for(int i=0;i<sight.Length;i++)
            {
                ref var r=ref sight[i];
                if(r.travel<=0f || r.born!=Time.frameCount || r.socket!=root) continue;
                var end=r.start+r.axis*r.span;
                r.start=root.TransformPoint(r.localTip);
                var d=end-r.start;
                r.span=Mathf.Max(.001f,d.magnitude);
                r.axis=d/r.span;
                r.socket=null;
                PlaceSight(ref r,0f);
            }
        }

        static void PlaceSight(ref SightRound r,float f)
        {
            // A small exposed nose on the discharge frame; the head reaches the
            // impact point on the same tick as the hit marker at any frame rate.
            float nose=Mathf.Min(.36f,r.span*.26f);
            float head=nose+(r.span-nose)*f;
            float tail=Mathf.Max(0,head-Mathf.Min(r.length,.47f+head*.48f));
            // The hull can finish a burst while the player is already
            // turning away. In that case the world round remains on its
            // original course but the near streak must not cross the gun.
            var viewer=OzFpsView.I;
            float facing=viewer && viewer.Cam ? Vector3.Dot(viewer.Cam.transform.forward,r.axis) : 1f;
            float clear=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.54f,.86f,facing));
            float gate=clear*(1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.6f,3.8f,head)));
            var a=r.start+r.axis*tail;
            var b=r.start+r.axis*head;
            float w=r.radius*Mathf.Lerp(.60f,1.70f,Mathf.Clamp01(head*.075f));
            w*=1f-gate;
            if(r.sky)w*=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.69f,1f,f));
            r.light.SetPosition(0,a); r.light.SetPosition(1,b);
            r.core.SetPosition(0,a); r.core.SetPosition(1,b);
            r.light.widthMultiplier=w*r.bloom;
            r.core.widthMultiplier=w;
        }
        void AdvanceSightTraces(float now)
        {
            if (sight==null) return;
            for(int i=0;i<sight.Length;i++)
            {
                ref var r=ref sight[i];
                if(r.travel<=0)continue;
                float age=(now-r.fired)/r.travel;
                if(age>=1)
                {
                    r.core.enabled=r.light.enabled=false;
                    r.travel=0;
                }
                else if(age>0) PlaceSight(ref r,age);
            }
        }
    }
}

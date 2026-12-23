using System;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzL01Film
    {
        // Playback owns these four loose props. Nothing in the gameplay physics scene
        // is changed, and a pause or a low frame rate cannot change the bounce timing.
        const float CanStep = 1f/120f;
        sealed class LooseCan
        {
            public Transform model;
            public MeshRenderer shadow;
            public float start, spin, radius, dx, dy, dz;
            public Vector3 centre, offset;
            public Quaternion axle;
            public int steps;
        }
        readonly LooseCan[] looseCargo = new LooseCan[4];
        bool bayLit;
        float runway, grade, sillHeight, cabinHeight, sandHeight;
        Vector3 sillBase;

        void LoadBay()
        {
            var sample=players[0].can;
            var mf=sample.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) throw new InvalidOperationException("Missing Rocket Fuel shell");
            var bounds=mf.sharedMesh.bounds;
            float scale=OzFuelCan.CanHeightM/bounds.size.z;
            for (int i=0;i<looseCargo.Length;i++)
            {
                var m=Instantiate(sample,ship,false);
                m.name="Loose Rocket Fuel "+(i+1);
                m.localScale=Vector3.one*scale;
                m.gameObject.SetActive(false);
                var can=looseCargo[i]=new LooseCan
                {
                    model=m, shadow=CanShadow(), radius=bounds.extents.x*scale, offset=bounds.center*scale,
                    axle=Quaternion.AngleAxis(47f+116f*i,Vector3.right)*Quaternion.Euler(0,90f,0),
                    start=i==0?11.29f:i==1?11.44f:i==2?11.66f:11.71f,
                    // Split the rollout between the boots, clear of Brad's right toe on the turn.
                    dx=i==0?-1.60f:i==1?.89f:i==2?-1.28f:1.32f,
                    dy=i==0?.66f:i==1?.47f:i==2?.88f:.52f,
                    dz=i==0?1.94f:i==1?1.76f:i==2?2.10f:1.88f, spin=-4f-i
                };
                // Hold them on the two rear bench rows before the hatch moves.
                var seat=ramp.SeatPoint((i<2?4:2)+i%2) + ship.up*can.radius;
                Vector3 p=ship.InverseTransformPoint(seat);
                p.x*=.913f;
                m.SetLocalPositionAndRotation(p-can.axle*can.offset,can.axle);
                can.centre=p;
            }
        }

        // BriefingRamp opens the leaf. The gameplay-only LateUpdate is where the
        // kit normally lights its inner panels, so enable them for this ship only.
        void CabinLights()
        {
            var bay=ship.Find("Model/DR_Bay");
            if (!bay) throw new InvalidOperationException("Shuttle has no DR_Bay");
            var renderer=bay.GetComponent<MeshRenderer>();
            var props=new MaterialPropertyBlock();
            var colours=new[]{new Color(.14f,.104f,.079f),new Color(.27f,.160f,.09f),
                new Color(.115f,.094f,.052f),new Color(3.5f,1.31f,.43f),new Color(2.4f,.12f,.064f)};
            int count=Mathf.Min(colours.Length,renderer.sharedMaterials.Length);
            for (int i=0;i<count;i++)
            {
                renderer.GetPropertyBlock(props,i);
                props.SetColor("_EmissionColor",colours[i]);
                renderer.SetPropertyBlock(props,i);
            }
            var socket=ship.Find("DR_BayLight");
            if (socket)
            {
                var lamp=socket.GetComponent<Light>();
                if (lamp) { lamp.intensity=6.4f; lamp.color=new Color(1f,.70f,.41f); }
            }
            foreach (var can in looseCargo) can.model.gameObject.SetActive(true);
            LineCabin();
            bayLit=true;
        }


        // Recessed inspection door and bench trim sit on the L16 kit's own bulkhead.
        // The small lit edges let the aisle read behind the actors in the shadow of the hull.
        static Material bayEdge, cargoShade;
        MaterialPropertyBlock cargoBlock;
        MaterialPropertyBlock detailTint => cargoBlock ??= new MaterialPropertyBlock();
        void LineCabin()
        {
            if (!bayEdge)
            {
                bayEdge=new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    name="L01 cabin fittings",hideFlags=HideFlags.DontSave
                };
                bayEdge.EnableKeyword("_EMISSION");
                bayEdge.SetFloat("_Smoothness",.27f);
                bayEdge.SetFloat("_Metallic",.23f);
            }
            Color steel=new Color(.078f,.087f,.098f), dark=new Color(.016f,.020f,.026f);
            Color warm=new Color(1.46f,.64f,.17f), brass=new Color(.51f,.239f,.061f);
            void Rail(string label,float x,float y,float z,float w,float h,float depth,Color glow)
            {
                var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name=label;
                g.layer=ship.gameObject.layer;
                var c=g.GetComponent<Collider>();c.enabled=false;Destroy(c);
                g.transform.SetParent(ship,false);
                g.transform.localPosition=new Vector3(x,y,z);
                g.transform.localScale=new Vector3(w,h,depth);
                var panel=g.GetComponent<MeshRenderer>();
                panel.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                panel.sharedMaterial=bayEdge;
                detailTint.Clear();
                detailTint.SetColor("_BaseColor",new Color(.115f,.135f,.14f));
                detailTint.SetColor("_EmissionColor",glow);
                panel.SetPropertyBlock(detailTint);
            }
            Rail("Bulkhead seal",0,2.38f,.557f,1.36f,2.22f,.056f,dark);
            Rail("Inspection plate",0,2.39f,.511f,.96f,1.99f,.041f,steel);
            Rail("Recess",0,2.53f,.483f,.72f,.67f,.016f,dark);
            for (int j=0;j<4;j++) Rail("Vent",0,2.36f+j*.124f,.453f,.626f,.053f,.068f,steel);
            Rail("Lock plate",0,1.83f,.478f,.34f,.15f,.03f,dark);
            Rail("Handle",0,1.83f,.44f,.24f,.048f,.061f,brass);
            Rail("Ceiling lamp",0,3.28f,.45f,.73f,.071f,.082f,warm);
            foreach (int side in new[]{-1,1})
            {
                Rail("Frame",side*.569f,2.36f,.48f,.093f,2.08f,.118f,steel);
                Rail("Guide light",side*.569f,2.71f,.413f,.054f,1.04f,.019f,warm);
                Rail("Bench edge",side*.77f,1.637f,-.524f,.074f,.064f,2.041f,brass);
                Rail("Hand rail",side*.774f,3.125f,-.63f,.054f,.051f,2.136f,warm);
            }
        }

        // Share the game's soft multiplicative shadow shader. Flatten against the
        // actual ramp normal and spread the patch as a can lifts off the deck.
        MeshRenderer CanShadow()
        {
            if(!cargoShade)
            {
                cargoShade=new Material(Need<Shader>("OpenZ/FX/OzUeBlastFxV3Shadow"))
                {
                    name="L01 rolling contact",hideFlags=HideFlags.DontSave
                };
                cargoShade.SetColor("_Tint",new Color(.047f,.035f,.023f));
            }
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name="Can contact";
            go.layer=ship.gameObject.layer;
            var col=go.GetComponent<Collider>(); col.enabled=false; Destroy(col);
            go.transform.SetParent(ship,false);
            var r=go.GetComponent<MeshRenderer>();
            r.sharedMaterial=cargoShade;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false; r.enabled=false;
            return r;
        }

        void GroundCan(LooseCan c, Vector3 local)
        {
            float travel=c.centre.z;
            if(travel<-.08f) return;
            bool deck=travel<runway;
            float k=deck?grade:0;
            float floor=deck?sillHeight-k*travel:sandHeight;
            float lift=Mathf.Max(0,(c.centre.y-floor)/Mathf.Sqrt(1+k*k)-c.radius);
            float weight=1f-Ease(.005f,.49f,lift);
            c.shadow.enabled=weight>.01f;
            if(!c.shadow.enabled)return;
            var t=c.shadow.transform;
            local.y=floor-ship.position.y+(deck?.025f:.012f);
            t.SetLocalPositionAndRotation(local,Quaternion.Euler(90f-Mathf.Atan(k)*Mathf.Rad2Deg,0,0));
            float spread=1f+.66f*(1f-weight);
            t.localScale=new Vector3(.576f*spread,.317f*spread,1f);
            detailTint.Clear();
            detailTint.SetVector("_Shadow",new Vector4(.97f*weight,0,0,0));
            c.shadow.SetPropertyBlock(detailTint);
        }

        void RollCargo()
        {
            if (!bayLit) CabinLights();
            if (now<Exit) return;
            if (runway<=0)
            {
                Vector3 heel=ramp.RampPoint(0,0), lip=ramp.RampPoint(1,0);
                sillBase=ship.InverseTransformPoint(heel);
                runway=Vector3.Dot(heel-lip,ship.forward);
                grade=(heel.y-lip.y)/runway;
                sillHeight=heel.y; cabinHeight=ramp.AislePoint(-1,0).y;
                sandHeight=Ground(lip-ship.forward);
                foreach(var can in looseCargo)
                {
                    Vector3 p=can.centre;
                    // Work in metres along the ship's axle, height, and travel out of the bay.
                    can.centre=new Vector3(p.x,ship.TransformPoint(p).y,sillBase.z-p.z);
                }
            }
            foreach (var can in looseCargo)
            {
                int count=Mathf.FloorToInt((now-can.start)/CanStep);
                if (count<=can.steps) continue;
                while (can.steps<count) StepCan(can);
                Vector3 p=can.centre;
                Vector3 local=new Vector3(p.x,p.y-ship.position.y,sillBase.z-p.z);
                can.model.SetLocalPositionAndRotation(local-can.axle*can.offset,can.axle);
                GroundCan(can,local);
            }
        }

        // A rolling cylinder, axle parallel to the hinge. Resolve the contact impulse
        // against the deck normal then share tangential speed with its angular inertia.
        // On soft sand both restitution and rolling distance fall sharply.
        void StepCan(LooseCan c)
        {
            const float dt=CanStep;
            c.steps++;
            c.dy-=9.81f*dt;
            c.centre+=new Vector3(c.dx,c.dy,c.dz)*dt;
            c.axle=Quaternion.AngleAxis(c.spin*dt*Mathf.Rad2Deg,Vector3.right)*c.axle;
            float z=c.centre.z;
            bool down=z>=runway;
            float k=z>=0 && !down?grade:0;
            float ground=down?sandHeight:z<0?cabinHeight:sillHeight-grade*z;
            float ny=1f/Mathf.Sqrt(1+k*k), nz=k*ny;
            float gap=(c.centre.y-ground)*ny-c.radius;
            if(gap>=0)return;
            c.centre.y-=gap/ny;
            float approach=c.dy*ny+c.dz*nz;
            if(approach>=0)return;
            float restitution=approach<-.57f?(down?.33f:.50f):0f;
            float impulse=-(1f+restitution)*approach;
            c.dy+=impulse*ny;
            c.dz+=impulse*nz;
            float slip=c.dz*ny-c.dy*nz+c.spin*c.radius;
            float friction=Mathf.Clamp(slip*.48f,-impulse*.24f,impulse*.24f);
            c.dz-=friction*ny;
            c.dy+=friction*nz;
            c.spin-=friction/c.radius;
            c.dx=Mathf.MoveTowards(c.dx,0f,impulse*.178f);
            // Lighter rear pair lose the last of their roll in the churned sand.
            float sandDrag=c.start<11.60f?4.7f:c.start<11.70f?8.6f:13.1f;
            float drag=dt*(down?sandDrag:.37f);
            c.dz=Mathf.MoveTowards(c.dz,0f,drag);
            c.spin=Mathf.MoveTowards(c.spin,0f,drag/c.radius);
        }
    }
}

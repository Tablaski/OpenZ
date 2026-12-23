// OpenZ (GPL-3.0). The first-person mesh and its hardpoints live in the
// same coordinate frame. UnitAim still chooses the live firing tube.
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzFpsView
    {
        readonly Dictionary<Transform,Vector3> sockets = new Dictionary<Transform,Vector3>();
        Transform proxy, spinBarrel, secondBarrel;
        Quaternion spinBind;
        Vector3 spinCentre, spinOffset, twinOffset;
        float spinTime, spinSpeed, spinAngle;
        OzHovercraftView hover;
        Vector3 hoverMouth;
        bool FromHatch => unit.Kind==ZKind.Vehicle && (unit.Type=="apc" || unit.Type=="crane");

        // A passenger can be inside the hull without a visible rifle in the world.
        // Reuse the same held prop, team material and authored attachments.
        Transform DriverProp()
        {
            string key=unit.Type=="apc" ? unit.CrewWeaponType : "grunt";
            switch(key)
            {
                case "psycho":case "grunt":case "laser":case "pyro":case "sniper":case "tough":case "electrobot":break;
                default:key="grunt";break;
            }
            string actor=char.ToUpperInvariant(key[0])+key.Substring(1);
            var art=Resources.Load<OzRobotArt>("OpenZ/RobotV2/"+actor);
            if(!art || !art.prop) return null;
            var model=new GameObject("BS01_Weapon_"+actor);
            model.SetActive(false);
            model.transform.SetParent(transform,false);
            model.AddComponent<MeshFilter>().sharedMesh=art.prop;
            model.AddComponent<MeshRenderer>().sharedMaterial=art.Palette(unit.Owner);
            foreach(var a in art.anchors)
            {
                if(!string.IsNullOrEmpty(a.parentBone)) continue;
                var marker=new GameObject(a.name).transform;
                marker.SetParent(model.transform,false);
                marker.localPosition=a.local;
            }
            proxy=model.transform;
            return proxy;
        }

        Transform flashRoot;
        Vector3 ignitionSocket;
        float ignitionSize, ignitionTime;
        // The particle system's soft birth begins after the projectile has
        // moved. Light the socket on discharge, updating after the recoil pose.
        void LightSocket()
        {
            if(ignitionSize<=0f || !flashRoot) return;
            float age=Time.time-ignitionTime;
            if(age>=.046f || age<0f){ ignitionSize=0f;return; }
            var fx=OpenZFxPlayer.I;
            if(!fx) return;
            var at=flashRoot.TransformPoint(ignitionSocket);
            float k=1f-age/.046f;
            fx.DrawHalo(at,ignitionSize*(1.17f-.17f*k),new Color(1f,.57f,.19f),1.25f*k*k);
            fx.DrawHalo(at,ignitionSize*.47f,new Color(1f,.89f,.52f),2.95f*k);
        }
        internal static Transform FlashRoot
        {
            get
            {
                if (!I || !I.gunPivot) return null;
                if (!I.flashRoot)
                {
                    I.flashRoot=new GameObject("Firing sockets").transform;
                    I.flashRoot.SetParent(I.gunPivot,false);
                    // The view weapon may be a miniature. Keep particle
                    // velocities, sizes and life in world metres.
                    I.flashRoot.localScale=Vector3.one/Mathf.Max(.0001f,I.gunPivot.lossyScale.x);
                }
                return I.flashRoot;
            }
        }

        void ClearMount()
        {
            if (flashRoot && OpenZFxPlayer.I) OpenZFxPlayer.I.HoldSight(null);
            ClearCoil();
            flashRoot=null; ignitionSize=0f;
            if(proxy) Destroy(proxy.gameObject);
            proxy=null;
            sockets.Clear();
            spinBarrel=secondBarrel=null;
            hover=null;
            spinTime=spinSpeed=spinAngle=0;
            twinOffset=Vector3.zero;
        }

        Vector3 CurrentOrigin()
        {
            if (rotaryGun && rotaryGun.Active) return rotaryGun.Mouth(true);
            if (hover && spinBarrel) return spinBarrel.TransformPoint(hoverMouth);
            if (sockets.Count!=0 && view.ActiveBarrel && sockets.TryGetValue(view.ActiveBarrel,out var local))
                return gunPivot.TransformPoint(local);
            return gunPivot.TransformPoint(socketLocal);
        }

        internal static bool Socket(UnitView v,Transform tube,out Vector3 p)
        {
            if(Viewed(v) && tube && I.sockets.TryGetValue(tube,out var local))
            {
                p=I.gunPivot.TransformPoint(local);
                return true;
            }
            p=default;
            return false;
        }

        internal static bool HoverPulse(UnitView v,bool left,float portAngle,out Vector3 pos)
        {
            if(Viewed(v) && I.hover && I.spinBarrel && I.secondBarrel)
            {
                // Both packs are at the same scale. Offset to the bore that fires.
                var centre=left ? I.spinBarrel : I.secondBarrel;
                pos=centre.TransformPoint(I.hoverMouth)+I.gunPivot.TransformVector(
                    .107f*new Vector3(Mathf.Cos(portAngle),Mathf.Sin(portAngle),0));
                return true;
            }
            pos=default;
            return false;
        }

        void FitMount(Transform root,Matrix4x4 w2l,Vector3 axis,Vector3 up,Vector3 side,
            float lo,float hi,float ua,float ub,float sa,float sb)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
            {
                if(!t.name.Contains("Muzzle") || t.name.Contains("Flash")) continue;
                sockets[t]=w2l.MultiplyPoint3x4(t.position);
            }
            if(unit.IsHovercraft)
            {
                hover=view.GetComponent<OzHovercraftView>();
                if(hover && hover.Port) socketLocal=w2l.MultiplyPoint3x4(hover.Port.position);
            }

            // Fit to the span at the eye; the far end of short guns used to
            // sit below the bottom edge. Leave space above the bore for sighting.
            float length=Mathf.Max(.01f,hi-lo);
            float width=Mathf.Max(.01f,sb-sa);
            float height=Mathf.Max(.01f,ub-ua);
            bool pods=unit.Type=="missile_launcher" || unit.Type=="missile_cannon";
            bool pair=unit.Type=="heavy" || unit.Type=="mammoth";
            float breadth=pods ? .69f : pair ? .385f : unit.IsHovercraft ? .16f : unit.Type=="gatling" ? .185f : .21f;
            gunScale=Mathf.Min(breadth/width,(pods ? .85f : .94f)/length);
            if(!pods && !pair && unit.Type!="howitzer") gunScale=Mathf.Min(gunScale,.265f/height);
            float reach=(Vector3.Dot(socketLocal,axis)-lo)*gunScale;
            // Keep the optical axis centered on the bore line, not the
            // trunnion. On a two-row rack the line is between both rows.
            anchorLocal=socketLocal+axis*(lo-Vector3.Dot(socketLocal,axis));
            float start=pods ? .68f : unit.IsHovercraft ? .55f : .54f;
            float depth=Mathf.Max(.45f,start+reach);
            // The projected bore sits in the lower fifth on tanks, independently
            // of barrel length. Rotate about the new grip to retain convergence.
            bool tank=pair || unit.Type=="bizon" || unit.Type=="medium" || unit.Type=="light";
            float y=tank ? -.359f : unit.IsHovercraft ? -.315f :
                    pods ? -.305f : unit.Type=="gun" ? -.414f : unit.Type=="howitzer" ? -.27f : -.295f;
            gunGrip=new Vector3(0,y*depth*(GunConverge-start)/Mathf.Max(6,GunConverge-depth),start);
        }

        void SetMount(Transform root,List<int> keep,List<MeshRenderer> originals)
        {
            if (root.name=="MechGunRecoil") CopyPods();
            if (unit.Type=="gatling" && GunRenderers.Count!=0) DrumGuard(GunRenderers[0]);
            for(int j=0;j<keep.Count;j++)
            {
                var name=originals[keep[j]].name;
                if(name!="Gun_rotor" && name!="BarrelSpin" && name!="Mech_spin" && !hover) continue;
                spinBarrel=GunRenderers[j].transform;
                spinBind=spinBarrel.localRotation;
                spinCentre=socketLocal;
                spinOffset=spinBarrel.localPosition-spinCentre;
                if(hover)
                {
                    var duplicate=Instantiate(spinBarrel.gameObject,gunPivot,false);
                    duplicate.name="OzFpsGun_BarrelR";
                    secondBarrel=duplicate.transform;
                    twinOffset=Vector3.right*(.31f/gunScale);
                    hoverMouth=spinBarrel.InverseTransformPoint(gunPivot.TransformPoint(socketLocal));
                    spinBarrel.localPosition-=twinOffset;
                    secondBarrel.localPosition+=twinOffset;
                    GunRenderers.Add(duplicate.GetComponent<MeshRenderer>());
                    gunParts++;
                    // Both real rotor copies need a fixed breech. Keep their two
                    // bearings out of the rotation and on the common recoil pivot.
                    var rotor=GunRenderers[j];
                    DrumGuard(rotor,-twinOffset,.84f);
                    DrumGuard(rotor, twinOffset,.84f);
                    UpdateMount(0f);
                }
                break;
            }
        }

        void CopyPods()
        {
            // The mech's rotary is centered. Retain the separate left and
            // right rocket housings and all four launch positions as well.
            foreach (bool left in new[]{true,false})
            {
                var pod=Named(view.transform,n=>n==(left?"MechRocketPod_L":"MechRocketPod_R"));
                if(!pod) continue;
                // Tuck the shoulder packs into the lower corners. The lower rear
                // edge stays below the sill throughout the recoil. No floating rear caps.
                var offset=anchorLocal+new Vector3((left?1f:-1f)*.675f/gunScale,-.169f/gunScale,-.285f/gunScale);
                float factor=.402f/gunScale;
                var w=pod.worldToLocalMatrix;
                foreach(var t in pod.GetComponentsInChildren<Transform>(true))
                    if(t.name.StartsWith("MechRocketMuzzle")) sockets[t]=offset+factor*w.MultiplyPoint3x4(t.position);
                foreach(var source in Solid(pod))
                {
                    var tr=new GameObject("OzFpsGun_"+source.name).transform;
                    tr.SetParent(gunPivot,false);
                    tr.gameObject.layer=source.gameObject.layer;
                    var m=w*source.transform.localToWorldMatrix;
                    tr.localPosition=offset+factor*m.MultiplyPoint3x4(Vector3.zero);
                    tr.localScale=factor*m.lossyScale;
                    tr.localRotation=m.rotation;
                    tr.gameObject.AddComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
                    var mr=tr.gameObject.AddComponent<MeshRenderer>();
                    mr.sharedMaterials=source.sharedMaterials;
                    if(source.HasPropertyBlock())
                    {
                        var properties=new MaterialPropertyBlock();
                        source.GetPropertyBlock(properties);
                        mr.SetPropertyBlock(properties);
                    }
                    mr.shadowCastingMode=ShadowCastingMode.Off;
                    mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                    GunRenderers.Add(mr);
                    gunParts++;
                    // Use the shaped metal plates, joint seams and team strips
                    // from the same launcher. A bare rear casing has no detail.
                    void Detail(string name, Vector3 p, Vector3 scale)
                    {
                        var part=Instantiate(mr,gunPivot,false);
                        part.name="OzFpsGun_"+name;
                        part.transform.localScale=Vector3.Scale(tr.localScale,scale);
                        part.transform.localPosition=offset+factor*p;
                        GunRenderers.Add(part);
                        gunParts++;
                    }
                    if(source.name.StartsWith("MechRocketRecess"))
                    {
                        Detail("Collar",new Vector3(0,.015f,.304f),new Vector3(1.275f,1.44f,2.44f));
                        Detail("FrontBand",new Vector3(0,.015f,-.314f),new Vector3(1.275f,1.438f,1.64f));
                        Detail("Rail",new Vector3(-.2f,.314f,0f),new Vector3(.087f,.12f,19f));
                        Detail("Rail",new Vector3(.2f,.314f,0f),new Vector3(.087f,.12f,19f));
                    }
                    if(source.name.StartsWith("MechRocketOwnerGlow"))
                    {
                        Detail("Team",new Vector3(0,.312f,-.022f),new Vector3(3.2f,.145f,.94f));
                    }
                }
            }
        }

        internal static bool Mounted(int id) => on && I && I.unit!=null && I.unit.Id==id && Viewed(I.view);

        // These are view-model dimensions, in metres. Only the local player's
        // weapon uses them. World tracers keep their RTS silhouette and timing.
        internal static void Discharge(OpenZFxPlayer z,Vector3 tip,Vector3 direction,bool heavy=false,bool brass=false)
        {
            if(!z || !on || !I || !I.gunPivot) return;
            Vector3 axis=direction.sqrMagnitude>.00001f ? direction.normalized : I.GunAxisWorld;
            // A finishing burst can still belong to the previous bearing.
            // Keep the muzzle plume on the barrel when the eye turns away.
            if(Vector3.Dot(axis,I.transform.forward)<.78f && I.GunAxisWorld.sqrMagnitude>.5f)
                axis=I.GunAxisWorld;
            float k=heavy ? 1.42f : 1f;
            I.ignitionSocket=FlashRoot.InverseTransformPoint(tip+axis*.029f+I.cam.transform.up*((heavy?.037f:.024f)*k));
            I.ignitionTime=Time.time;
            I.ignitionSize=(heavy?.234f:.189f)*k;
            z.EmitSight(FlashRoot,"m12_core",tip+axis*.018f,axis*.45f,.044f,.058f*k,OpenZFxCatalog.M12Core.color,.86f);
            z.EmitSight(FlashRoot,"wv2_glow",tip+axis*.054f,axis*.94f,.065f,.168f*k,OpenZFxCatalog.MuzzleConeColor,.5f);
            z.EmitChannel("leg_smoke",tip+axis*(.085f*k),axis*.63f+Vector3.up*.29f,.19f,.069f*k,OpenZFxCatalog.MuzzleSmoke,.29f);
            if(heavy)
            {
                var up=I.cam.transform.up;
                var side=I.cam.transform.right;
                float angle=Time.frameCount*2.39f;
                for(int s=0;s<5;s++,angle+=1.256637f)
                {
                    var vent=up*Mathf.Sin(angle)+side*Mathf.Cos(angle);
                    float k0=(s%2==0?.93f:1.55f);
                    z.EmitSight(FlashRoot,"m12_core",tip+axis*.051f+vent*.033f,axis*.96f+vent*k0,.056f,.048f,OpenZFxCatalog.MuzzleConeColor,.71f);
                    z.EmitSight(FlashRoot,"wv2_spark",tip+axis*.040f,axis*1.45f+vent*(k0*1.13f),.066f,.008f,OpenZFxCatalog.MuzzleConeColor,.57f);
                }
                z.AddLight(tip+axis*.38f,OpenZFxCatalog.LegLightColor,1.05f,2.4f,.078f);
            }
            if(brass) Eject(z,tip,false);
        }

        internal static void Eject(OpenZFxPlayer z,Vector3 tip,bool shotgun)
        {
            if(!on || !I || !z) return;
            var t=I.cam.transform;
            var side=t.right*(I.hover && Vector3.Dot(tip-t.position,t.right)<0f ? -1f : 1f);
            Vector3 port=tip-I.GunAxisWorld*.16f+side*.062f;
            float phase=(Time.frameCount%7)*.053f;
            Vector3 speed=side*(1.71f+phase)+t.up*(.83f+phase)-t.forward*.12f;
            z.EmitChannel("wv2_casing",port,speed,.54f,shotgun ? .066f : .039f,Color.white,1f);
        }

        internal static float OrdnanceScale(Vector3 start,Vector3 position)
        {
            float distance=Vector3.Distance(start,position);
            // Bound angular size during the first few metres, including the
            // slower section of a rocket launch. No change to impact position.
            return Mathf.SmoothStep(.085f,1f,Mathf.Clamp01(distance*.086f));
        }

        void UpdateMount(float dt)
        {
            if(!spinBarrel) return;
            if(hover && secondBarrel)
            {
                spinBarrel.localRotation=Quaternion.AngleAxis(hover.BarrelSpin,Vector3.forward)*spinBind;
                secondBarrel.localRotation=Quaternion.AngleAxis(-hover.BarrelSpin,Vector3.forward)*spinBind;
                return;
            }
            spinTime-=dt;
            spinSpeed=Mathf.MoveTowards(spinSpeed,spinTime>0 ? 730f : 0f,dt*(spinTime>0 ? 5800 : 1600));
            spinAngle=Mathf.Repeat(spinAngle+spinSpeed*dt,360f);
            var rot=Quaternion.AngleAxis(spinAngle,gunAxis);
            spinBarrel.localRotation=rot*spinBind;
            spinBarrel.localPosition=spinCentre+rot*spinOffset;
        }
    }
}

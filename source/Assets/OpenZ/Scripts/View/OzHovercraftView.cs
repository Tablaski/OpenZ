using System;
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    // One driven hull. Its visual suspension, lift and effects never move the simulation footprint.
    public sealed class OzHovercraftView : MonoBehaviour
    {
        internal const string Art = "OpenZ/Hovercraft/Hovercraft";
        internal Transform Frame, Fan, Left, Right, Port, Starboard, GripL, GripR, FootL, FootR;
        internal float Lift, FanRate;
        internal int Pulses, Plumes;
        UnitView view;
        ZGame game;
        Quaternion fanBind, leftBind, rightBind;
        float age, elevation, bank, pitch, motor, cruise, spray, rotor, spin, firing, rate, altitudeV;
        bool wreck, initial=true;
        // Grow the art and its attached effects together. Simulation stays at its 32 px footprint.
        internal const float VisualGrow=1.10f, HullScale=1.15f*VisualGrow;
        // Chassis_LOD0..2 bounds in the imported FBX in metres.
        internal const float HalfWidth=1.225f*HullScale, HalfLength=1.607f*HullScale;
        Vector3 frameRest;
        float inertia, inertiaV, pitchV;
        internal float HullPitch => pitch * Lift;
        internal static UnitView Spawn(ZGame g, ZObject o)
        {
            var parent=OzViewScans.ZodRoot();
            var root=new GameObject($"{o.Type}_rt{o.Id}");
            root.transform.SetParent(parent ? parent.transform : null, false);
            root.transform.SetPositionAndRotation(g.CenterWorld(o,false),Quaternion.Euler(0,o.HoverYaw+180,0));
            try
            {
                var h=root.AddComponent<OzHovercraftView>();
                h.game=g;
                var prefab=Resources.Load<GameObject>(Art);
                if(!prefab) throw new InvalidOperationException("Missing "+Art);
                var frame=h.Frame=Instantiate(prefab,root.transform,false).transform;
                frame.name="Hover frame";
                frame.localScale*=HullScale;
                h.frameRest=frame.localPosition;
                frame.localRotation=Quaternion.Euler(0,180,0);
                h.BindMarkers();
                var paint=root.AddComponent<TeamPaint>();
                paint.Team=o.Owner;
                paint.Apply();
                var unit=h.view=root.AddComponent<UnitView>();
                unit.Bind(g,o);
                g.Views[o.Id]=unit;
                return unit;
            }
            catch(Exception e)
            {
                root.SetActive(false);
                Destroy(root);
                Debug.LogError("[OpenZ] Hovercraft prefab error "+e);
                return null;
            }
        }
        Transform Marker(string id)
        {
            var t=Frame.Find(id);
            if(!t) throw new InvalidOperationException("Missing hovercraft pin "+id);
            return t;
        }
        void BindMarkers()
        {
            Fan=Marker("Fan"); Left=Marker("BarrelL"); Right=Marker("BarrelR");
            Port=Marker("MuzzleL"); Starboard=Marker("MuzzleR");
            GripL=Marker("GripL"); GripR=Marker("GripR"); FootL=Marker("FootL"); FootR=Marker("FootR");
            fanBind=Fan.localRotation; leftBind=Left.localRotation; rightBind=Right.localRotation;
        }
        internal VLVehicle LightSpec()
        {
            VLSocket Socket(string id,bool tail)
            {
                float z=tail?-1f:1f;
                var p=Frame.InverseTransformPoint(Marker(id).position)+Vector3.forward*(z*.015f);
                string kind=tail?"tail":"head";
                return new VLSocket { node=Frame.name, nodeScale=1f, id=id, kind=kind, colour=kind,
                    size=tail?.058f:.09f, halo=tail?.24f:.36f, directional=true,
                    rgb=tail?new[]{1f,.036f,.013f}:new[]{1f,.8f,.55f},
                    pos=new[]{p.x,p.y,p.z}, nrm=new[]{0f,0f,z},
                    root=new[]{-p.x,p.y,-p.z}, rootNrm=new[]{0f,0f,-z} };
            }
            var l=Socket("HeadlightL",false); var r=Socket("HeadlightR",false);
            return new VLVehicle { type=ZHovercraft.Type, label="Hovercraft", brake=true,
                sockets=new[]{l,r,Socket("TailL",true),Socket("TailR",true)},
                headlight=new VLHeadlight { node=Frame.name, sockets=new[]{l.id,r.id}, root=new[]{0f,l.root[1],l.root[2]},
                    rgb=l.rgb, colour="head", pitch=11f, spotAngle=76f, range=14f, intensity=19f,
                    beamLength=5.1f, beamAngle=14f, pitchBeam=7f,
                    pool=new VLPool { z=-4.5f, width=4.2f, length=6.9f, height=2.3f } } };
        }
        // A shared, soft footprint under the air cushion. Draw it separately so it
        // never affects steering bounds, picking, paint or the silhouette of the LODs.
        static Mesh shadeQuad;
        static Material shadeMaterial;
        static readonly int Depth=Shader.PropertyToID("_Shadow");
        MaterialPropertyBlock shade;
        int shadowFrame=-1;
        void Footprint(Vector3 p,float floor,Quaternion orientation)
        {
            if(shadowFrame==Time.frameCount) return;
            shadowFrame=Time.frameCount;
            if(!shadeMaterial)
            {
                var shader=Resources.Load<Shader>("OpenZ/FX/OzUeBlastFxV3Shadow");
                if(!shader) return;
                shadeMaterial=new Material(shader){hideFlags=HideFlags.DontSave,name="Skirt contact"};
                shadeMaterial.SetColor("_Tint",new Color(.31f,.29f,.30f,1f));
            }
            if(!shadeQuad)
            {
                shadeQuad=new Mesh {hideFlags=HideFlags.DontSave, name="Skirt footprint"};
                shadeQuad.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
                shadeQuad.uv=new[]{Vector2.zero, Vector2.up, Vector2.one, Vector2.right};
                shadeQuad.triangles=new[]{0,1,2,0,2,3};
                shadeQuad.RecalculateBounds();
                shadeQuad.UploadMeshData(true);
            }
            float gap=Mathf.Max(0,p.y-floor);
            float strength=Mathf.Lerp(.72f,.24f,Mathf.Clamp01(gap/1.26f));
            p.y=floor+.037f;
            shade??=new MaterialPropertyBlock();
            shade.SetVector(Depth,new Vector4(strength,0,0,0));
            var rp=new RenderParams(shadeMaterial) {matProps=shade,layer=gameObject.layer,receiveShadows=false,
                shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off,lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off};
            var size=new Vector3(3.35f*VisualGrow+.42f*gap,1,4.14f*VisualGrow+.42f*gap);
            Graphics.RenderMesh(rp,shadeQuad,0,Matrix4x4.TRS(p,orientation,size));
        }
        float Surface(Vector3 p)
        {
            float y=view.EntryDeck.At(p.x,p.z,game.GroundY(p.x,p.z));
            if(OzLava.SurfaceAt(p,out var lava)) return Mathf.Max(y,lava);
            if(OzWaterLanding.OpenWaterAt(p,y,out var wet)) return Mathf.Max(y,wet);
            return y;
        }
        // Lift the whole skirt over both banks, bridge ends, and any intact rail sections.
        // Climb before contact, ease down on the far side. Do not copy a tank's bow dip.
        internal void Place(ref Vector3 pos, float yaw,float modelYaw,float dt)
        {
            if(wreck) return;
            var o=view.Obj;
            bool driven=o.HoverCrewed && CaptureHold.Shown(o)!=Team.Neutral;
            bool visible=!OzFogOfWar.Covers(o) && !ZodBriefing.EndingHides(view);
            dt=initial||game.paused?0:Mathf.Min(.10f,dt);
            age+=dt;
            float response=1f-Mathf.Exp(-7*dt);
            motor=Mathf.MoveTowards(motor,driven?1:0,dt*(driven?1.18f:1.04f));
            Lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.98f,motor));
            var vel=new Vector3(o.HoverVelocityX,0,-o.HoverVelocityY);
            var speed=driven?Mathf.Clamp01(o.HoverDrive):0;
            cruise=Mathf.Lerp(cruise,speed,response);
            var q=Quaternion.Euler(0,yaw,0);
            var f=q*Vector3.forward;
            var r=q*Vector3.right;
            float body=Surface(pos);
            var right=HalfWidth*r; var nose=HalfLength*f;
            float hard=Mathf.Max(body,Mathf.Max(Surface(pos+nose),Surface(pos-nose)));
            hard=Mathf.Max(hard,Mathf.Max(Surface(pos+right),Surface(pos-right)));
            var side=.76f*right;
            var fore=.80f*nose;
            hard=Mathf.Max(hard,Mathf.Max(Surface(pos+fore+side),Surface(pos+fore-side)));
            hard=Mathf.Max(hard,Mathf.Max(Surface(pos-fore+side),Surface(pos-fore-side)));
            float phase=o.Id*2.399963f;
            float bob=.058f*Mathf.Sin(2.84f*age+phase)+.018f*Mathf.Sin(4.13f*age+phase*.6f);
            float flight=Lift*(.36f+.045f*cruise+bob*(1f-.45f*cruise));
            // Clear the sprung skirt's leading lip when banking over a gate ramp.
            float margin=view.EntryDeck.Active ? .069f : .012f;
            float target=OzBridgeRails.HoverClearance(pos,nose,right,Mathf.Max(hard+margin,body+flight));
            if(game.level==OzCity.Finale)target=OzHoverRubble167.Clearance(game,pos,f,r,target,Lift,bank,pitch);
            if(initial) elevation=target;
            else if(dt>0) elevation=Mathf.Max(target,Mathf.SmoothDamp(elevation,target,ref altitudeV,.135f,12f,dt));
            pos.y=elevation;
            if(visible) Footprint(pos,body,q);
            var direction=speed>0?vel.normalized:Vector3.zero;
            float rest=1f-.67f*cruise;
            float drift=rest*(.064f*Mathf.Sin(age*2.06f+phase)+.022f*Mathf.Sin(age*3.48f+phase*.45f));
            // Keep the driver's sockets, lights and outlets on the same sprung frame. No gameplay displacement.
            Frame.localPosition=frameRest-Vector3.right*(drift*Lift);
            float roll=-Vector3.Dot(r,direction)*cruise*4.3f+rest*(1.68f*Mathf.Sin(2.06f*age+phase-.53f)+.41f*Mathf.Sin(3.48f*age+phase*.45f));
            bank=Mathf.Lerp(bank,roll,response);
            if(dt>0)
            {
                float accel=driven ? Mathf.Clamp(o.HoverAcceleration,-1,1) : 0;
                inertia=Mathf.SmoothDamp(inertia,accel,ref inertiaV,.105f,15f,dt);
                float foreAft=Vector3.Dot(f,direction);
                // Nose lifts on takeoff, settles in cruise and dips through braking, then returns to equilibrium.
                float wave=rest*(.84f*Mathf.Sin(2.84f*age+phase-.7f)+.24f*Mathf.Sin(age*4.13f+phase));
                float desired=wave+foreAft*cruise*.85f-inertia*4.6f;
                pitch=Mathf.SmoothDamp(pitch,desired,ref pitchV,.13f,34f,dt);
            }
            transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw+modelYaw,0));
            Frame.localRotation=Quaternion.Euler(0,180,0)*Quaternion.Euler(pitch*Lift,0,bank*Lift);
            FanRate=Mathf.Sqrt(motor)*(415+cruise*702);
            rotor=Mathf.Repeat(rotor+dt*FanRate,360);
            Fan.localRotation=fanBind*Quaternion.AngleAxis(rotor,Vector3.forward);
            firing=Mathf.Max(0,firing-dt);
            rate=Mathf.MoveTowards(rate,firing>0&&driven?835f:0f,(firing>0?6600:1690)*dt);
            spin=Mathf.Repeat(spin+rate*dt,360);
            Left.localRotation=leftBind*Quaternion.AngleAxis(spin,Vector3.forward);
            Right.localRotation=rightBind*Quaternion.AngleAxis(-spin,Vector3.forward);
            if(dt>0 && visible && motor>.19f && (spray-=dt)<=0 && OpenZFxPlayer.I)
            {
                var at=pos; at.y=body;
                Wash(at,direction,driven);
            }
            Engine(driven,visible,dt);
            initial=false;
        }
        void Wash(Vector3 at, Vector3 dir,bool driven)
        {
            var fx=OpenZFxPlayer.I;
            float gust=driven?Mathf.Max(cruise,1-Lift):.18f;
            float phase=(Plumes++*2.399963f)+view.Obj.Id;
            var radial=new Vector3(Mathf.Cos(phase),0,Mathf.Sin(phase));
            var tail=at-dir*cruise*(1.10f*VisualGrow);
            float bed=game.GroundY(at.x,at.z);
            if(OzLava.SurfaceAt(at,out var y) && bed<=y+.03f)
            {
                fx.LavaSteam(tail,.38f+gust*.23f);
                // No splash rings on lava. Steam should stay just above the melt.
                spray=.38f;
            }
            else if(!OzL10IceWalk.Solid(at)&&OzWaterLanding.OpenWaterAt(at,bed,out var water))
            {
                // A wake follows velocity, even during a sideways strafe. Emit on
                // the water plane, never the hull, deck or interpolated height.
                float force=Mathf.Clamp01(1f-(elevation-water-.40f)*.58f);
                if(force>.05f) Wake(fx,tail,dir,radial,gust,force);
                spray=.174f-.108f*cruise;
            }
            else
            {
                bool frost=OzL10IceWalk.Solid(at);
                if(!frost && (OnDeck() || AnticSpot.WaterMeshAt(fx,at)))
                {
                    // Metal decking and banks do not throw up clouds of sand.
                    spray=.10f;
                    return;
                }
                bool paved=!frost && OpenZFxPlayer.ClassAt(at)==ZClass.Road;
                var tint=frost?new Color(.84f,.92f,.98f):paved?new Color(.60f,.57f,.53f):new Color(.82f,.68f,.48f);
                int n=gust>.53f?3:2;
                for(int i=0;i<n;++i)
                {
                    var drift=i==0?radial:i==1?-radial:Vector3.Cross(Vector3.up,radial);
                    var v=drift*(1.1f+gust*.90f)-dir*cruise+Vector3.up*(.37f+gust*.42f);
                    fx.EmitChannel("m12_smoke",tail+drift*(1.08f*VisualGrow)+Vector3.up*.11f,v,
                        .65f+.41f*gust,.68f+.64f*gust,tint,(.16f+.15f*gust)*Mathf.Sqrt(motor)*(paved?.38f:1f));
                }
                spray=.185f-.108f*gust;
            }
        }
        bool OnDeck()
        {
            var lanes=game.World?.Pathing?.BridgeLanes;
            if(lanes==null) return false;
            var o=view.Obj;
            for(int i=0;i<lanes.Count;i++)
                foreach(var b in lanes[i].Objects)
                    if(!b.Destroyed && o.CenterX>=b.LocX && o.CenterX<b.LocX+b.WidthPix &&
                        o.CenterY>=b.LocY && o.CenterY<b.LocY+b.HeightPix) return true;
            return false;
        }
        // Separate, bounded channel so a fleet cannot consume the pool
        // used for splash impacts. Flecks are lit and broken up by world noise.
        const string Foam="oz_hovercraft_foam";
        void Wake(OpenZFxPlayer fx,Vector3 centre,Vector3 travel,Vector3 seed,float gust,float force)
        {
            if(!fx.HasChannel(Foam))
            {
                fx.UeAddChannel(new FxChannelDef { name=Foam, shape=FxShape.Foam, capacity=480,
                    queue=3005, opaqueness=1f, tint=Color.white, intensity=1f, lit=1f, flat=true,
                    sizeCurve=FxSizeCurve.Lerp, sizeEnd=1.6f, alphaCurve=FxAlphaCurve.PopFade });
                if(!fx.HasChannel(OzWaterSplash.Mist))
                    foreach(var d in OzWaterSplash.Defs()) if(d.name==OzWaterSplash.Mist) fx.UeAddChannel(d);
            }
            Color foam=OzWaterSplash.Tint(OpenZFxCatalog.RippleColorFor(game.level),.49f);
            var side=travel.sqrMagnitude>.01f?Vector3.Cross(Vector3.up,travel):seed;
            float intensity=(.11f+.17f*gust)*force*Mathf.Sqrt(motor);
            for(int i=-1;i<=1;i++)
            {
                if(i==0 && (cruise<.33f || (Plumes&1)!=0)) continue;
                float variation=i<0?seed.x:i>0?seed.z:-seed.z;
                var outflow=side*i;
                var p=centre+(outflow*(.85f+.14f*variation)+seed*.17f)*VisualGrow;
                if(!OzWaterLanding.OpenWaterAt(p,out var level) || OzL10IceWalk.Solid(p) || OzLava.SurfaceAt(p,out _)) continue;
                p.y=level+.034f;
                var drift=outflow*(.65f+.43f*gust+.21f*variation)-travel*.28f;
                fx.EmitChannel(Foam,p,drift,.68f+.29f*gust+.19f*variation,.70f+.32f*gust-.16f*variation,
                    foam,intensity*(i==0?.56f:1f));
                if(gust>.32f && i==((Plumes&1)==0?1:-1))
                    fx.EmitChannel(OzWaterSplash.Mist,p+Vector3.up*.085f,drift*.68f+Vector3.up*.42f,
                        .61f+.15f*variation,.52f-.11f*variation,foam,intensity*.38f);
            }
        }
        internal float BarrelSpin => spin;
        internal Vector3 Pulse()
        {
            bool left=(Pulses++&1)==0;
            var t=left?Port:Starboard;
            firing=.17f;
            float a=(spin+((Pulses-1)/2%6)*60f)*Mathf.Deg2Rad*(left?1:-1);
            if (OzFpsView.HoverPulse(view,left,a,out var first)) return first;
            var from=t.position+(.107f*HullScale)*(Frame.right*Mathf.Cos(a)+Frame.up*Mathf.Sin(a));
            var fx=OpenZFxPlayer.I;
            if(fx && !OzMotion.Reduced && !game.paused && view && view.Obj.HoverCrewed && !OzFogOfWar.Covers(view.Obj) && !ZodBriefing.EndingHides(view))
            {
                // A short world-space glint remains legible at the normal strategy camera distance.
                var hot=from+Frame.forward*.20f;
                float size=(Pulses%3==0)?1.02f:.87f;
                fx.EmitChannel("m12_core",hot,Frame.forward*.48f,.087f,size,OpenZFxCatalog.M12Core.color,1f);
                fx.EmitChannel("wv2_glow",hot+Frame.forward*.15f,Vector3.zero,.056f,size*.46f,OpenZFxCatalog.MuzzleConeColor,.72f);
                OzHoverDebris.Scatter(fx,game,view,Frame,left?Left:Right,Pulses);
            }
            return from;
        }
        internal void Defeat()
        {
            wreck=true;
            Silence();
        }
        void OnDisable(){ Silence(); }
        AudioSource spool, idle;
        static AudioClip start,run,stop;
        float loopGain,elapsed;
        bool engaged;
        void Silence()
        {
            if(spool) spool.Stop();
            if(idle) idle.Stop();
            loopGain=elapsed=0;
            engaged=false;
        }
        AudioSource Voice(string name, bool looping,CombatAudio mix)
        {
            var go=new GameObject(name);
            go.transform.SetParent(transform,false);
            var s=go.AddComponent<AudioSource>();
            s.playOnAwake=false;
            s.dopplerLevel=0;
            s.volume=0;
            s.loop=looping;
            s.priority=looping?194:144;
            mix.Configure(s,go.AddComponent<AudioLowPassFilter>(),CombatAudio.Profile.Field,85f*mix.RangeScale);
            return s;
        }
        internal bool HasSound => start && run && stop && idle && spool && idle.clip==run;
        internal float ImpellerPitch => idle?idle.pitch:0;
        internal float ImpellerGain => loopGain;
        const string Sound="OpenZ/Hovercraft/Audio/";
        void Engine(bool driven,bool visible,float dt)
        {
            var mix=CombatAudio.I;
            if(!mix||!visible||wreck)
            {
                if(engaged||loopGain>0||spool&&spool.isPlaying) Silence();
                return;
            }
            if(dt<=0)
            {
                if(spool) spool.volume=0;
                if(idle) idle.volume=0;
                return;
            }
            if(!driven&&!spool) return;
            if(!idle)
            {
                if(!start) start=Resources.Load<AudioClip>(Sound+"Startup");
                if(!run) run=Resources.Load<AudioClip>(Sound+"Loop");
                if(!stop) stop=Resources.Load<AudioClip>(Sound+"Shutdown");
                idle=Voice("Hovercraft impeller",true,mix);
                spool=Voice("Hovercraft ignition",false,mix);
                idle.clip=run;
            }
            if(engaged!=driven)
            {
                engaged=driven;
                elapsed=0;
                spool.Stop();
                if(driven&&motor>.86f) elapsed=1.15f; // reappears from fog already running
                else
                {
                    spool.clip=driven?start:stop;
                    if(spool.clip) spool.Play();
                }
            }
            float gain=.51f*mix.LoopBusGain*OzMixTrim.CaLin("engine_loop");
            elapsed+=dt;
            float blend=driven?Mathf.Clamp01((elapsed-1)/.15f):0;
            spool.volume=gain*1.12f*(1-blend);
            loopGain=Mathf.MoveTowards(loopGain,blend,dt/(driven?.15f:.13f));
            if(loopGain>0)
            {
                if(!idle.isPlaying&&run) idle.Play();
                idle.volume=gain*loopGain*(.62f+.38f*cruise);
                idle.pitch=.96f+.28f*cruise;
            }
            else if(idle.isPlaying) idle.Stop();
        }
    }
}

// OpenZ (GPL-3.0). The last shot follows the live simulation, including its
// delayed impacts, fragments and ragdolls. It never respawns a camera or a unit.
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzFpsFeel
    {
        const float OrbitDuration = 2.46f;
        internal static bool DeathOrbit => inst && inst.deathShot;
        // The render-facing events run after simulation and controls. Share the
        // normal impact scheduling with audio, passengers and crew exits.
        internal static bool Features(ZObject o) =>
            o!=null && DeathOrbit && OzFpsView.I && ReferenceEquals(OzFpsView.I.Unit,o);

        // Only a bare, instantaneous visual break-up needs a few simulation
        // ticks of lead-in. Leave timed hits, collisions and landings alone.
        internal static float BreakDelay(ZObject o) =>
            AtDeath(o) && !o.IsShuttle ? (o.IsGeneralBike ? .099f : o.Kind==ZKind.Robot ? .048f : .072f) : 0f;

        // Crew events can run before the FPS controller has processed the
        // death in the same Update. Keep both crew and hull on the same beat.
        static bool AtDeath(ZObject o) => Features(o) ||
            (o != null && o.Destroyed && inst && inst.viewOn && !inst.legacy && GlideOn &&
             OzFpsView.I && ReferenceEquals(OzFpsView.I.Unit,o) && inst.CanBeginDeathOrbit());

        bool deathBike, deathShip, deathInTransit;
        float sightClearance;
        bool deathShot, deathPlanned, deathRobot, deathFast;
        float deathAge, deathYaw, deathSide, deathSize, deathSweep, deathClimb;
        float deathLiftAt, deathStartPitch, deathEndPitch, deathEndDistance, deathInitialSpan;
        float deathScale0, deathWritten, deathSkip;
        Vector3 deathSite, deathAim, deathDrift, deathVelocity, deathBoard;
        Transform deathChest;
        Pose deathEye;
        float deathFov;
        static float EaseShot(float a,float b,float x) => Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a,b,x));
        static float ShotYaw(Vector3 d) => Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;

        bool CanBeginDeathOrbit()
        {
            var v=OzFpsView.I;
            var gm=ZGame.I;
            if (!v || !cam || !rts || !rts.isActiveAndEnabled || !cam.isActiveAndEnabled
                || !gm || gm.paused || gm.World==null || Interrupt() || OzTacticalPause.Busy
                || Time.timeScale<=0f || v.Unit==null || !v.Unit.Destroyed) return false;

            return true;
        }

        bool BeginDeathOrbit()
        {
            if (!CanBeginDeathOrbit()) return false;
            var v=OzFpsView.I;
            // Out runs in Update before the camera is put back on the board.
            // Retain the actual final view, including death during an entry.
            var unit=v.Unit;
            deathSite=OzFpsView.LastLeavePos;
            deathEye=new Pose(transform.position,transform.rotation);
            deathRobot=unit.Kind==ZKind.Robot;
            deathFov=Mathf.Lerp(aFov, OzFpsView.FovDeg, CameraShare(g));
            deathYaw=ShotYaw(deathEye.rotation*Vector3.forward);
            float eyeAbove=Mathf.Clamp(eyeLast.position.y-deathSite.y,.8f,5.6f);
            float width=Mathf.Max(unit.WidthPix,unit.HeightPix)*.125f;
            deathSize=deathRobot ? Mathf.Clamp(eyeAbove*2f,4.35f,6.15f)
                : Mathf.Clamp(Mathf.Max(eyeAbove*2.36f,width*1.98f),8.35f,12.25f);
            deathBike=unit.IsGeneralBike;
            deathShip=unit.IsShuttle;
            deathInTransit=gliding && dir>0 && Vector3.Distance(deathEye.position,deathSite)>deathSize*.85f;
            deathVelocity=Vector3.zero;
            if (unit.Type==ZEvilZod.Type)deathSize=7.65f;
            if (deathBike) deathSize=9.55f;
            if (unit.Type==ZBigTanks.Mammoth || unit.Type==ZBigTanks.Bizon) deathSize=unit.Type==ZBigTanks.Mammoth ? 12.85f : 12.35f;
            if (unit.IsShuttle) deathSize=17.2f;
            // Include the helmet, the crew as they leave the hatch and the full
            // shoulder tube. A narrow, fixed chase distance cut them on the first frame.
            bool shoulder=unit.Type=="tough";
            float lift=deathRobot ? (shoulder?.66f:.58f) : deathBike?.425f:deathShip?.325f:.535f;
            deathAim=deathSite+Vector3.up*Mathf.Max(.72f,eyeAbove*lift);
            sightClearance=deathRobot ? (unit.Type=="sniper"?1.028f:shoulder?.845f:.782f)
                : deathBike?.572f:deathShip?.774f:unit.IsHovercraft?.57f:(unit.HasLid || unit.Type=="jeep")?.693f:.611f;
            // Clear our own cut before LateUpdate detaches pieces. A renderer
            // that leaves the hierarchy won't participate in later fade scans.
            foreach (var kv in fades) if (kv.Value.own) Restore(kv.Value);
            v.DetailAtDeath();
            deathDrift=Vector3.zero;
            deathChest=null;
            // The skeleton can fly independently of the view root. The same
            // bone is animated before impact and simulated afterwards.
            if (deathRobot && v.View && !v.View.Popped)
            {
                var anim=v.View.GetComponentInChildren<Animator>(true);
                if (anim && anim.isHuman) deathChest=anim.GetBoneTransform(HumanBodyBones.Chest);
                if (!deathChest) deathChest=BodyBone(v.View.transform);
            }
            if (deathRobot && v.View) v.View.KeepFirstPersonGrip();
            deathAge=deathSkip=deathWritten=0f;
            deathScale0=Time.timeScale;
            deathShot=true;
            deathFast=deathPlanned=planReturn=restoreFocus=pendingLook=false;
            dir=-1; gliding=true; glideStart=Time.unscaledTime;
            gv=0f; gT=0f; GlidesOut++;
            Whoosh(WhooshOutPitch);
            return true;
        }

        static Transform BodyBone(Transform t)
        {
            string key=t.name;
            if (key=="Spine1" || key=="mixamorigSpine1" || key=="mixamorig:Spine1") return t;
            for(int i=0;i<t.childCount;i++)
            {
                var b=BodyBone(t.GetChild(i));
                if (b) return b;
            }
            return null;
        }

        // Unity has already applied the preceding scale to this frame's
        // delta and fixed steps. Restore it before the UI can store a paused
                                                                   
        internal static void RestoreOrbitStep()
        {
            if (inst && inst.deathWritten>0f) inst.GiveClockBack();
        }
        void GiveClockBack()
        {
            if (deathWritten>0f && Mathf.Approximately(Time.timeScale,deathWritten))
                Time.timeScale=deathScale0;
            deathWritten=0f;
        }
        void ReleaseDeathOrbit()
        {
            GiveClockBack();
            deathShot=false;
            deathChest=null;
            var v=OzFpsView.I;
            if (v) v.EndDeathHud();
        }
        void SkipDeathOrbit()
        {
            if (deathFast) return;
            deathFast=true; deathSkip=deathAge;
        }

        float PathTop(Vector3 p)
        {
            var scene=ZGame.I;
            float top=scene.TerrainY(p.x,p.z)+.68f;
            var life=AmbientLife.I;
            if (life) top=life.OrbitRoof(p,top);
            float edge=Mathf.Min(Mathf.Min(p.x,-p.z),Mathf.Min(rts.mapSizeMeters.x-p.x,rts.mapSizeMeters.y+p.z));
            if (edge<.7f) top=Mathf.Max(top,18f+Mathf.Max(0f,-edge)*.6f);
            return top;
        }

        // Make one move from the actual view to north (or the player's
        // rotated board). A changing look-at point is not a camera heading.
        // Freeze both endpoints, including zoom, at impact. Resolve obstructions
        // ahead of the shot, never by steering away on the current frame.
        static float Rail(float a,float b,float t)
        {
            float v=Mathf.InverseLerp(a,b,t);
            return v*v*v*(10f+v*(6f*v-15f));
        }

        static float ArcProgress(float t)
            {
            // Integrate an eased speed, rather than a chain of position keys.
            // There is one direction and one cruise speed, including across north.
            const float launch=.47f, coast=1.48f, stop=2.28f, brake=stop-coast;
            float x=Mathf.Clamp01(t/launch), y=Mathf.Clamp01((t-coast)/brake);
            float run=launch*x*x*x*(1f-.5f*x)+Mathf.Clamp(t-launch,0,coast-launch)
                +brake*(y-y*y*y*(1f-.5f*y));
            return run/(coast-.5f*launch+.5f*brake);
        }

        static float RiseProgress(float t)
            => .36f*EaseShot(0f,.59f,t)+.64f*Rail(.08f,2.31f,t);

        static float LastLeg(float t)
            => .43f*EaseShot(.82f,OrbitDuration,t)+.57f*Rail(1.13f,OrbitDuration,t);

        // Negative exp has its highest speed on impact. The moving subject
        // stays large through the slow beat. Grow in projected size units
        // (tan of the half angle) so tightening the lens can never push in.
        float RailRadius(float t,float span,float lens)
        {
            float burst=1f-Mathf.Exp(-6.48f*t);
            float launch=sightClearance;
            float baseRange=deathSize*(launch+Mathf.Max(0f,.994f-launch)*burst
                +.31f*EaseShot(.02f,1.82f,t));
            float close=baseRange*Mathf.Tan(.5f*deathFov*Mathf.Deg2Rad);
            close=Mathf.Max(close,deathInitialSpan);
            float target=deathEndDistance*Mathf.Tan(.5f*aFov*Mathf.Deg2Rad);
            float extent=Mathf.Min(close,target);
            return extent*Mathf.Pow(target/Mathf.Max(.001f,extent),span)
                /Mathf.Max(.01f,Mathf.Tan(.5f*lens*Mathf.Deg2Rad));
        }

        float RailPitch(float t)
        {
            float baseline=Mathf.Lerp(deathStartPitch,deathEndPitch,RiseProgress(t));
            float top=Mathf.Max(deathStartPitch,deathClimb);
            if(top<=deathStartPitch) return baseline;
            float rise=EaseShot(0f,deathLiftAt,t);
                                                                       
            float high=Mathf.Lerp(deathStartPitch,top,rise);
            high=Mathf.Lerp(high,deathEndPitch,Rail(Mathf.Max(deathLiftAt,.62f),OrbitDuration,t));
            return Mathf.Max(high,baseline);
        }

        // If already looking along the map axis, slide across the shoulder
        // for parallax, rather than inventing a yaw and having to undo it.
        float Shoulder(float t)
            => deathSide*deathSize*(.21f+.79f*EaseShot(0f,.59f,t))*(1f-Rail(.87f,OrbitDuration,t));

        float TestRail(float sweep,float slide,out float high,out float by)
        {
            high=deathStartPitch;
            by=.5f;
            float score=Mathf.Abs(sweep)*.008f;
            for(int i=1;i<=27;i++)
            {
                float t=.031f+(i-1)*.076f;
                float angle=deathYaw+sweep*ArcProgress(t);
                Quaternion heading=Quaternion.Euler(0,angle,0);
                Vector3 ray=heading*Vector3.back;
                float span=LastLeg(t);
                float lens=Mathf.Lerp(deathFov,aFov,span);
                float d=RailRadius(t,span,lens);
                float pitch=Mathf.Lerp(deathStartPitch,deathEndPitch,RiseProgress(t));
                float reach=d*Mathf.Cos(Mathf.Deg2Rad*pitch);
                Vector3 drift=heading*Vector3.right*(slide*deathSize*(.21f+.79f*EaseShot(0f,.59f,t))*(1f-Rail(.87f,OrbitDuration,t)));
                Vector3 at=Vector3.Lerp(deathAim,deathBoard,span);
                // Consult the full sightline on close holds. Stop checking
                // through the far end of the move where the RTS owns the view.
                for (int j=1;j<=4;j++)
                {
                    float f=j*.25f;
                    Vector3 p=at+(ray*reach+drift)*f;
                    float h=PathTop(p)-at.y;
                    // If the aim ray barely misses a pillar, it can still
                    // cover the shoulders. Prefer the clearer shoulder over a
                    // narrow ray past the near edge. The lift stays analytic.
                    if (Mathf.Abs(slide)>.01f && t<1.38f)
                    {
                        Vector3 side=heading*Vector3.right*Mathf.Min(1.6f,deathSize*.25f);
                        float silhouette=at.y+d*Mathf.Sin(Mathf.Deg2Rad*pitch)*f;
                        if(PathTop(p-side)>silhouette) score+=.14f*(1f-span);
                        if(PathTop(p+side)>silhouette) score+=.14f*(1f-span);
                    }
                    if(h<=d*Mathf.Sin(Mathf.Deg2Rad*pitch)*f) continue;
                    float theta=Mathf.Atan2(h,Mathf.Max(.3f,reach*f))*Mathf.Rad2Deg;
                    if(theta<=pitch) continue;
                    score+=(theta-pitch)*.009f*(1.15f-span);
                    high=Mathf.Max(high,Mathf.Min(77f,theta+4f));
                    by=Mathf.Min(by,Mathf.Max(.035f,t-.095f));
                }
            }
            return score;
        }

        void ChartShot(Pose end)
        {
            deathPlanned=true;
            Vector3 forward=end.rotation*Vector3.forward;
            deathEndPitch=Mathf.Clamp(Mathf.Asin(-Mathf.Clamp(forward.y,-1f,1f))*Mathf.Rad2Deg,1f,89f);
            float start=-(deathEye.rotation*Vector3.forward).y;
            deathStartPitch=Mathf.Clamp(Mathf.Asin(Mathf.Clamp(start,-1f,1f))*Mathf.Rad2Deg,1f,deathEndPitch);
            deathEndDistance=Mathf.Max(1f,Vector3.Distance(end.position,deathAim));
            deathBoard=end.position+forward*deathEndDistance;
            deathInitialSpan=deathInTransit ? Vector3.Distance(deathEye.position,deathAim)
                *Mathf.Tan(Mathf.Deg2Rad*deathFov*.5f) : 0f;
            float shortest=Mathf.DeltaAngle(deathYaw,ShotYaw(forward));
            float room=1f-EaseShot(5f,79f,Mathf.Abs(shortest));
            float best=float.PositiveInfinity;
            // Only choose the other way round for a near half-turn. The
            // minimum cost uses the map, never a coin flip or the last ragdoll.
            int sides=room>.001f ? 2 : 1;
            for(int k=0;k<(Mathf.Abs(shortest)>146f?2:1);k++)
            for(int i=0;i<sides;i++)
            {
                float sweep=shortest-(k==0?0f:Mathf.Sign(shortest)*360f);
                float slide=room*(i==0?-.293f:.293f);
                float cost=TestRail(sweep,slide,out float high,out float by);
                if (cost>=best)continue;
                best=cost;deathSweep=sweep;deathSide=slide;
                deathClimb=high;deathLiftAt=by;
                if(!deathInTransit && OzFpsView.I && OzFpsView.I.Unit?.Type=="sniper")
                {
                    deathClimb=Mathf.Max(deathClimb,17f);
                    deathLiftAt=Mathf.Min(deathLiftAt,.345f);
                }
            }
            // The first cut can already look slightly down. If an obstacle
            // requires a steep early climb, use the same safe arrival time
            // but limit the pitch burst to about 140 degrees per second.
            if(!deathInTransit && deathLiftAt<.5f && deathClimb>deathStartPitch)
                deathStartPitch=Mathf.Max(deathStartPitch,deathClimb-93f*deathLiftAt);
            // Avoid pointing through the ground when killed looking up,
            // or lowering a bird's-eye shot during an interrupted descent.
            if(deathInTransit)
            {
                deathStartPitch=Mathf.Max(deathStartPitch,Mathf.Asin(Mathf.Clamp01(
                    (deathEye.position.y-deathAim.y)/Mathf.Max(.01f,Vector3.Distance(deathEye.position,deathAim))))*Mathf.Rad2Deg);
            }
        }

        void FrameDeathOrbit(float frame)
        {
            var scene=ZGame.I;
            if (!rts || !cam || !cam.isActiveAndEnabled || !rts.isActiveAndEnabled || !scene ||
                scene.paused || Time.timeScale<=0f || OzTacticalPause.Busy || rts.follow ||
                scene.World==null || scene.World.GameOver || PlayerInput.MatchDecided(scene.World))
            {
                EndGlide(false);g=gv=0f;
                if (rts && rts.enabled && !OpenZEnding.LocksCamera && !OpenZEnding.Running) rts.Place();
                return;
            }
            // Death can be announced several ticks before the blast reaches
            // this unit. Keep the final authored pose *after* animation/IK, up to
            // the first physics frame. Ragdoll joints take over from there.
            if(deathRobot && OzFpsView.I && OzFpsView.I.View) OzFpsView.I.View.KeepFirstPersonGrip();
            float dt=Time.captureFramerate>0 ? 1f/Time.captureFramerate : SmoothFrame(frame);
            deathAge+=dt;
            float t=deathAge;
            // The simulation clock comes back through the same restoration
            // path for an uninterrupted shot, a skip, pause or a scene change.
            float skip=deathFast?Rail(deathSkip,deathSkip+.34f,t):0f;
            if (t>=OrbitDuration || skip>=1f)
            {
                rts.TakeShake();
                g=gv=0f;
                EndGlide(true);
                return;
            }
            if (!deathPlanned)
            {
                rts.TakeShake();
                ChartShot(RtsPose());
            }
            else rts.TakeShake();
            float span=LastLeg(t);
            float finish=Mathf.Lerp(span,1f,skip);
            float coast=deathRobot?.62f:deathBike?.48f:.31f;
            float scale=Mathf.Lerp(deathRobot?.75f:deathBike?.64f:.48f,.16f,EaseShot(0f,.23f,t));
            scale=Mathf.Lerp(scale,coast,deathRobot||deathBike?EaseShot(.32f,1.22f,t):EaseShot(.09f,1.56f,t));
            scale=Mathf.Lerp(scale,1f,Mathf.Max(finish,EaseShot(1.34f,2.18f,t)));
            if (Mathf.Approximately(Time.timeScale,deathScale0) && scale<.999f)
                Time.timeScale=deathWritten=deathScale0*scale;
            g=gv=0f;

            // Track the broad path of a falling soldier, not the spin of
            // individual bones. Stop sampling before the drive back to play.
            if(deathChest && deathChest.gameObject.activeInHierarchy && t<1.6f)
            {
                Vector3 move=Vector3.ClampMagnitude(deathChest.position-deathAim,deathSize*1.28f);
                if (move.y>-.8f || deathChest.position.y>=deathSite.y-.24f)
                {
                    move.y=Mathf.Max(move.y,deathSite.y+.4f-deathAim.y);
                    deathDrift=Vector3.SmoothDamp(deathDrift,move,ref deathVelocity,.158f,deathSize*1.92f,dt);
                }
            }

            var target=deathAim;
            if(deathRobot)
            {
                // Bias towards the moving ragdoll while keeping the actual
                // explosion in view. Ease the track in after the reveal.
                target+=deathDrift*(.88f*EaseShot(0f,.43f,t));
            }
            else target.y+=.86f*Rail(.02f,1.25f,t);
            target=Vector3.Lerp(target,deathBoard,finish);
            float yaw=deathYaw+deathSweep*Mathf.Lerp(ArcProgress(t),1f,skip);
            float pitch=Mathf.Lerp(RailPitch(t),deathEndPitch,skip);
            Quaternion rot=Quaternion.Euler(pitch,yaw,0);
            float lens=Mathf.Lerp(deathFov,aFov,finish);
            float distance=RailRadius(t,finish,lens);
            Vector3 pos=target+rot*new Vector3(Shoulder(t)*(1f-skip),0,-distance);
            if(deathInTransit)
            {
                // Starting part-way through an entry is already a long shot.
                // Match that exact eye instead of respawning at the victim.
                float join=Mathf.Max(skip,EaseShot(0f,.54f,t));
                pos=Vector3.Lerp(deathEye.position,pos,join);
            }
            float floor=scene.TerrainY(pos.x,pos.z)+.49f;
            pos.y=Mathf.Max(pos.y,floor);
            transform.SetPositionAndRotation(pos,rot);
            cam.fieldOfView=lens;
            cam.nearClipPlane=Mathf.Lerp(OzFpsView.NearClip,aNear,finish);
            SetFogForCamera();
        }
    }
}

// OpenZ (GPL-3.0). Escape drill behind the two officers.
// A second wave answers the sidekick's scream. The B variant clears the hall
// before his first word. Only the inset sees these unarmed, non-simulated actors.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzEvilStage
    {
        sealed class Evacuee
        {
            public Runner grounded;
            public AnimationClip clip;
            public float z, phase, size;
            public int index;
            public int lastStep=-100;
        }

        readonly List<Evacuee> evac = new List<Evacuee>(4);
        Transform evacHall;
        Light evacFill;
        bool panicB, panicSound;
        float panicClear, panicAgain, panicFade;


        void BeginPanic(bool isB, OzBlueScene scene)
        {
            if (evacHall) EndPanic();
            panicB=isB;
            var lines=scene.lines;
            float next=lines.Length>1 ? lines[1].start : lines[0].end+.18f;
            panicClear=next-.108f;
            panicAgain=lines.Length>2 ? lines[2].start-.19f : next+1.23f;
            panicFade=isB ? panicClear : lines[lines.Length-1].start-.16f;
            SetWallBeacons(true);
            evacHall=new GameObject("Evacuation aisle"){layer=Layer}.transform;
            evacHall.SetParent(transform,false);
            evacHall.gameObject.SetActive(false);
            var prefab=ZGame.I ? ZGame.I.Prefab("Z_bs01_grunt") : null;
            if(prefab)
            {
                AddEvac(prefab,0,.761f,-1.94f);
                AddEvac(prefab,1,.811f,-1.264f);
                AddEvac(prefab,2,.747f,-1.876f);
            }
            evacFill=AddLight("Rear aisle fill",LightType.Spot,new Vector3(-.25f,3.83f,-.062f),
                new Vector3(.052f,1.08f,-1.674f),new Color(.47f,.735f,1f),14.27f,5.75f,106f,false,evacHall);
            evacHall.gameObject.SetActive(true);
            foreach(var u in evac) u.grounded.R.SetActive(false);
            Debug.Log($"[Evac] {scene.id} {evac.Count} crew, clear by {panicClear:F3}, second wave {!isB}");
        }

        void AddEvac(GameObject prefab,int index,float scale,float z)
        {
            var go=Instantiate(prefab,evacHall,false);
            go.name="Evacuation crew "+(index+1);
            foreach(var script in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (script && !(script is TeamPaint)) DestroyImmediate(script);
            foreach(var col in go.GetComponentsInChildren<Collider>(true)) col.enabled=false;
            foreach(var tr in go.GetComponentsInChildren<Transform>(true))
            {
                tr.gameObject.layer=Layer;
                if(tr.name=="BS01_Weapon_Grunt") tr.gameObject.SetActive(false);
            }
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask=LightMask;
                r.shadowCastingMode=ShadowCastingMode.Off;
                r.lightProbeUsage=LightProbeUsage.Off;
            }
            var paint=go.GetComponentInChildren<TeamPaint>(true);
            if(paint) paint.Team=TeamColors.Shown(Team.Blue);
            var rig=new OzPoseRig(go.transform);
            if(!rig.Ok || !rig.Anim.runtimeAnimatorController)
            {
                Debug.LogWarning("[Evac] Missing crew model or animator");
                rig.Dispose(); go.SetActive(false); Destroy(go); return;
            }
            rig.SetScale(scale);
            // The ordinary animator would evaluate again between the report
            // update and render, erasing the raised hands. Sample only here.
            var move=System.Array.Find(rig.Anim.runtimeAnimatorController.animationClips,
                c=>c && c.name=="run_forward_legfix");
            if(!move)
            {
                Debug.LogWarning("[Evac] Missing run_forward_legfix");
                rig.Dispose(); go.SetActive(false); Destroy(go); return;
            }
            rig.Anim.enabled=false;
            var robot=new Robot { Go=go, Root=go.transform, Rig=rig, Name=go.name, Ok=true,
                YawOffset=-Vector3.SignedAngle(Vector3.forward,rig.FwdLocal,Vector3.up) };
            var runner=new Runner { R=robot, done=false };
            // Share the contact shadows and the stage's pause/visibility policy.
            runners.Add(runner);
            go.SetActive(false);
            evac.Add(new Evacuee { grounded=runner,clip=move,size=scale,index=index,
                phase=.14f+.171f*index,z=z });
        }

        void TickPanic(float t,float dt,bool silent)
        {
            if(!evacHall) return;
            float alert=OzMotion.Reduced ? .25f : 1f;
            float pulse=.5f+.5f*Mathf.Sin(6.31f*t+.5f);
            float light=alert*(.25f+.75f*pulse*pulse);
            for(int i=0;i<beaconHeads.Count;i++)
            {
                float sweep=t*(OzMotion.Reduced ? 73f : 239f)+i*118f;
                beaconHeads[i].localRotation=Quaternion.Euler(0,sweep,0);
                beaconLights[i].intensity=WallBeaconI*(.285f+.619f*light);
            }
            if(beaconDomeMat) beaconDomeMat.SetVector("_EmissionColor",
                (Vector4)(new Color(1f,.036f,.009f)*(1.08f+3.266f*light)));
            if(alarmWash) alarmWash.intensity=1.11f+4.61f*light;
            if(beaconRoot) beaconRoot.localRotation=Quaternion.Euler(0,t*186f,0);
            if(beacon) beacon.intensity=2.3f+4.31f*light;
            if(rimB) rimB.color=Color.Lerp(new Color(.45f,.6f,1),new Color(1,.123f,.06f),.709f*light);

            float duck=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(panicFade-.55f,panicFade,t));
            if(!silent && Live && !panicSound && duck>0f)
            {
                StartLoop("OpenZ/Audio/Sfx/sd_alarm_klaxon",-27f,.921f,"evacuation");
                panicSound=true;
            }
            if(panicSound && loopSrc)
            {
                float loud=Mathf.Lerp(-8.6f,-15.86f,Mathf.InverseLerp(-.36f,.046f,t));
                loopSrc.volume=silent ? 0f : Mathf.Clamp01(VoiceGain*Mathf.Pow(10f,loud/20f)*duck);
                if(duck<=0f) { StopLoop(); panicSound=false; }
            }

            // Different times, lanes and head checks, but each wave keeps one
            // velocity. The lead soldier never runs through the next soldier.
            bool reverse=!panicB && t>=panicAgain;
            float speed=panicB ? Mathf.Max(3.21f,11.31f/(panicClear+1.057f)) : 3.42f;
            float lead=reverse ? panicAgain : -1.057f;
            const float edge=4.015f;
            float sign=reverse ? -1f : 1f;
            bool any=false;
            foreach(var u in evac)
            {
                int i=u.index;
                float age=t-lead-(i==0 ? 0f : i==1 ? 1.642f : 3.245f)/speed;
                float x=-edge+age*speed;
                bool active=x>=-edge && x<=edge && (!panicB || t<panicClear);
                var runner=u.grounded;
                if(active!=runner.on)
                {
                    if(active) RunnersRan++;
                    runner.R.SetActive(active);
                    runner.on=active;
                    u.lastStep=-100;
                }
                if (!active) continue;
                any=true;
                var r=runner.R;
                var rig=r.Rig;
                float phase=age*speed/(3.15f*.7916667f*u.size)+u.phase;
                r.Root.localPosition=new Vector3(x*sign,0,u.z+.044f*Mathf.Sin(2.43f*age+i));
                ApplyYaw(r,sign*(80.11f+4.19f*Mathf.Sin(age*2.186f+i)));
                u.clip.SampleAnimation(rig.Anim.gameObject,Mathf.Repeat(phase,1f)*u.clip.length);
                float swing=Mathf.Sin(phase*Mathf.PI*2f);
                float glance=Mathf.SmoothStep(0,1,1f-Mathf.Clamp01(Mathf.Abs(x-.28f+i*.29f)/1.77f));
                rig.Lean(6.5f+.87f*swing,2.1f*swing,-sign*(4.41f+11.17f*glance));
                rig.LookAt(transform.TransformPoint(new Vector3(-.44f,1.916f,.135f)),.44f+.53f*glance,67f,21f);
                rig.HeadAdd(-5.84f,4.87f*swing,-sign*3f);
                float alarm=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-2.919f,-1.34f,x+.314f*i));
                FleeHands(rig,true,swing,alarm,sign);
                FleeHands(rig,false,-swing,alarm,sign);
                int foot=Mathf.FloorToInt((phase-.155f)*2f);
                if(!silent && dt>0 && u.lastStep!=-100 && foot!=u.lastStep && Mathf.Abs(x)<2.78f && i!=1)
                    Sfx(LightSteps[Mathf.Abs(foot+i)%LightSteps.Length],-28.6f,
                        1.14f+i*.088f,"evacuation step",sfxB);
                u.lastStep=foot;
            }
            if(evacFill) evacFill.enabled=any;
        }

        static void FleeHands(OzPoseRig body,bool right,float swing,float alarm,float sign)
        {
            var arm=right ? body.ArmR : body.ArmL;
            float side=right ? 1f : -1f;
            Vector3 offset=body.Right*side*(.22f+.055f*swing)
                +Vector3.up*Mathf.Lerp(-.133f+.116f*swing,.717f+.105f*swing,alarm)
                +body.Fwd*(Mathf.Lerp(.48f-.082f*swing,.047f+.231f*side*sign,alarm)+.061f*swing);
            body.IkArm(right,arm.position+offset*body.Scale,body.Right*side+Vector3.down*.14f-body.Fwd*.27f);
        }

        void EndPanic()
        {
            if(!evacHall) return;
            if(panicSound) StopLoop();
            panicSound=false;
            foreach(var u in evac)
            {
                var r=u.grounded.R;
                runners.Remove(u.grounded);
                if(groundings.TryGetValue(r,out var g)) { DestroyGrounding(g); groundings.Remove(r); }
                r.Dispose();
            }
            evac.Clear();
            evacHall.gameObject.SetActive(false); Destroy(evacHall.gameObject);
            evacHall=null; evacFill=null;
            alarmOn=false;
            if(beacon) beacon.intensity=0;
            TickWallBeacons(); SetWallBeacons(false);
        }
    }
}

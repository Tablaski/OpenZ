#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public partial class ZGame
    {
        internal void ScoutStart17(){acc=0;gameSpeed=1;paused=false;}
    }

    public partial class UnitView
    {
        internal float ScoutYaw17=>yaw;
        internal void ScoutFace17(float angle)
        {
            yaw=heading=prevYaw=angle;
            transform.rotation=Quaternion.Euler(0,yaw+modelYaw,0);
            hullSteer?.Adopt(yaw);
            slip?.Reset(transform.position.x,transform.position.z,yaw);
            turretInit=false;
        }
    }

    public static class OzSelectionStage
    {
        [Serializable] sealed class Track130
        {
            public string level="";
            public float time=.12f, speed=1f, length=20f;
            public float runIn=0f;
            public float rainStrength=0f, flashAt=-1f, flashAgain=-1f;
            public float bloomLimit=-1f;
            public float keyYaw=0f,keyAltitude=0f,keyPower=1f,ambient=1f;
            public float[] light=null;
            public bool pairFocus=false;
            public int[] takeFrames=null;
            public int seed=28;
            public Mark130[] path=null;
            public Cast130[] actors=null;
        }
        [Serializable] sealed class Cast130
        {
            public string role="",color="r",move="move";
            public int engage=-1, size=0;
            public float orderAt=-1f;
            [NonSerialized] public bool released;
            public float x=0,y=0,toX=0,toY=0,wait=0,health=1f,otherX=0,otherY=0;
            [NonSerialized] public ZObject unit;
            [NonSerialized] public bool began;
        }
        [Serializable] sealed class Mark130
        {
            public float t=0,x=0,h=0,y=0,tx=0,th=0,ty=0,fov=42,tilt=0;
            public float key=0,altitude=0,power=1,fill=1,soft=0,focus=0;
            public float[] lookout=null, cues=null;
            public float disc=0, cap=0, limb=0, rim=0, air=0;
            public Vector3 Pos=>new Vector3(x,h,-y);
            public Vector3 At=>new Vector3(tx,th,-ty);
            public Vector3 Lens=>new Vector3(fov,tilt,0);
        }
        static Vector3 Spline130(Mark130[] p, int j, float time, Func<Mark130,Vector3> value)
        {
            var a=p[Mathf.Max(j-1,0)];var b=p[j];var c=p[j+1];var d=p[Mathf.Min(j+2,p.Length-1)];
            var span=c.t-b.t;
            float u=Mathf.Clamp01((time-b.t)/span),v=1f-u;
            var m=(value(c)-value(a))*(span/(c.t-a.t));
            var n=(value(d)-value(b))*(span/(d.t-b.t));
            return value(b)*((1f+2f*u)*v*v) + value(c)*((1f+2f*v)*u*u) + u*v*(m*v-n*u);
        }

        static void Pose130(Camera eye,RtsCamera rig,Mark130[] p,float t)
        {
            int j=0;
            while(j+2<p.Length && t>p[j+1].t)j++;
            var pos=Spline130(p,j,t,k=>k.Pos);
            var at=Spline130(p,j,t,k=>k.At);
            var lens=Spline130(p,j,t,k=>k.Lens);
            rig.focus=new Vector3(at.x,0f,at.z);
            eye.fieldOfView=lens.x;
            eye.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(at-pos,Vector3.up)*Quaternion.AngleAxis(lens.y,Vector3.forward));
        }

        static void CastScene130(ZGame g,Track130 movie)
        {
            var w=g.World;
            w.Bots.Clear();
            w.Rng=new ZRng(movie.seed);w.DuelRng=new ZRng(movie.seed*7919+104729);
            UnityEngine.Random.InitState(movie.seed);
            foreach(var a in movie.actors)
            {
                Team side=a.color=="r"?Team.Red:Team.Blue;
                if(a.role=="commander")
                {
                    a.unit=w.StartingBlueGeneral;
                    if(a.unit==null || !g.Views.TryGetValue(a.unit.Id,out var leader) || !leader)
                        throw new InvalidOperationException("No playable Blue commander view");
                    if(a.x>0 && a.y>0)
                    {
                        var z=a.unit;
                        if(a.health>1f)
                        {
                            z.MaxHealth=Mathf.RoundToInt(z.MaxHealth*a.health);
                            z.SetHealth(z.MaxHealth);
                        }
                        z.CenterX=Mathf.RoundToInt(a.x*8);
                        z.CenterY=Mathf.RoundToInt(a.y*8);
                        z.LocX=z.CenterX-z.WidthPix/2;
                        z.LocY=z.CenterY-z.HeightPix/2;
                        z.XOver=z.YOver=0;
                        leader.ScoutFace17(Mathf.Atan2(a.toX-a.x,a.y-a.toY)*Mathf.Rad2Deg);
                    }
                }
                else if(a.role=="general")
                {
                    a.unit=w.Get(w.GeneralBikeId);
                    if(a.unit!=null && a.move=="stage")
                    {
                        var rider=a.unit;
                        rider.CenterX=Mathf.RoundToInt(a.x*8);
                        rider.CenterY=Mathf.RoundToInt(a.y*8);
                        rider.LocX=rider.CenterX-rider.WidthPix/2;
                        rider.LocY=rider.CenterY-rider.HeightPix/2;
                        rider.XOver=rider.YOver=0;
                        rider.BikeYaw=Mathf.Atan2(a.toX-a.x,a.y-a.toY)*Mathf.Rad2Deg;
                        var v=UnityEngine.Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None).FirstOrDefault(u=>u.Obj==rider);
                        if(v) v.ScoutFace17(rider.BikeYaw);
                    }
                }
                else
                {
                    bool pair=a.role=="crew";
                    bool robot=pair || ZBuildLists.IsRobot(a.role);
                    int n=robot?1:2;
                    bool hover=a.role==ZHovercraft.Type;
                    if(hover) w.Path.HoverEnable(w);
                    int x,y;
                    using(w.Path.Kind(hover ? ZPathFinder.GridHover : ZPathFinder.GridZod))
                    if(!OzCheatSpawner.FreeTile(w,Mathf.RoundToInt((a.x-n)*.5f),Mathf.RoundToInt((a.y-n)*.5f),n,robot,out x,out y))
                        throw new InvalidOperationException("No free patch for "+a.role);
                    if(pair)
                    {
                        if(!OzCheatSpawner.FreeTile(w,Mathf.RoundToInt((a.otherX-1)*.5f),Mathf.RoundToInt((a.otherY-1)*.5f),1,true,out int x2,out int y2))
                            throw new InvalidOperationException("No room for Brad");
                        a.unit=w.CreateHeroSquad(ZHeroSquads.AlanBrad,side,new[]{x,y,x2,y2});
                    }
                    else a.unit=robot?w.CreateRobotGroup(a.role,x*16,y*16,side,a.size>0?a.size:-1)
                        :w.CreateObject(ZBuildLists.IsCannon(a.role)?"cannon":"vehicle",a.role,x*16,y*16,side);
                    if(a.unit==null)throw new InvalidOperationException("No unit for "+a.role);
                    var group=new List<ZObject>{a.unit};
                    if(robot) group.AddRange(a.unit.Minions);
                    foreach(var u in group)
                    {
                        if(pair)Debug.Log($"crew {u.HeroMemberName} {g.CenterWorld(u):F2}");
                        if(a.health>1f)
                        {
                            u.MaxHealth=Mathf.RoundToInt(u.MaxHealth*a.health);
                            u.SetHealth(u.MaxHealth);
                        }
                        else if(a.health>0f && a.health<1f)
                            u.SetHealth(Mathf.Max(1,Mathf.RoundToInt(u.MaxHealth*a.health)));
                        var v=g.SpawnUnitView(u);
                        if(!v)throw new InvalidOperationException("Missing actor "+a.role);
                        v.ScoutFace17(Mathf.Atan2(a.toX-u.CenterX/8f,u.CenterY/8f-a.toY)*Mathf.Rad2Deg);
                    }
                }
                if(a.unit==null || a.unit.Owner!=side)throw new InvalidOperationException("Incorrect side for "+a.role);
                Debug.Log($"reel130 actor {a.role} {a.unit.Id} {side} {g.CenterWorld(a.unit):F2}");
            }
        }

        static void OrderScene130(ZWorld w,Track130 movie,float t)
        {
            foreach(var a in movie.actors)
            {
                if(a.unit.Destroyed)continue;
                if(a.engage>=0 && !a.released && t>=(a.orderAt>=0?a.orderAt:a.wait))
                {
                    a.released=true;
                    var enemy=movie.actors[a.engage].unit;
                    if(!enemy.Destroyed && enemy.Owner!=a.unit.Owner)
                    {
                        a.began=true;
                        var order=new ZWaypoint {mode=WpMode.Attack,refId=enemy.Id,x=enemy.CenterX,y=enemy.CenterY};
                        if(!w.SendWaypoints(a.unit.Owner,a.unit,new[]{order}))
                            throw new InvalidOperationException("Refused attack order for "+a.role);
                        continue;
                    }
                }
                if(a.began || t<a.wait || a.move=="hold")continue;
                a.began=true;
                var point=ZWaypoint.Move(Mathf.RoundToInt(a.toX*8f),Mathf.RoundToInt(a.toY*8f),a.move=="advance");
                if(!w.SendWaypoints(a.unit.Owner,a.unit,new[]{point}))
                    throw new InvalidOperationException("Refused staged movement for "+a.role);
            }
        }

        static Track130 movie;
        static DayNight day;
        static RtsCamera rig;
        static FlybySky sky;
        static bool forced;
        public static void Begin(ZGame g,Camera eye,string recipe)
        {
            movie=JsonUtility.FromJson<Track130>(recipe);
            if(movie==null || movie.level!=g.level ||
               !new[]{"L01","L02","L03","L04","L16","L17","L18","L20"}.Contains(g.level) ||
               movie.path==null || movie.path.Length<2 || movie.path[0].t!=0f ||
               movie.length<4 || movie.length>24 || movie.actors==null || movie.actors.Length>52)
                 throw new InvalidDataException("Archived selection shot mismatch");
            for(int i=1;i<movie.path.Length;i++) if(movie.path[i].t<=movie.path[i-1].t)
                throw new InvalidDataException("Non-monotonic camera path");
            rig=eye.GetComponent<RtsCamera>(); day=UnityEngine.Object.FindFirstObjectByType<DayNight>();
            if(!day || !rig || !g || !g.enabled)throw new InvalidOperationException("Missing camera");
            var fow=OzFogOfWar.I;
            if(fow && OzFogOfWar.Strength>.01f && !fow.SetForced(false,out string reason))
                throw new InvalidOperationException("Fog "+reason);
            if(RockSeeThru.I)RockSeeThru.I.enabled=false;
            eye.cullingMask&=~(1<<5);
            eye.farClipPlane=Math.Max(eye.farClipPlane,600f);
            forced=FlybySky.ForceOn;
            FlybySky.ForceOn=true;
            sky=FlybySky.Ensure();
            day.timeOfDay=movie.time;
            day.Apply(movie.time);
            g.paused=true;
            CastScene130(g,movie);
            if(movie.rainStrength>0f && (!OzJungleWeather.I || !OzJungleWeather.I.PrimeForShot(movie.rainStrength)))
                throw new InvalidOperationException("Missing jungle rain");
            if(movie.bloomLimit>=0f)
            {
                var lens=new GameObject("Local highlight limit").AddComponent<Volume>();
                lens.isGlobal=true;lens.priority=30000;
                lens.profile.Add<Bloom>().intensity.Override(movie.bloomLimit);
            }
            Pose130(eye,rig,movie.path,0f);
        }
        public static void Finish()
        {
            if(movie!=null)FlybySky.ForceOn=forced;
            movie=null;day=null;sky=null;rig=null;
        }
        public static void Aim(ZGame g,Camera eye,float movieClock, bool first)
        {
            float actionTime=movieClock+movie.runIn;
            if(actionTime>=-.00001f)
            {
                if(g.paused){g.ScoutStart17();g.gameSpeed=movie.speed;}
                if(g.World.GameOver) throw new InvalidOperationException("Combat ended before the camera cut");
                OrderScene130(g.World,movie,Mathf.Max(0,actionTime));
            }
            movieClock=Mathf.Max(movieClock,0f);
            if(first && (!sky || !sky.Panorama || sky.LoadedLevel!=g.level || sky.PlainSky || sky.Weight<.999f ||
                            OzFogOfWar.Strength>.01f || (OzDesert.Is(g.level) && !OzDesertStyle.Visible)))
                throw new InvalidOperationException("Missing panorama, terrain or reveal "+FlybySky.Status());
            Pose130(eye,rig,movie.path,movieClock);
            float Lightning(float at)
            {
                if(at<0f) return 0f;
                float age=movieClock-at;
                if(age<0f) return 0f;
                float Pulse(float t) => t<=0f ? 0f : Mathf.SmoothStep(0f,1f,t/.048f)*Mathf.Exp(-4.3f*t);
                return Pulse(age)+.39f*Pulse(age-.265f);
            }
                    if(movie.keyAltitude>0f && day.sun)
                {
                    // A fixed key in world space throughout the shot.
                    day.Apply(movie.time);
                    day.sun.transform.rotation=Quaternion.Euler(movie.keyAltitude,movie.keyYaw,0f);
                    day.sun.intensity*=Mathf.Clamp(movie.keyPower,.6f,1.8f);
                    float k=Mathf.Clamp(movie.ambient,.8f,1.75f);
                    RenderSettings.ambientSkyColor*=k;
                    RenderSettings.ambientEquatorColor*=k;
                    RenderSettings.ambientGroundColor*=k;
                    float bolt=Lightning(movie.flashAt)+Lightning(movie.flashAgain);
                    if (bolt>0f)
                    {
                        Color flash=new Color(.58f,.73f,1f);
                        day.sun.color=Color.Lerp(day.sun.color,flash,bolt);
                        day.sun.intensity+=bolt*2.35f;
                        RenderSettings.ambientSkyColor+=flash*(bolt*.42f);
                        RenderSettings.ambientEquatorColor+=flash*(bolt*.23f);
                        RenderSettings.ambientGroundColor+=flash*(bolt*.11f);
                    }
                }

        }
    }
}
#endif

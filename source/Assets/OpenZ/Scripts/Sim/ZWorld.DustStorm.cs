// OpenZ (GPL-3.0). The funnel foot and the hit test share the match clock.
using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public partial class ZObject
    {
        public const float DustFallSec = 1.55f;
        double gustEnd = -1;

        // A gust can interrupt a foot soldier once per funnel. Keep orders and
        // actual map position intact. Only the animation gives way to the wind.
        internal bool TakeGust(double time)
        {
            if (Kind != ZKind.Robot || IsEvilZod || IsFortDefender || Destroyed ||
                KillAt >= 0 || Health <= 0 || PathInBuildingStage || KnockUntil > time) return false;
            KnockAt = time;
            gustEnd = KnockUntil = time + DustFallSec;
            cur.pathFindingId = 0;
            StopMove();
            IsRunning = false;
            fortRush = false;
            return true;
        }

        bool GustHold(double time)
        {
            if (gustEnd < 0) return false;
            if (time + 1e-9 >= gustEnd)
            {
                gustEnd = -1;
                RejoinRoute();
                return false;
            }
            StopMove();
            IsRunning = false;
            PS.wait = ZPathWait.None;
            PS.heldTicks = 0;
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        public sealed class DustFunnel
        {
            // Simulation pixels, positive Y south. The translucent skirt, blown
            // grit and trail are wider than the part that can strike a unit.
            const double Foot = 7.0;
            public double X { get; private set; }
            public double Y { get; private set; }
            public double DirX { get; private set; }
            public double DirY { get; private set; }
            readonly HashSet<int> struck = new HashSet<int>();
            readonly double maxX, maxY, phase, speed, turn;
            double heading;
            public int HitCount => struck.Count;

            internal DustFunnel(int index, int seed, int width, int height, double metres, double degrees)
            {
                maxX = Math.Max(81, Math.Min(134, width*2-10)*8);
                maxY = Math.Max(81, Math.Min(170, height*2-10)*8);
                X = Math.Min(maxX,320 + index*480);
                Y = Math.Min(maxY,480 + index*400);
                // No draws from combat, AI or Unity's random streams.
                var rng = new ZRng(unchecked(seed*7919 + 104729*index + 94019));
                phase = rng.Next(62832)*.0001;
                heading = rng.Next(62832)*.0001;
                speed = metres*8;
                turn = degrees*Math.PI/180;
                DirX = Math.Cos(heading); DirY = Math.Sin(heading);
            }

            internal void Advance(ZWorld w, double dt, int index)
            {
                double t = w.Time;
                heading += turn*dt*(.60*Math.Sin(t*.61+phase) + .32*Math.Sin(t*.217+phase*3.1)
                                   + .08*Math.Sin(t*1.71+phase*1.29));
                DirX = Math.Cos(heading); DirY = Math.Sin(heading);
                double x = X + DirX*speed*dt, y = Y + DirY*speed*dt;
                if (x<80 || x>maxX)
                {
                    x = 2*(x<80?80:maxX)-x;
                    DirX = -DirX; heading = Math.PI-heading;
                }
                if (y<80 || y>maxY)
                {
                    y = 2*(y<80?80:maxY)-y;
                    DirY = -DirY; heading = -heading;
                }
                X = x; Y = y;
                int count = w.Objects.Count;
                for (int i=0; i<count && i<w.Objects.Count && !w.GameOver; ++i)
                {
                    var o = w.Objects[i];
                    if (!o.IsUnit || o.Destroyed || o.KillAt>=0 || o.IsFortDefender || o.MaxHealth<=0 ||
                        (o.IsShuttle && o.ShuttleAirborne)) continue;
                    double radius = Foot + Math.Min(o.WidthPix,o.HeightPix)*(o.IsRobot ? .34 : .43);
                    double dx = o.CenterX-x;
                    if (Math.Abs(dx)>radius) continue;
                    double dy = o.CenterY-y;
                    if (dx*dx+dy*dy > radius*radius || !struck.Add(o.Id)) continue;
                    int before = o.Health;
                    o.DamageHealth((int)Math.Max(1L, (o.MaxHealth+5L)/10L));
                    w.Emit(ZEventType.DustImpact,o,null,(int)Math.Round(x),(int)Math.Round(y),before-o.Health,index,o.TakeGust(t));
                    w.UpdateObjectHealth(o);
                }
            }
        }

        public DustFunnel[] DustStorm { get; private set; }
        public void StartDustStorm(int count, int seed, double speed, double turn)
        {
            if (count<=0 || DustStorm!=null) return;
            DustStorm = new DustFunnel[count];
            for(int i=0;i<count;i++) DustStorm[i]=new DustFunnel(i,seed,Map.width,Map.height,speed,turn);
        }
        void DustStormTick(double dt)
        {
            if (DustStorm==null || GameOver) return;
            for (int i=0;i<DustStorm.Length;++i) DustStorm[i].Advance(this,dt,i);
        }
    }
}

using System;

namespace OpenZ.Sim
{
                                                                              
                                                                                    
    public enum PointShot { Fired, Cooling, TooFar, Blocked, Unavailable }

    public partial class ZObject
    {
        // A held free trigger has priority over the NEXT automatic round.
        // For a held attack only guard its range on the release tick. No
        // target order, camera data or deferred shot survives this input scope.
        Team pointInputSide;
        int pointInputTarget;
        bool pointInputYielded;
        internal bool BeginPointInput(Team side, int targetId = -1)
        {
            if (pointInputSide != Team.Neutral || World == null || World.GameOver ||
                side == Team.Neutral || side != Owner || !World.IsHumanTeam(side) ||
                World.Get(Id) != this || !IsUnit || IsFortDefender || IsShuttle || KillAt >= 0 ||
                ((!CanAttack() || AttackRadius <= 0) && !CabWeapon) || (!IsRobot && Drivers.Count == 0) ||
                Stunned || KnockedDown(World.Time) || EvilGuarding || EvilDashing) return false;
            pointInputTarget = targetId;
            pointInputSide = side;
            return true;
        }

        internal bool EndPointInput()
        {
            bool yielded = pointInputYielded;
            pointInputSide = Team.Neutral;
            pointInputTarget = -1;
            pointInputYielded = false;
            return yielded;
        }

        bool YieldPointRound(ZObject t)
        {
            if (Owner != pointInputSide || World.GameOver || KillAt >= 0 || Stunned ||
                (!IsRobot && Drivers.Count == 0) || EvilGuarding || EvilDashing) return false;
            if (pointInputTarget >= 0 && (pointInputTarget != t.Id ||
                (CanAttackObject(t) && WithinAttackRadius(t)))) return false;
            pointInputYielded = true;
            return true;
        }

        PointShot PointCheck(Team side, int x, int y, int rifleRange=0)
        {
            var w = World;
            if (w == null || w.GameOver || side == Team.Neutral || Owner != side ||
                w.Get(Id) != this || !IsUnit || IsFortDefender || IsShuttle || KillAt >= 0 ||
                (rifleRange==0 && (!CanAttack() || AttackRadius <= 0)) || (!IsRobot && Drivers.Count == 0) ||
                KnockHold(w.Time) || EvilDashing) return PointShot.Unavailable;

            if ((uint)x >= (uint)(w.Map.width * 16) || (uint)y >= (uint)(w.Map.height * 16))
                return PointShot.TooFar;
            int dx = x - CenterX, dy = y - CenterY, range = rifleRange>0 ? rifleRange : RingRadius;
            long d2 = (long)dx * dx + (long)dy * dy;
            if (d2 > (long)range * range) return PointShot.TooFar;
            if (d2 == 0 || w.EngageBarrierBetween(CenterX, CenterY, x, y) ||
                (LosActive && !w.Sight.Clear(CenterX, CenterY, w.Sight.ExemptOf(this), x, y, 0)))
                return PointShot.Blocked;

            return PointShot.Fired;
        }

        // A free shot may point to the sky or beyond the map. Retain the bearing
        // and stop at the nearest occluder, map boundary or weapon radius.
        // Clipping cannot create a target, a move order, or a longer-range hit.
        bool ProjectPoint(Team side, ref int x, ref int y,int rifleRange=0)
        {
            double dx=(double)x-CenterX,dy=(double)y-CenterY;
            double length=Math.Sqrt(dx*dx+dy*dy);
            if(length<1) { x=CenterX;y=CenterY;return false; }
            dx/=length;dy/=length;
            double lo=0,hi=Math.Min(length,rifleRange>0 ? rifleRange : RingRadius);
            int tx=CenterX,ty=CenterY;
            for(int i=0;i<15 && hi-lo>.15;i++)
            {
                double d=i==0?hi:(lo+hi)*.5;
                int a=CenterX+(int)(dx*d),b=CenterY+(int)(dy*d);
                if(PointCheck(side,a,b,rifleRange)==PointShot.Fired)
                {
                    lo=d;tx=a;ty=b;
                    if(i==0)break;
                }
                else hi=d;
            }
            x=tx;y=ty;
            return lo>0;
        }

        void PointLift(float above,bool sky)
        {
            if(above<=0f&&!sky)return;
            int k=World.Events.Count-1;
            var evt=World.Events[k]; evt.freeAimHeight=above; evt.freeAimSky=sky; World.Events[k]=evt;
        }

        void EmitPointCue(int x,int y,float lift,bool sky)
        {
            long dx=x-CenterX,dy=y-CenterY;
            evilShotTick=World.TickIndex+ZEvilZod.CycleTicks;
            evilReloadTick=World.TickIndex+ZEvilZod.ReloadAfterTicks;
            World.Emit(ZEventType.EvilShot,this,null,x,y,0,(int)Math.Sqrt(dx*dx+dy*dy));
            PointLift(lift,sky);
        }

        public PointShot FpsPoint(Team side,int x,int y,bool sky=false,float eye=0,float slope=0)
        {
            var w=World;
            var valid=PointCheck(side,x,y);
            if(valid==PointShot.Unavailable || Stunned) return PointShot.Unavailable;
            if(IsGeneralBike || IsEvilZod)
            {
                if(w.TickIndex<evilShotTick || BikeHasPoint) return PointShot.Cooling;
            }
            else if(IsElectroWeapon ? elPhase!=ElectroPhase.Charged : w.Time<nextDamageTime)
                return PointShot.Cooling;
            bool surface=valid==PointShot.Fired || ProjectPoint(side,ref x,ref y);
            bool live=surface && !sky;
            float lift=0f;
            if(!live || valid==PointShot.TooFar)
            {
                double dx=x-CenterX,dy=y-CenterY;
                lift=(float)Math.Max(0,Math.Min(120,eye+slope*Math.Sqrt(dx*dx+dy*dy)/8));
                if(!live)lift=Math.Max(.08f,lift);
            }
            if(IsGeneralBike || IsEvilZod)
            {
                if(IsGeneralBike)
                {
                    // One accepted click. Revalidate it at the end of the windup.
                    // Neither a second click nor auto-fire may steal this turn.
                    bikePointDx=x-CenterX;bikePointDy=y-CenterY;bikePointSide=side;bikePointLift=lift;bikePointSky=!live;
                    bikePointUntil=w.TickIndex+105;
                    bikeSightId=-2;bikeLevelFrom=-1;
                }
                else EmitPointCue(x,y,lift,!live);
                return PointShot.Fired;
            }

            if (IsElectroWeapon)
            {
                elPhase = ElectroPhase.Recharging;
                elRelease = -1;
                elReady = w.TickIndex + ZElectro.CycleTicks;
            }
            else
            {
                nextDamageTime = w.Time + Math.Max(AttackSpeed, ZConst.TICK);
                FortTurretRofReload();
            }

            // Do not change the squad's orders, spend grenades or synthesize an enemy.
            // Impacts from splash units still follow the game's normal area rules.
            if (DamageIsMissile && !IsElectroWeapon)
            {
                var m = new ZMissile { team = Owner, attackerId = Id, playerGiven = true,
                    x = x, y = y, damage = Damage, radius = DamageRadius };
                m.CalcExplodeTime(CenterX, CenterY, MissileSpeed, w.Time);
                if(live)w.AddMissile(m);
                w.Emit(ZEventType.MissileFired, this, null, x, y, (float)(m.explodeTime - w.Time), m.radius);
            }
            else
            {
                if (live && IsRobot && Type == "pyro") w.GroundFireAt(x, y, side, Id);
                w.Emit(ZEventType.Hitscan, this, null, x, y);
            }
            PointLift(lift,!live);
            return PointShot.Fired;
        }
    }
}

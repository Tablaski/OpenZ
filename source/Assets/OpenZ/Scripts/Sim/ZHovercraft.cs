// OpenZ (GPL-3.0). Hovercraft. Shared build time with the Medium Tank.
using System;
namespace OpenZ.Sim
{
    public static class ZHovercraft
    {
        public const string Type = "hovercraft";
        internal static void Fill(ZSettings s)
        {
            var jeep=s.Unit("jeep"); var twin=s.Unit("gatling"); var hero=s.Unit(ZEvilZod.Type);
            if(jeep==null || twin==null) return;
            // Each alternating emitter rolls independently at the stock cadence.
            // A UI reload value is the interval between consecutive projectiles.
            s.Units[Type]=new ZUnitSettings {
                name=Type,group_amount=1,build_time=s.Unit(ZMTank.Type)?.build_time ?? 0,health=jeep.health,move_speed=jeep.move_speed,max_run_time=jeep.max_run_time,
                attack_radius=twin.attack_radius,attack_damage=twin.attack_damage,attack_damage_chance=twin.attack_damage_chance,
                attack_snipe_chance=twin.attack_snipe_chance,attack_speed=twin.attack_speed*.5 };
            if(hero!=null) s.Units[ZGeneralBike.Type]=new ZUnitSettings {
                name=ZGeneralBike.Type,group_amount=1,move_speed=(int)Math.Round(jeep.move_speed*1.2),health=hero.health,
                attack_radius=(int)Math.Round(hero.attack_radius*.85),attack_damage=hero.attack_damage,
                attack_damage_chance=hero.attack_damage_chance,attack_speed=hero.attack_speed };
        }
    }

    public partial class ZObject
    {
        public bool IsHovercraft {get;internal set;}
        public bool HoverCrewed => IsHovercraft && Drivers.Count!=0 && Owner!=Team.Neutral && !Destroyed && KillAt<0;
        internal double ChassisPace(ZMapData map)
        {
            double t=map.TileWalkSpeed(CenterX,CenterY);
            return IsHovercraft ? Math.Max(1.0,t) : t;
        }

        // Rule-space motion. Orders and pathfinding still own Dx/Dy. Keeping the two
        // velocities separate allows sideways flight with the nose locked on the target.
        public float HoverYaw { get; private set; } = 180f;
        public float HoverYawStep { get; private set; }
        public float HoverDrive { get; private set; }
        public float HoverAcceleration { get; private set; }
        public float HoverVelocityX => (float)glideX;
        public float HoverVelocityY => (float)glideY;
        double glideX, glideY, yawVelocity, hoverFromX, hoverFromY;
        const double SpinUp = .56, BrakeTime = .37;

        // A pathing hold, an order cancellation or a driver exit clears the inertia
        // immediately. Ordinary destination stops brake in advance in HoverStep.
        void BeginHoverTick()
        {
            hoverFromX = PosX; hoverFromY = PosY; HoverYawStep = 0;
            if (!HoverCrewed || Stunned)
            {
                glideX = glideY = yawVelocity = 0;
                HoverDrive = HoverAcceleration = 0;
            }
        }

        void HoverStep(double dt, ref double x, ref double y)
        {
            double dx = cur.x - CenterX - XOver, dy = cur.y - CenterY - YOver;
            double left = Math.Sqrt(dx * dx + dy * dy);
            double cap = Math.Sqrt((double)Dx * Dx + (double)Dy * Dy);
            if (left < .000001 || cap < .00001 || dt <= 0 || !HoverCrewed) { x = PosX; y = PosY; return; }
            double desired = cap;
            bool stop = Waypoints.Count == 1 && (Waypoints[0].mode == WpMode.Move || Waypoints[0].mode == WpMode.ForceMove)
                && (cur.pfPoints == null || cur.pfPoints.Count == 0);
            if (stop)
            {
                // Rule ticks integrate the new velocity for their entire step.
                // Reserve half a step so the last 2-3 px/s do not disappear at once.
                double half = .5 * dt * cap / BrakeTime;
                desired = Math.Min(cap, Math.Sqrt(half * half + 2 * cap * left / BrakeTime) - half);
            }
            double vx = glideX, vy = glideY, speed = Math.Sqrt(vx * vx + vy * vy);
            double ux = dx / left, uy = dy / left;
            double changeX = ux * desired - vx, changeY = uy * desired - vy;
            double change = Math.Sqrt(changeX * changeX + changeY * changeY);
            // Change direction continuously. A sharp turn can shed old momentum
            // faster than a launch, so a short dodge is still responsive.
            double align = speed > .001 ? (ux * vx + uy * vy) / speed : 1;
            double duration = align < .9 ? .20 : desired < speed ? BrakeTime : SpinUp;
            double k = Math.Min(1, dt * cap / (duration * Math.Max(.000001, change)));
            vx += changeX * k; vy += changeY * k;
            x = PosX + vx * dt; y = PosY + vy * dt;
            // Do not carry momentum across a hard corner or widen the path over
            // a rock. The normal movement gate still checks the final candidate.
            if (World.Path.WithinImpassable((int)Math.Floor(x) + 1, (int)Math.Floor(y) + 1,
                WidthPix - 2, HeightPix - 2, out _, out _, false))
            {
                double step = Math.Min(left, Math.Sqrt(vx * vx + vy * vy) * dt);
                x = PosX + ux * step; y = PosY + uy * step;
            }
            if ((x - PosX) * ux + (y - PosY) * uy >= left - .000001)
            {
                x = cur.x - (WidthPix >> 1); y = cur.y - (HeightPix >> 1);
            }
        }

        bool HoverFace(double dt)
        {
            if (!HoverCrewed || dt <= 0) return false;
            double oldSpeed = Math.Sqrt(glideX * glideX + glideY * glideY);
            double mx = (PosX - hoverFromX) / dt, my = (PosY - hoverFromY) / dt;
            double speed = Math.Sqrt(mx * mx + my * my);
            double cap = Math.Max(1, RealMoveSpeed);
            double ratio = Math.Min(1, cap / Math.Max(.000001, speed));
            glideX = mx * ratio; glideY = my * ratio;
            HoverDrive = (float)Math.Min(1, speed / cap);
            double acc = (Math.Min(cap, speed) - oldSpeed) * (speed < oldSpeed ? BrakeTime : SpinUp) / (dt * cap);
            HoverAcceleration = (float)Math.Max(-1, Math.Min(1, acc));

            var t = AttackObject;
            bool engaged = t != null && !t.Destroyed && t.KillAt < 0;
            double tx = engaged ? t.CenterX + t.XOver - CenterX - XOver : mx;
            double tz = engaged ? CenterY + YOver - t.CenterY - t.YOver : -my;
            double diff = 0;
            if (tx * tx + tz * tz > (engaged ? .0001 : .16))
            {
                double aim = Math.Atan2(tx, tz) * 180 / Math.PI;
                diff = (aim - HoverYaw + 540) % 360 - 180;
                                                                                      
                                                                                 
                if (Math.Abs(diff) > 176 && Math.Abs(yawVelocity) > 16 && diff * yawVelocity < 0)
                    diff += Math.Sign(yawVelocity) * 360;
            }
            double limit = engaged ? 423 : 302;
            double want = Math.Max(-limit, Math.Min(limit, diff * (engaged ? 15 : 10)));
            double slew = dt * (engaged ? 3400 : 2040);
            yawVelocity += Math.Max(-slew, Math.Min(slew, want - yawVelocity));
            double turn = yawVelocity * dt;
            if (diff * turn > 0 && Math.Abs(turn) > Math.Abs(diff)) { turn = diff; yawVelocity = 0; }
            HoverYawStep = (float)turn;
            HoverYaw = (float)((HoverYaw + turn + 360) % 360);
            return engaged && Math.Abs(diff - turn) <= 7;
        }

        // Move at the chassis's normal speed, favouring the clearer lateral escape lane.
        // On blocked edges fall back to the original dodge instead of getting pinned.
        void HoverSidestep(int tx,int ty,int distance,ref int nx,ref int ny)
        {
            var target=AttackObject;
            double rx=target!=null ? target.CenterX-CenterX : IsMoving ? Dx : tx-CenterX;
            double ry=target!=null ? target.CenterY-CenterY : IsMoving ? Dy : ty-CenterY;
            double len=Math.Sqrt(rx*rx+ry*ry);
            if(len<.01){rx=0;ry=-1;len=1;}
            int side=(Id+World.TickIndex/45)%2==0?1:-1;
            double best=-1;
            using(World.Path.Kind(ZPathFinder.GridHover))
            {
                for(int s=side;s!=0;s=s==side?-side:0)
                {
                    for(int step=1;step<=distance;step+=3)
                    {
                        int x=CenterX+(int)Math.Round(s*step*ry/len);
                        int y=CenterY-(int)Math.Round(s*step*rx/len);
                        if(World.Path.WithinImpassable(x-15,y-15,30,30,out _,out _,false)) break;
                        double d=(double)(x-tx)*(x-tx)+(double)(y-ty)*(y-ty);
                        if(step>=3 && d>best){best=d;nx=x;ny=y;}
                    }
                }
            }
        }
    }

    public sealed partial class ZPathFinder
    {
        // Separate lazy grid avoids mutating the existing robot, tank, ice and Bizon profiles.
        public const int GridHover=7;
        Info[,] hoverG;
        int[,] hoverRegion;
        bool[,] hoverDeck;
        ZMapData hoverMap;
        internal void HoverReset(){hoverG=null;hoverRegion=null;hoverMap=null;hoverDeck=null;ClearHoverFeet();}
        internal void HoverEnable(ZWorld w)
        {
            if(hoverG!=null || W<1 || H<1) return;
            hoverMap=w.Map;hoverG=new Info[W,H];hoverRegion=new int[W,H];hoverDeck=new bool[W,H];
            foreach(var o in w.Objects) if(o.IsBridge) HoverBridge(o);
            for(int y=0;y<H;y++) for(int x=0;x<W;x++) HoverUpdate(x,y);
            BuildRegions(hoverG,hoverRegion);
            w.BindHoverTrees();
        }
        internal void HoverBridge(ZObject b)
        {
            if(hoverG==null) return;
            for(int i=b.LocX>>4;i<(b.LocX+b.WidthPix)>>4;i++)
            for(int j=b.LocY>>4;j<(b.LocY+b.HeightPix)>>4;j++)
                if(TileOnMap(i,j)){hoverDeck[i,j]=true;HoverUpdate(i,j);}
        }
        void HoverUpdate(int x,int y)
        {
            ForgetRoutes();
            if(hoverG==null) return;
            bool clear=hoverDeck[x,y] || (!objBlocked[x,y] && (vehicle[x,y].passable || AmphT(x,y) ||
                hoverMap.ClassAt(x,y)==ZClass.DeepWater || IceTileState(x,y)>0));
            if (hoverCover != null && hoverCover[x,y] != 0) clear = false;
            int side=0,diag=0;
            for(int i=x;i<=x+1 && i<W;i++)
                for(int j=y;j<=y+1 && j<H;j++)
                {
                    bool road=hoverMap.ClassAt(i,j)==ZClass.Road;
                    side+=road?baseSide[i,j]:100;diag+=road?baseDiag[i,j]:141;
                }
            hoverG[x,y]=new Info{passable=clear,side=side,diag=diag};
        }
    }
}

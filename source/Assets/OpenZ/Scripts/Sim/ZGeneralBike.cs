// OpenZ (GPL-3.0). L01's mounted General. A single ordinary vehicle body
// for motion, selection and ownership, with the established hero stat curve.
using System;

namespace OpenZ.Sim
{
    public static class ZGeneralBike
    {
        public const string Type = "generalbike";
        public const int CenterX = 80 * 8, CenterY = 154 * 8;
    }

    public partial class ZObject
    {
        public bool IsGeneralBike { get; internal set; }
        // View-space heading. The map's downward Y is Unity -Z.
        public float BikeYaw { get; internal set; } = 180f;
        double bikeDrive;
        public double BikeDrive { get => IsMoving ? bikeDrive : 0; private set => bikeDrive = value; }
        public double BikeStepX { get; internal set; }
        public double BikeStepY { get; internal set; }
        internal double BikeSpeedScale = 1;
        double bikeSteerTime = double.NegativeInfinity;

        // Aiming and movement use separate clocks. A parked rider can pivot
        // the bike. Passing a threat on the road must not steer him off course.
        int bikeSightId=-2;
        long bikeDrawFrom, bikeLevelFrom=-1;
        // Keep the free-aim direction stable while the vehicle translates.
        // On the ground these deltas are clipped again at discharge.
        int bikePointDx,bikePointDy;
        int bikePointX => CenterX+bikePointDx;
        int bikePointY => CenterY+bikePointDy;
        long bikePointUntil=-1;
        Team bikePointSide;
        float bikePointLift;
        bool bikePointSky; // retain the visual choice through the rider's draw
        public float BikePointLift => bikePointLift;
        public bool BikeHasPoint => IsGeneralBike && bikePointUntil >= 0;
        public int BikeLookX => BikeHasPoint ? bikePointX : AttackObject?.CenterX ?? CenterX;
        public int BikeLookY => BikeHasPoint ? bikePointY : AttackObject?.CenterY ?? CenterY;
        public bool BikeLooking => BikeHasPoint || (AttackObject!=null && !AttackObject.Destroyed);

        bool BikeReady(int id)
        {
            long now=World.TickIndex;
            return bikeSightId==id && now-bikeDrawFrom>=25 && bikeLevelFrom>=0 && now-bikeLevelFrom>=12;
        }

        void BikeSight(double dt)
        {
            long now=World.TickIndex;
            if(BikeHasPoint && (now>bikePointUntil || Owner!=bikePointSide ||
                PointCheck(bikePointSide,bikePointX,bikePointY)==PointShot.Unavailable || now<evilShotTick)) bikePointUntil=-1;
            if(!BikeLooking)
            {
                bikeSightId=-2; bikeLevelFrom=-1;
                return;
            }
            int id=BikeHasPoint ? -1 : AttackObject.Id;
            if(bikeSightId!=id)
            {
                bikeSightId=id;bikeDrawFrom=now;bikeLevelFrom=-1;
            }
            int bearing=ZEvilFace.Bearing(BikeLookX-CenterX,BikeLookY-CenterY);
            if(bearing<0 && BikeHasPoint) bearing=evilFace;
            if(bearing<0){bikeLevelFrom=-1;return;}
            double off=(90+(.01*bearing)-BikeYaw+540)%360-180;
            bool plant=!IsMoving && (BikeHasPoint || Waypoints.Count==0 ||
                ((Waypoints[0].mode==WpMode.Attack||Waypoints[0].mode==WpMode.Agro) &&
                Waypoints[0].refId==id && WithinAttackRadius(AttackObject)));
            if(plant)
            {
                double step=285*Math.Max(0,dt);
                double turn=Math.Max(-step,Math.Min(step,off));
                BikeYaw=(float)((BikeYaw+turn+360)%360);
                off-=turn;
            }
            // Let the elbow and camera settle after the turn. While driving,
            // use just the rider's comfortable arc and leave the route alone.
            // A rider firing through the sight can shoot across the handlebars.
            // Steering and ordinary RTS targeting keep their usual limits.
            bool lined=((BikeHasPoint && !plant) || Math.Abs(off)<=(plant?3.5:43.0))
                && Math.Abs(ZEvilFace.Diff(evilFace,bearing))<=450;
            if(!lined)bikeLevelFrom=-1;
            else if(bikeLevelFrom<0)bikeLevelFrom=now;
            if(BikeHasPoint && BikeReady(-1))
            {
                bikePointUntil=-1;
                int x=bikePointX,y=bikePointY;
                if(PointCheck(bikePointSide,x,y)!=PointShot.Fired) ProjectPoint(bikePointSide,ref x,ref y);
                EmitPointCue(x,y,bikePointLift,bikePointSky);
            }
        }

        static double BikeLimit(double step, double left) =>
            step > 0 ? Math.Min(step, Math.Max(0, left)) : Math.Max(step, Math.Min(0, left));

        double BikeTravel(double dt)
        {
            if (dt <= 0) return 0;
            if (lastProcessTime - bikeSteerTime > dt + .08) BikeDrive = 0;
            bikeSteerTime = lastProcessTime;
            double target = Math.Atan2(Dx, -Dy) * (180 / Math.PI);
            double diff = (target - BikeYaw + 540) % 360 - 180;
            double step = Math.Min(1, dt) * (355 - 105 * BikeDrive);
            double turn = Math.Max(-step, Math.Min(step, diff));
            BikeYaw = (float)((BikeYaw + turn + 360) % 360);
            // Spend only the part of this tick left after steering on motion.
            // Otherwise a nearly completed pivot grants a whole frame of travel.
            double steering = Math.Abs(turn) * dt / step;
            BikeDrive = Math.Max(0, BikeDrive - 4.5 * steering);
            if (Math.Abs(diff) >= step) return 0;
            dt -= steering;
            double leftX = cur.x - CenterX - XOver, leftY = cur.y - CenterY - YOver;
            double distance = Math.Sqrt(leftX * leftX + leftY * leftY);
            double wanted = 1;
            if (Waypoints.Count == 1 && (cur.pfPoints == null || cur.pfPoints.Count == 0))
                wanted = Math.Min(1, Math.Sqrt(Math.Max(.12, distance / Math.Max(1, RealMoveSpeed * .22))));
            double before = BikeDrive;
            BikeDrive = before > wanted ? Math.Max(wanted, before - dt * 3.4)
                                       : Math.Min(wanted, before + dt * (2.12 - .87 * before));
            // Integrate the speed ramp over the tick.
            return dt * (before + BikeDrive) * .5;
        }
    }

    public sealed partial class ZWorld
    {
        public int GeneralBikeId { get; private set; } = -1;

        // One-shot game option. AI-only changes must not follow the player into
        // a new match, a different level, a replay or an exact-rules world.
        public static bool FirstMissionBlueAI;
        bool firstMissionBlueAI;
        bool FirstMissionBike => HeroSquadDeviation && EvilZodDeviation &&
            Map.width==64 && Map.height==86 &&
            string.Equals(Map.file,"p02_bb_orig01.map",StringComparison.OrdinalIgnoreCase);

        void TakeFirstMissionOptions()
        {
            firstMissionBlueAI=FirstMissionBlueAI && FirstMissionBike && !HeroSquadsOffAsBlue;
            FirstMissionBlueAI=false;
        }

        string FirstMissionRobot(ZMapData.Obj o)
        {
            // The central 3-robot squad alone. Original map source positions are
            // also kept on its minions for swapping the scene's three models.
            if (firstMissionBlueAI && o.owner=="blue" && o.kind=="robot:grunt" &&
                o.x==30 && o.y==23 && S.Unit("psycho")!=null) return "psycho";
            return o.Type;
        }

        string FirstMissionTower(ZMapData.Obj o, string type)
        {
            // The introductory opponent has a basic gun here, even when the
            // generic Hard setup has already upgraded this occupied pad.
            if (o.kind=="cannon:gatling" && o.x==34 && o.y==11 && o.owner=="blue" &&
                FirstMissionBike && S.Unit("gun")!=null) return "gun";
            return type;
        }

        void AddFirstGeneral()
        {
            if (!FirstMissionBike) return;

            if(S.Unit(ZGeneralBike.Type)==null) return;
            var bike=CreateObject("vehicle",ZGeneralBike.Type,ZGeneralBike.CenterX-16,ZGeneralBike.CenterY-16,Team.Red);
            GeneralBikeId=bike.Id;
            bike.BikeYaw=90f; // Face east at the L01 camp only.
            // Do not change the imported L01 grid. The transient map record lets
            // OzTowerCannonViews bind the normal model on the vacant Blue tower.
            AddBlueTower(28,11,"howitzer");
            // Only a Blue campaign start gets him here. Red keeps its normal
            // opponent and the separate late last-defence trigger.
            if (HeroSquadsOffAsBlue && !ParkedStart) PlaceBlueGeneral();
        }

        void AddBlueTower(int x,int y,string type)
        {
            foreach(var o in Objects)
                if(o.Kind==ZKind.Cannon && o.LocX==x*16 && o.LocY==y*16) return;
            var tower=new ZMapData.Obj {x=x,y=y,owner="blue",kind="cannon:"+type,health_percent=100};
            CreateFromMap(tower);
        }
    }
}

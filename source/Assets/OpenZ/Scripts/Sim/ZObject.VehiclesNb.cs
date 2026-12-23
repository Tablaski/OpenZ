using System;

namespace OpenZ.Sim
{
                 
                                                                                                                               
                                                                                                                                
                            
                                                                                                                                      
                                                                                                                              
                                                                                                                                     
                                                                                                                               
                                                                                                                                   
                                                                                                                                          
                                                                                                                               
                                                                                                                                
                                                               
                                                                                                                                       
                                                                                                                                   
                                                                                                                                  
                                                                                                                                
                                                                                                                 
                                                                                                                                 
                                                                                                                                 
                                                                                                                                  
                                                                                                     
               
                                                                                                                                  
                  
    public partial class ZObject
    {
        // ------------------------------------------------------------------ DV30 heavy tank twin barrels
        double hpSecondAt = -1; int hpTargetId = -1, hpDamage, hpTx, hpTy; bool hpPlayerGiven;

        /// <summary>DV30: the heavy's second shell is loaded (sim time it leaves; -1 = none). View / probes.</summary>
        public double HeavySecondAt => hpSecondAt;

        /// <summary>ProcessAttackDamage (missile branch, not a grenade): the damage the cycle's missile carries. Zod = Damage; DV30 on a
        /// heavy tank = the first barrel's half, and the second barrel is loaded for HeavyPairGap s later.</summary>
        int HeavyPairFirst(double time, ZObject t, bool playerGiven, int tx, int ty)
        {
            if (!ZWorld.HeavyPairDeviation || Kind != ZKind.Vehicle || (Type != "heavy" && !MammothPair) /* 1.5 DV180 / DV181: the Mammoth's two barrels one-two (Sim/ZBigTanks.cs) */ || t == null) return Damage;
            int first = Damage / 2;
            hpDamage = Damage - first; hpSecondAt = time + ZWorld.HeavyPairGap; hpTargetId = t.Id; hpPlayerGiven = playerGiven;
            hpTx = tx; hpTy = ty;
            return first;
        }

        /// <summary>Top of ProcessAttackDamage, every tick: fires the loaded second barrel when its time has come (whatever the unit
        /// does meanwhile: a new order, a lost target, driving on). Zod's lead + scatter for its own flight, the target dodges.</summary>
        void HeavyPairStep(double time)
        {
            if (hpSecondAt < 0 || time + 1e-9 < hpSecondAt) return;
            hpSecondAt = -1;
            if (!ZWorld.HeavyPairDeviation || Destroyed || Owner == Team.Neutral || Drivers.Count == 0) return;
            var t = World.Get(hpTargetId);
            if (RamFireBarred(t)) return;   // 1.5 DV188 (kit ram_polish): Sim/ZObject.RamPolish.cs: the second barrel never at the ram target
            int tx, ty;
            if (t != null && !t.Destroyed && t.KillAt < 0 && t.Owner != Owner)
            {
                if (!EstimateMissileTarget(t, MissileSpeed, out tx, out ty)) { tx = t.CenterX; ty = t.CenterY; }
                tx += World.Rng.Next(32) - 16; ty += World.Rng.Next(32) - 16;                 // Zod's scatter (zobject.cpp:2150-2151)
                HeavyRockAim(t, ref tx, ref ty);                                                // DV164: at the rock's drawn foot (Sim/ZObject.HeavyRock.cs)
                ShellOverCover(t, ref tx, ref ty);                                              // DV122: the second shell too may skim over a kneeling / lying sniper (Sim/ZObject.ProneTarget.cs)
            }
            else { t = null; tx = hpTx; ty = hpTy; }                                         // target gone: the barrel was already laid
            var m = new ZMissile { team = Owner, attackerId = Id, targetId = t != null ? t.Id : hpTargetId, playerGiven = hpPlayerGiven,
                                   damage = hpDamage, radius = DamageRadius, x = tx, y = ty, onlyId = hrShellRock };
            m.CalcExplodeTime(CenterX, CenterY, MissileSpeed, time);
            World.AddMissile(m);
            World.Emit(ZEventType.MissileFired, this, t, tx, ty, (float)(m.explodeTime - time), m.radius, false, true);   // flag2: second barrel
            t?.DodgeMissile(tx, ty, m.explodeTime - time);
        }

        // ------------------------------------------------------------------ DV31 crane driver shoots back
        ZObject cgTarget; double cgNextScan, cgNextShot, cgLastShot = -100, cgUpSince = -1;

        /// <summary>DV31: the unit the crane's driver is shooting at (null = none). View: BoardingView aims the hatch driver at it.</summary>
        public ZObject CraneGunTarget => cgTarget;
        /// <summary>DV31: sim time of the driver's last shot.</summary>
        public double CraneGunLastShot => cgLastShot;
        /// <summary>DV31: the driver is up in the cab hatch (a target, or shots within the last CraneGunLinger s). View only reads it.</summary>
        public bool CraneGunUp => ZWorld.CraneGunDeviation && Type == "crane" && Kind == ZKind.Vehicle && !Destroyed && Owner != Team.Neutral &&
                                  (cgTarget != null || (cabAim!=null && cabAim.owner==Owner && Drivers.Count>0) || World.Time - cgLastShot < ZWorld.CraneGunLinger);

        /// <summary>The driver's rifle (Zod's grunt: 11 HP, 70 %, 0.5 s, 120 px). A crane is always driven by the robot that took it,
        /// but a cab hatch fits a rifle only, so every driver type shoots the grunt's rifle.</summary>
        ZUnitSettings CraneRifle => World.S.Unit("grunt");

        /// <summary>End of ProcessServer, every tick (after Zod's own attack code, which never fires for a crane).</summary>
        void CraneGunStep(double time)
        {
            if (Type != "crane" || Kind != ZKind.Vehicle) return;
            if (cabAim!=null && !CabReady(cabAim.owner,cabAim.editor)) cabAim=null;
            if (!ZWorld.CraneGunDeviation || Owner == Team.Neutral || Drivers.Count == 0) { cgTarget = null; cgUpSince = -1; return; }
            var u = CraneRifle; if (u == null) return;
            if (CraneHatchHeld(time)) { cabAim=null; return; }                                                   // DV141: while the crane works, on a bridge / in a door lane (DV82) or in a ruin the driver stays inside (Sim/ZObject.CraneSnipe.cs)
            if (cgTarget != null && !CraneGunValid(cgTarget, u.attack_radius)) cgTarget = null;
            if (cabAim!=null)
            {
                if (time<cgNextShot) return;
                if (!CabSheltered()) { FireCabAim(time,u); return; }
                cabAim=null;
            }
            if (time >= cgNextScan)
            {
                cgNextScan = time + 0.5;                                                        // Zod's passive check interval (zobject.cpp:1603)
                if (cgTarget == null)
                {
                    foreach (var o in World.Objects)
                        if (CraneGunValid(o, u.attack_radius)) { cgTarget = o; break; }            // first in object order, like CheckPassiveEngage
                    if (cgTarget != null && (cgUpSince < 0 || time - cgLastShot >= ZWorld.CraneGunLinger))
                    { cgUpSince = time; cgNextShot = Math.Max(cgNextShot, time + ZWorld.CraneGunPopSeconds); }   // the driver pops out first
                }
            }
            if (cgTarget == null) { if (time - cgLastShot >= ZWorld.CraneGunLinger) cgUpSince = -1; return; }
            if (time < cgNextShot) return;
            if(pointInputSide!=Team.Neutral && YieldPointRound(cgTarget))return;
            FireCraneRifle(cgTarget,time,u);
        }

        void FireCraneRifle(ZObject t,double time,ZUnitSettings u)
        {
            cgNextShot = time + u.attack_speed; cgLastShot = time;
            if (CoverMiss(t, World.Rng.Roll(), u.attack_damage_chance)) { World.Emit(ZEventType.Hitscan, this, t, t.CenterX, t.CenterY, 0, 0, false); return; }   // miss (DV122: a kneeling / lying sniper is a smaller target, Sim/ZObject.ProneTarget.cs)
            t.DamageHealth(u.Damage * ZWorld.CrewRifleMul);                                // bundle_exe2_gameplay (9): a squad's rifle, not one grunt's
            World.UpdateObjectHealth(t, Id);
            World.Emit(ZEventType.Hitscan, this, t, t.CenterX, t.CenterY, 0, 0, true, false);
            if (t.Destroyed) cgTarget = null;
        }

        // A crewed crane has no hull gun. Its cab rifle shares the driver's
        // existing draw, exposure, reload, threat filter, cover roll and damage.
        sealed class CabAim
        {
            public Team owner;
            public int dx,dy,target;
            public bool sky,editor;
            public float height,slope;
        }
        CabAim cabAim;
        bool CabWeapon => Kind==ZKind.Vehicle && Type=="crane" && !CanAttack() && ZWorld.CraneGunDeviation &&
            World!=null && Drivers.Count>0 && CraneRifle is ZUnitSettings u &&
            u.Damage>0 && u.attack_speed>0 && u.attack_radius>0;
        internal int FreeAimRadius => CabWeapon ? CraneRifle.attack_radius : RingRadius;

        bool CabReady(Team side,bool editor)
        {
            var w=World;
            if(!CabWeapon || w.GameOver || w.Get(Id)!=this || side!=Owner ||
                (side!=Team.Blue && side!=Team.Red) || Destroyed || KillAt>=0 ||
                Stunned || KnockedDown(w.Time) || CraneWorking || !w.IsHumanTeam(side))return false;
            if(editor)return w.Bots.Count==0;
            return w.Bots.Count==1 && w.Bots[0].Team==(side==Team.Red ? Team.Blue : Team.Red);
        }
        bool CabSheltered() => ZWorld.CraneSnipeDeviation && ZWorld.SnipeDeviation &&
            (World.SnipeSafeSpot(this) || CraneInRuin());

        internal PointShot FpsCabShot(Team side,bool editor,int targetId,int x,int y,bool sky,float height,float slope)
        {
            if(!CabReady(side,editor))return PointShot.Unavailable;
            double now=World.Time;
            if(cabAim!=null || (now<cgNextShot && (cgUpSince<0 || cgLastShot>=cgUpSince)))
                return PointShot.Cooling;
            if(CabSheltered())return PointShot.Unavailable;
            // The fresh check supersedes the quarter-second hatch cache on exit.
            csSpot=false;
            if(!CraneGunUp)
            {
                cgUpSince=now;
                cgNextShot=Math.Max(cgNextShot,now+ZWorld.CraneGunPopSeconds);
            }
            // Lock only a threat already legal on the click. A miss can never
            // acquire a fresh target while the driver raises the rifle.
            if(targetId>=0 && !CraneGunValid(World.Get(targetId),CraneRifle.attack_radius))targetId=-1;
            cabAim=new CabAim { owner=side,editor=editor,target=targetId,dx=x-CenterX,dy=y-CenterY,
                sky=sky,height=height,slope=slope };
            if(now>=cgNextShot)FireCabAim(now,CraneRifle);
            return PointShot.Fired;
        }

        void FireCabAim(double time,ZUnitSettings u)
        {
            var shot=cabAim;
            cabAim=null;
            var target=shot.target>=0 ? World.Get(shot.target) : null;
            if(target!=null && CraneGunValid(target,u.attack_radius))
            {
                cgTarget=target;
                FireCraneRifle(target,time,u);
                return;
            }
            int x=CenterX+shot.dx,y=CenterY+shot.dy;
            int range=u.attack_radius;
            bool surface=PointCheck(shot.owner,x,y,range)==PointShot.Fired ||
                ProjectPoint(shot.owner,ref x,ref y,range);
            bool empty=shot.sky || !surface;
            double dx=x-CenterX,dy=y-CenterY;
            float lift=(float)Math.Max(empty ? .08 : 0,Math.Min(120,shot.height+shot.slope*Math.Sqrt(dx*dx+dy*dy)/8));
            cgNextShot=time+u.attack_speed; cgLastShot=time;
            World.Emit(ZEventType.Hitscan,this,null,x,y);
            PointLift(lift,empty);
        }


        /// <summary>An enemy unit that is attacking this crane, in rifle range with a clear line.</summary>
        bool CraneGunValid(ZObject o, int radius)
        {
            if (o == null || o == this || !o.IsUnit || o.Destroyed || o.KillAt >= 0 || o.Owner == Team.Neutral || o.Owner == Owner) return false;
            bool threat = o.AttackObject == this;
            if (!threat && o.Waypoints.Count > 0) { var w = o.Waypoints[0]; threat = (w.mode == WpMode.Attack || w.mode == WpMode.Agro) && w.refId == Id; }
            if (!threat) return false;
            if (!Within(CenterX, CenterY, o.CenterX, o.CenterY, HighRange(radius, o))) return false;
            if (!o.ShuttleAirborne && World.EngageBarrierBetween(CenterX, CenterY, o.CenterX, o.CenterY)) return false;   // DV118: no ground tile stops a shot at the flying shuttle
            return HasLineOfSight(o);
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>vehicles_nb_v1 DV30: the heavy tank fires its two barrels one-two, half of Zod's damage each (ZObject.VehiclesNb.cs).
        /// OFF = Zod exact (one shell of the full damage). Static like DuelDeviation; ZGame sets it at every start (PlayerPrefs
        /// oz_heavy_pair, oz_zod_exact).</summary>
        public static bool HeavyPairDeviation = true;
        /// <summary>Seconds between the heavy tank's two barrels (shooter-project map 12 heavy tank: 360 ms).</summary>
        public const double HeavyPairGap = 0.36;

        /// <summary>vehicles_nb_v1 DV31: a crewed crane's driver pops out of the cab hatch and shoots back at units attacking it
        /// (ZObject.VehiclesNb.cs). OFF = Zod exact (the crane has no weapon). PlayerPrefs oz_crane_gun, oz_zod_exact.</summary>
        public static bool CraneGunDeviation = true;
        /// <summary>The driver's first shot waits for the lid (Zod's lid 0.4 s, BoardingView) and his rise (0.3 s).</summary>
        public const double CraneGunPopSeconds = 0.7;
        /// <summary>Seconds the driver stays up after his last shot (then he drops back in and the lid closes).</summary>
        public const double CraneGunLinger = 2.0;
                                                                                                                                          
                                                                                                                                           
                                                                                                                                      
                                                                                                                                           
        public const int CrewRifleMul = 3;
    }
}

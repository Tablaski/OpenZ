using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    /// <summary>
    /// A Zod object (zobject.cpp). Position = top-left pixel `loc` plus the sub-pixel carry `xover/yover`; every range test
    /// uses the centre. Ported: movement (ProcessMoveWP/ProcessMove/SetVelocity/ReachedTarget :2696-3650), squads,
    /// running, and combat: CheckPassiveEngage (:1603-1853), ProcessAttackDamage (:2102-2213, hitscan + snipe, missiles
    /// with EstimateMissileTarget lead :1855-1983 and scatter, grenades from the leader's pool), Agro/Attack/Enter/Pickup/
    /// Dodge waypoints (:2233-2694), CheckAttackTo attack-move (:3285-3339), DodgeMissile (:3657-3714), tank lids
    /// (zvehicle.cpp:178-240), drivers (:334-359), explosive-only targets and destroyable barriers.
    /// </summary>
    public partial class ZObject
    {
        public int Id;
        public Team Owner;
        public ZKind Kind;
        public string Type;                 // "grunt", "jeep", "fort_front", "rock", ...
        public ZUnitSettings U;             // unit settings (robots, vehicles, cannons), else null
        public ZMapData.Obj Source;         // map entry this object was created from (view binding)
        public int MemberIndex;             // 0 = leader / single object, 1.. = minions in creation order

        // location (object_location + xover/yover)
        public int LocX, LocY, WidthPix, HeightPix, CenterX, CenterY;
        public float Dx, Dy;
        public double XOver, YOver;
        public int MoveSpeed;
        public double RealMoveSpeed;

        public int Health, MaxHealth;
        public bool Destroyed => MaxHealth > 0 && Health <= 0;                     // zobject.cpp:283-286

        // ---- weapon (zobject.cpp:179-190; APC from its crew, vapc.cpp:266-342)
        public int Damage, AttackRadius, DamageRadius, MissileSpeed;
        public double DamageChance, SnipeChance, AttackSpeed;
        public bool CanSnipe, CanBeSnipedFlag, HasLid, DamageIsMissile, HasExplosivesFlag;
        public bool AttackedByExplosives, IsDestroyableImpass, CanBeDestroyed = true;
        /// <summary>DV67 detail props: the tiles (x, y pairs) this map item blocks (ZWorld.DetailProps.cs); null for every Zod object.</summary>
        public int[] BlockTiles;
        public ZObject AttackObject;
        internal int LastUnitAttackId { get; private set; } = -1;
        internal double LastUnitAttackAt { get; private set; } = double.NegativeInfinity;
        internal bool AiWaitingForFormationVolley;
        double nextDamageTime, nextPassiveCheck;
        public bool LidOpen; bool doCloseLid; double nextCloseLidTime;
        public int Grenades;
        public double LastFireHit = -100, LastMissileHit = -100;
        internal int LastEnemyDamageSource = -1;
        internal double LastEnemyDamageAt = -100;

        // ---- drivers (zobject.h:209-213)
        public string DriverType = "grunt";
        public readonly List<int> Drivers = new List<int>();
        public bool Ejectable = true, JustLeftCannon;
        /// <summary>View/event only (no gameplay effect): the team that lost its driver in the last snipe. The sim sets the
        /// owner to neutral inside DamageDriverHealth (zobject.cpp:346-350) before the Sniped event, while Zod's client still
        /// had the old owner when it spawned the flying body (zplayer_events.cpp:1133).</summary>
        public Team SnipedFrom = Team.Neutral;

        // ---- life cycle
        public double KillAt = -1;                    // DoKillMe: deleted at the start of the next ProcessObjects
        public bool HasProcessedDeath;
        public bool DoAutoRepair; public double NextAutoRepairTime;

        // waypoints
        public readonly List<ZWaypoint> Waypoints = new List<ZWaypoint>();
        ZWaypoint lastWp = ZWaypoint.Cleared;

        enum Stage { None, Attack, Return, GotoEntrance, EnterBuilding, ExitBuilding, Wait, Repairing, RepairLeave }   // + DV62 repair pad stages (ZObject.RepairBay.cs)   // agro + crane/repair/fort stages (zobject.h)
        struct CurWp
        {
            public int x, y, sx, sy, adx, ady, pathFindingId; public bool gotPfResponse;
            public List<(int x, int y)> pfPoints;
            public int agroX, agroY, initAttackX, initAttackY, exitX, exitY; public Stage stage;
        }
        CurWp cur;

        // running
        public bool IsRunning;
        public double Stamina, MaxStamina;

        // squads
        public ZObject Leader;
        public readonly List<ZObject> Minions = new List<ZObject>();
        public bool IsMinion => Leader != null;

        // server flags (sflags)
        public bool UpdatedWaypoints, UpdatedVelocity, UpdatedAttackObjectHealth, UpdatedAttackObjectDriverHealth;
        public int EnteredTargetId = -1, DeleteGrenadeBoxId = -1;
        double lastProcessTime;
        internal ZWorld World;

        public bool IsRobot => Kind == ZKind.Robot;
        public bool IsUnit => Kind == ZKind.Robot || Kind == ZKind.Vehicle || Kind == ZKind.Cannon;
        public bool IsMobile => Kind == ZKind.Robot || Kind == ZKind.Vehicle;
        public bool CanMove => (Kind == ZKind.Robot || Kind == ZKind.Vehicle) && MoveSpeed > 0;
        public bool Selectable => ((Kind == ZKind.Robot && !IsMinion) || Kind == ZKind.Vehicle || Kind == ZKind.Cannon) && !IsFortDefender;   // zobject.cpp:888-894; fort_defender_v1 DV41: never the roof defender
        public bool IsMoving => !IsZ(Dx) || !IsZ(Dy);
        public double PosX => LocX + XOver;    // continuous top-left, for rendering
        public double PosY => LocY + YOver;
        public (int x, int y) CurrentTarget => (cur.x, cur.y);
        public List<(int x, int y)> PathPoints => cur.pfPoints;   // 1.4 speed-up 2 (perf_garbage): the list itself, so a foreach over it takes no boxed enumerator
        public bool LastAttackPlayerGiven { get; private set; }

        static bool IsZ(double n) => n < 0.00001 && n > -0.00001;

        public void SetCords(int x, int y)
        {
            if (Kind == ZKind.MapItem && Type == "rock" && (LocX != x || LocY != y)) World?.RockMoved();
            LocX = x; LocY = y;
            CenterX = x + (WidthPix >> 1); CenterY = y + (HeightPix >> 1);
            World?.NbMoved(this);                                                      // 1.4 speed-up 5 (Sim/ZWorld.NeighbourGrid.cs): the neighbour grid follows the move
        }

        public void InitRealMoveSpeed(ZMapData map) => RealMoveSpeed = MoveSpeed * ChassisPace(map) * (IsGeneralBike ? BikeSpeedScale : 1);   // :234-241

        public bool Contains(int px, int py) => px >= LocX && py >= LocY && px < LocX + WidthPix && py < LocY + HeightPix;
        /// <summary>UnderCursor (zobject.cpp:896-906): inclusive edges.</summary>
        public bool UnderCursor(int px, int py) => px >= LocX && py >= LocY && px <= LocX + WidthPix && py <= LocY + HeightPix;
        public bool IntersectsObject(ZObject o) =>
            LocX < o.LocX + o.WidthPix && o.LocX < LocX + WidthPix && LocY < o.LocY + o.HeightPix && o.LocY < LocY + HeightPix;

        // ------------------------------------------------------------------ capabilities
        public bool CanAttack() => Damage != 0 && !Destroyed;                                            // :4506-4509
        public bool HasExplosives() => HasExplosivesFlag || Grenades > 0 || (Leader != null && Leader.Grenades > 0);   // :4511-4519
        public bool CanAttackObject(ZObject o)                                                          // :4767-4777
        {
            if (o == null || !CanAttack() || o.Destroyed || Owner == o.Owner || World?.AreAllied(Owner, o.Owner) == true) return false;
            if (o.GhillieHiddenFrom(Owner)) return false;
            if (RamFireBarred(o)) return false;   // 1.5 DV188 (kit ram_polish): Sim/ZObject.RamPolish.cs: no fire at the ram / crush target, none from a doomed vehicle
            if (World.UnitTesting != null && (World.UnitTesting.Held(this) || World.UnitTesting.Held(o))) return false;
            if (o.ExitOutAt >= 0 && o.World != null && o.ExitWalking(o.World.Time) && !o.DriverOutTarget) return false;   // DV132: still getting out of the shuttle / an APC: nobody's target yet (Sim/ZObject.ExitWalk.cs); 1.4 DV171 fix round 4: a driver climbing out of a tank or the mech is a target all the same (Sim/ZObject.VehicleExit.cs)
            if (!HasExplosives() && o.AttackedByExplosives && !PyroBurnsNow(o)) return false;   // DV113: a Pyro on the player's Ctrl order burns a building or bridge (ZObject.PyroForceBurn.cs)
            return true;
        }
        public bool CanBeEntered() => Owner == Team.Neutral && !Destroyed && (Kind == ZKind.Vehicle || Kind == ZKind.Cannon) && !IsShuttle && !RamDoomed;   // :4723-4730; DV118 (K256f): never a shuttle: nobody walks into an empty one by himself, only an order puts a squad in (CanTakePassengers, Sim/ZWorld.ShuttleEmpty.cs)
        public bool CanPickupGrenades() => Kind == ZKind.Robot && Type != "tough" && Type != ZElectro.Type && !IsEvilZod && Grenades <= 0;   // zrobot.h:16, rtough.h:20; electrobot_v1 DV45: his zap, never grenades
        public bool CanEjectDrivers() => (Kind == ZKind.Vehicle && Type == "apc") || (Kind == ZKind.Cannon && Ejectable);   // vapc.cpp:261, zcannon.cpp:51
        public bool CanBeSniped()
        {
            if (Kind == ZKind.Cannon) return CanBeSnipedFlag && Drivers.Count > 0 && Ejectable;           // zcannon.cpp:46-49
            if (CraneDriverExposed) return true;                                                           // DV141: the crane's driver up in the cab hatch (DV31) can be sniped, never while the crane works (Sim/ZObject.CraneSnipe.cs; Zod: never)
            if (ApcDriverExposed) return true;                                                             // DV143: the APC's lone driver up in the roof hatch (DV87 part C) can be sniped (Sim/ZObject.ApcSnipe.cs; Zod: never)
            if (Kind == ZKind.Vehicle) return HasLid ? CanBeSnipedFlag && (LidOpen || Resting) && Drivers.Count > 0 : CanBeSnipedFlag && Drivers.Count > 0;   // DV75 idle rest (DC2): + the crew resting in the open hatch (Zod: the lid only, zvehicle.cpp:178-186)
            return false;                                                                                  // robots never
        }
        public bool CausesImpassAtCoord(int x, int y)
        {
            int tx = LocX / 16, ty = LocY / 16;
            if (Type == "rock") ty += 2;                                                                   // orock.cpp:675
            if (Type == ZWorld.WreckType) return ZWorld.WreckCausesImpassAt(this, x, y);                // l17_details_v1 DV39: any tile of a wreck's footprint
            if (Type == ZWorld.DetailPropType) return ZWorld.DetailPropCausesImpassAt(this, x, y);      // task_props_attack_targets DV67: the tiles it blocks
            return (x >> 4) == tx && (y >> 4) == ty;
        }

        /// <summary>APC weapon from its crew (vapc.cpp:266-342): crew robot's stats, damage x crew size, Tough = missiles.</summary>
        public void ResetDamageInfo()
        {
            if (!(Kind == ZKind.Vehicle && Type == "apc")) return;
            AttackRadius = 0; Damage = 0; DamageChance = 0; AttackSpeed = 0; DamageIsMissile = false; DamageRadius = 0; MissileSpeed = 0;
            HasExplosivesFlag = false;
            if (Drivers.Count == 0) return;
            string crew = CrewWeaponType;                                                  // apc_v1 DV15: the passengers' weapon when aboard (ZApcCrew.cs), else the driver's
            var u = World.S.Unit(crew);
            AttackRadius = u.attack_radius; Damage = u.Damage; DamageChance = ZWorld.HitChanceOf(crew, u); AttackSpeed = ZWorld.ReloadOf(crew, u);   // 1.2: a sniper crew gets the sniper balance (Sim/ZWorld.SniperBalance.cs)
            DamageRadius = u.attack_damage_radius; MissileSpeed = ZWorld.RocketSpeed(crew, u.attack_missile_speed);   // DV52: a Tough crew's rockets like the Tough's
            if (crew == "tough") { HasExplosivesFlag = true; DamageIsMissile = true; }
            Damage *= CrewFirepower;                                                       // Zod: x driver_info.size() (vapc.cpp:341); DV15: x robots aboard with that weapon
        }

        // ------------------------------------------------------------------ server tick
        internal bool InertTerrainRock => Kind == ZKind.MapItem && Type == "rock" &&
            Owner == Team.Neutral && U == null && MaxStamina == 0 && Stamina == 0 &&
            Waypoints.Count == 0 && AttackObject == null && !IsMoving && !IsRunning &&
            !Stunned && !DoAutoRepair && !doCloseLid && !UpdatedWaypoints && !UpdatedVelocity &&
            !UpdatedAttackObjectHealth && !UpdatedAttackObjectDriverHealth && EnteredTargetId < 0 &&
            DeleteGrenadeBoxId < 0 && DestroyFortId < 0 && EnteredRepairId < 0 &&
            BuildUnitType == null && !RepairUnitReady;

        public void ProcessServer(double time)
        {
            double dt = time - lastProcessTime;
            lastProcessTime = time;
            if (IsGeneralBike) BikeStepX=BikeStepY=0;
            if (IsHovercraft) BeginHoverTick();
            if (ZWorld.PerfFastRules && Kind == ZKind.MapItem && Type == "rock" &&
                Owner == Team.Neutral && Waypoints.Count == 0 && AttackObject == null &&
                !IsMoving && !IsRunning && !Stunned && !DoAutoRepair && !doCloseLid &&
                World.UnitTesting == null)
            {
                ResetServerOutputs();
                // A rock has no robot or tank behavior profile.
                Stamina += dt * World.S.run_recharge_rate;
                if (Stamina > MaxStamina) Stamina = MaxStamina;
                if (!Destroyed && time >= nextPassiveCheck) nextPassiveCheck = time + 0.5;
                return;
            }
            ResetServerOutputs();
            if (DoAutoRepair && time >= NextAutoRepairTime) { DoAutoRepair = false; World.AutoRepair(this); }   // :4235-4257
            ProcessRunStamina(dt);
            if (Destroyed || World.UnitTesting != null && World.UnitTesting.Held(this)) return;
            if (IsRobot) UnderFireStep();
            // Ordinary scenery can take damage and block a route, but has no orders or weapons.
            // Keep the shared reset, repair and stamina work above, and the passive check's clock.
            if (Kind == ZKind.MapItem && Owner == Team.Neutral && Waypoints.Count == 0 &&
                AttackObject == null && !IsMoving && !IsRunning && !Stunned && World.UnitTesting == null)
            {
                ProcessServerLid(time);
                if (time >= nextPassiveCheck) nextPassiveCheck = time + 0.5;
                return;
            }
            if (Kind == ZKind.Building) { ProcessBuilding(time); return; }                                    // BuildUnit / RepairUnit (:1456-1462)
            if (IsFortDefender) { FortDefenderManStep(time); return; }                                        // fort_defender_v1 DV41: no orders, no pathing, fires from his ring
            if (IsShuttle && ShuttleStep(time, dt)) return;                                               // DV118: the playable shuttle flies by its own plan, no weapon (Sim/ZWorld.Shuttle.cs)
            RestStep(time);                                                                                    // DV75 idle rest (DC2): a long-idle crew rests in the open hatch (ZObject.IdleRest.cs)
            ElectroTick();                                                                                     // electrobot_v1 DV45: tesla recharge end / dropped windup
            if (ExitWalkHold(time)) return;                                                                    // DV132: still getting out of the shuttle / an APC: no step, no shot, no engage (Sim/ZObject.ExitWalk.cs)
            if ((IsEvilZod || IsGeneralBike) && EvilStep(time, dt)) return;                                                       // DV161: his clocks and heal; the power dash holds him (Sim/ZEvilZod.cs)
            if (EvilGuarding) EvilGuardStep();                                                                 // DV165: blue's last defense holds his spot, steps a little, walks home (Sim/ZEvilZod.Appear.cs)
            if (RamDoomHold()) return;                                                                         // 1.5 DV182 (kit mammoth_ram): a vehicle the Mammoth rammed is held (no step, shot or order) until it is destroyed (Sim/ZObject.MammothRam.cs)
            if (GustHold(time)) return;
            if (StunHold(time)) return;                                                                        // electrobot_v1 DV45: stunned: no move, still fires (ZObject.Electro.cs)
            if (AttackObject != null && World.HiddenFromOrders(Owner, AttackObject)) Disengage();
            if (GhillieProcess(time)) return;
            BehaviorTick();
            if (IsGeneralBike) BikeSight(dt);
            ProcessServerLid(time);
            int rpPath = ZRuleProf.Enter(ZRuleProf.Path); World.Pathing?.PreProcess(this); ZRuleProf.Exit(rpPath);                                                                   // OpenZ pathing: deferred re-path / give-up / arrival

            if (SquadErrand != null || SquadReturning) SquadRunTick(time);
            LastAttackPlayerGiven = false;
            fortRush = false;                                                                                  // boarding_nb_v1 DV34: ProcessEnterFortWP sets it again
            if (UnmannedHold(time)) return;
            if (IsGeneralBike || IsEvilZod) CommanderContact();                                                                    // DV79 unmanned stop: nobody inside: no order, no step, no shot (ZObject.Unmanned.cs)
            int rpOrders = ZRuleProf.Enter(ZRuleProf.Orders); PatrolStep();                                                                                      // DV68 (CTL1): a patrol turns round at the end of a leg
            CrocFleeStep(time);                                                                                // level 16: no order, in the water, a crocodile hunts near: to the bank (ZWorld.Crocodiles.cs)
            if (pdBoosted) PremiumDodgeSettle();                                                               // 1.4 DV173: its step aside is over: the plain speed back before the next waypoint (Sim/ZObject.PremiumDodge.cs)
            if (Waypoints.Count == 0 && World.BoxOrdersOpen) BoxOrderStand();                          // 1.5 N29b (kit ue_boxes_range_n29b, DV194): a unit of a group ordered onto a box fires at it from its place (Sim/ZWorld.UeBoxGroup.cs); false at once in every level
            if (!RamStep(time, dt) && Waypoints.Count > 0 && !BehaviorHoldRegroup && (BehaviorReleaseStance || !ElectroStand() && !SniperStand()))                                      // DV83: the Electrobot stands and fires before any walking step (ZObject.ElectroSteady.cs); DV120: a sniper before an agro / attack walking step (ZObject.SniperSteady.cs)
            {
                var wp = Waypoints[0];
                bool isNew;
                if (!wp.Equals(lastWp))
                {
                    isNew = true; lastWp = wp; if (!IsGeneralBike && !IsHovercraft && (World.Pathing == null || !World.Pathing.KeepSubPixelFor(this))) XOver = YOver = 0;   // DV44: no snap of the sub-pixel carry (ZCommit.Settle.cs)
                    cur = default;                         // clear_and_kill
                    SetTarget(CenterX, CenterY);           // initial "stop"
                    IsRunning = false;
                }
                else isNew = false;

                if (wp.mode != WpMode.Attack) attackingFogContact = false;
                bool canApproach = wp.mode == WpMode.Enter || wp.mode == WpMode.EnterFort || wp.mode == WpMode.CraneRepair;
                bool approach = canApproach && World.TryFogApproach(Owner, wp, World.Get(wp.refId));
                if (approach != approachingFogContact)
                {
                    StopMove();
                    ClearCur();
                    approachingFogContact = approach;
                    isNew = true;
                }
                if (approach) ProcessMoveWP(dt, isNew, true);
                else switch (wp.mode)
                {
                    case WpMode.Move: ProcessMoveWP(dt, isNew, true); break;
                    case WpMode.ForceMove: ProcessMoveWP(dt, isNew, false); break;
                    case WpMode.Dodge: ProcessDodgeWP(dt, isNew); break;
                    case WpMode.Enter: ProcessEnterWP(dt, isNew); break;
                    case WpMode.Attack: LastAttackPlayerGiven = wp.playerGiven; ProcessAttackWP(dt, isNew); break;
                    case WpMode.Agro: ProcessAgroWP(dt, isNew); break;
                    case WpMode.PickupGrenades: ProcessPickupWP(dt, isNew); break;
                    case WpMode.CraneRepair: ProcessCraneRepairWP(dt, isNew); break;
                    case WpMode.UnitRepair: ProcessUnitRepairWP(dt, isNew); break;
                    case WpMode.EnterFort: ProcessEnterFortWP(dt, isNew); break;
                    default: KillWP(); break;
                }
            }
            ZRuleProf.Exit(rpOrders);   // b109: rule tick timer per part, log only (Sim/ZRuleProf.cs)
            if (RepairWeaponsLocked) return;
            ChargeAfterOrders();                                                                       // DV121: a jeep's own run-over charge, the next robot, the drive back to its spot (Sim/ZObject.JeepCharge.cs)
            CheckWalkOverCrate();
            RamFireDrop(time);   // 1.5 DV188 (kit ram_polish): Sim/ZObject.RamPolish.cs: a barred target dropped, the next one picked this tick
            CheckPassiveEngage(time);
            HeavyRockStep(time);                                                                       // DV164: a heavy tank standing idle clears the rock it clips (Sim/ZObject.HeavyRock.cs)
            int rpCombat = ZRuleProf.Enter(ZRuleProf.Combat);
            if(!IsHovercraft || HoverFace(dt)) ProcessAttackDamage(time, LastAttackPlayerGiven);
            CraneGunStep(time);                                                                       // vehicles_nb_v1 DV31: the crane's driver shoots back (ZObject.VehiclesNb.cs)
            DriverFireStep(time); MechHandGunStep(time); ZRuleProf.Exit(rpCombat);                                                                     // DV87: the hatch driver of a tank fires his own weapon; the APC's lone driver drops back in (ZObject.DriverFire.cs); DV146: the mech's hand gun between two rocket shots (ZObject.MechHandGun.cs)
        }

        public void SetLastProcessTime(double t) => lastProcessTime = t;

        // ------------------------------------------------------------------ waypoints: move
        bool BikeRideThrough(ZWaypoint wp) => IsGeneralBike && wp.mode == WpMode.Move &&
            wp.playerGiven && !wp.fightOnWay && World.IsHumanTeam(Owner);
        // ------------------------------------------------------------------ waypoints: move
        void ProcessMoveWP(double dt, bool isNew, bool stoppable)
        {
            var wp = Waypoints[0];
            if (isNew)
            {
                int wtx = wp.x, wty = wp.y; World.LavaOwnSpot(this, wp, ref wtx, ref wty);
                SetTarget(wtx, wty);
                if (stoppable) StartPath(); else SetVelocity();
                if (!MarchGrabBoostNow)
                    foreach (var f in World.Flags)                                         // run for flags (:2729-2747)
                        if (Dist(f.LocX, f.LocY, wp.x, wp.y) <= 32 && (f.Owner == Owner || World.CanCaptureFlag(Owner, f))) { CaptureRun(wp.x, wp.y); break; }   // DV54: a capture runs (ZObject.AiCombat.cs)   // parity P9: Zod DistanceFromCoords measures from the flag's loc (top-left), zobject.cpp:908-916
            }
            // A normal bike move keeps riding. Passive fire, explicit targets and
            // Ctrl attack-moves still use their ordinary handlers.
            if (!BikeRideThrough(wp) && CheckAttackTo(wp)) return;
            if (stoppable && GrabOnTheWay(wp)) return;                                  // DV84: a flag / an empty vehicle right beside the way of a plain move (ZObject.GrabCertain.cs)
            if (stoppable && FormationStep(dt)) return;
            if (stoppable && CoverStunnedLeader(wp, isNew)) return;                                 // DV24: a minion walks in its squad's V (ZFormation.cs)
            if (!cur.gotPfResponse && stoppable) return;
            if (!ProcessMoveOrKillWP(World.Pathing != null ? dt * World.Pathing.RegroupPace(this) : dt, stoppable)) return;   // DV44: DV24's catch-up on a regroup (ZCommit.Follow.cs)
            if (!ReachedTarget()) return;
            if (!NextPathPoint() && !(World.Pathing != null && World.Pathing.SoftGoalHold(this))) KillWP();   // pathing v3 DV47: at debris short of its goal it waits, then over it (ZPathV3.cs)
        }

        void StartPath()
        {
            using var fogPath = World.Path.UseKnownRocks(World.FogRockTiles(Owner));
            if (World.Pathing != null && World.Pathing.DeferPath(this)) return;                                 // DV44: minions follow their leader, requests budgeted per tick (ZCommit.cs)
            if (World.Pathing != null && !World.Pathing.PrepareStartPath(this)) return;                       // OpenZ pathing: unreachable goal -> nearest reachable
            bool throughRocks = RockPath();
            List<(int x, int y)> pts;
            if (World.Pathing != null && World.Pathing.TakeAiSafeRoute(this, out pts))
            {
                World.Path.ForceSearch = false;
                if (pts == null) { KillWP(); StopMove(); return; }
                cur.pathFindingId = World.Path.NextRequestId();
            }
            else if (World.Pathing != null && World.Pathing.TryTravelTimePath(this, throughRocks, out pts))
            {
                World.Path.ForceSearch = false;
                cur.pathFindingId = pts == null ? 0 : World.Path.NextRequestId();
            }
            else
            {
                cur.pathFindingId = World.Path.FindPath(LocX + 8, LocY + 8, cur.x, cur.y, IsRobot, throughRocks, out pts);
                if (cur.pathFindingId != 0 && World.Pathing != null) pts = World.Pathing.CheckPath(this, pts);
            }
            if (cur.pathFindingId != 0) { StopMove(); World.QueuePathResult(this, cur.pathFindingId, pts); }
            else { cur.gotPfResponse = true; SetVelocity(); }
        }

        internal bool HasActiveMoveRoute => cur.gotPfResponse && Waypoints.Count > 0 &&
            Waypoints[0].mode == WpMode.Move && Waypoints[0].IsPlayerMoveOrder && Waypoints[0].Equals(lastWp);

        bool NextPathPoint()
        {
            if (cur.pfPoints == null || cur.pfPoints.Count == 0) return false;
            SetTarget(cur.pfPoints[0].x, cur.pfPoints[0].y);
            SetVelocity();
            cur.pfPoints.RemoveAt(0);
            return true;
        }

        /// <summary>zobject.cpp:4779-4799 (called by the world one tick after the request, like the path thread)</summary>
        internal void PostPathFindingResult(int id, List<(int x, int y)> pts)
        {
            if (id != cur.pathFindingId || id == 0) return;
            cur.gotPfResponse = true;
            cur.pfPoints = pts ?? new List<(int, int)>();
            cur.pathFindingId = 0;
            World.DebugDecision?.Invoke(this, "Pathfinding", pts == null || pts.Count == 0 ? "No route points returned" : "Route calculated: " + pts.Count + " points");
            NextPathPoint();
        }

        bool ProcessMoveOrKillWP(double dt, bool stoppable = true)
        {
            if (stoppable && BoxInTheWay()) return false;                                // 1.5 N29 (kit ue_boxes_range_n29, DV194): a box in the way is attacked from the weapon range, not at the contact (Sim/ZWorld.UeBoxRange.cs)
            if (!ProcessMove(dt, stoppable, out int sx, out int sy))
            {
                World.DebugDecision?.Invoke(this, "Pathfinding",
                    $"Movement blocked: order={PathMode}; position=({CenterX},{CenterY}); goal=({cur.x},{cur.y}); obstruction=({sx},{sy})");
                if (sx >= 0 && sy >= 0 && DoAttackImpassableAtCoords(sx, sy)) return false; // blast the rock in the way
                if (World.Pathing != null && World.Pathing.OnBlocked(this, sx, sy)) return false;   // OpenZ pathing: re-path before giving up
                KillWP();
                return false;
            }
            return true;
        }

        /// <summary>zobject.cpp:3716-3747</summary>
        bool DoAttackImpassableAtCoords(int x, int y)
        {
            if (!HasExplosives()) return false;
            foreach (var o in World.Objects)
            {
                if (!o.IsDestroyableImpass || !o.CausesImpassAtCoord(x, y) || !CanAttackObject(o)) continue;
                // An approach to a firing position can itself hit the same obstacle. Repeating
                // the current order never advances the path. Let OnBlocked find a clean route.
                if (PathMode == WpMode.Attack && Waypoints[0].refId == o.Id) return false;
                Waypoints.Insert(0, new ZWaypoint { mode = WpMode.Attack, refId = o.Id, x = o.CenterX, y = o.CenterY });
                CloneMinionWayPoints();
                return true;
            }
            return false;
        }

        bool ProcessMove(double dt, bool stoppable, out int stopX, out int stopY) { int rp = ZRuleProf.Enter(ZRuleProf.Move); bool r = ProcessMoveCore(dt, stoppable, out stopX, out stopY); ZRuleProf.Exit(rp); return r; }   // b109: rule tick timer per part, log only (Sim/ZRuleProf.cs)
        bool ProcessMoveCore(double dt, bool stoppable, out int stopX, out int stopY)
        {
            stopX = stopY = 0;
            if (IsZ(Dx) && IsZ(Dy)) return true;
            if (IsGeneralBike)
            {
                dt = BikeTravel(dt);
                if (dt <= 0) return true;
            }
            var pathing = World.Pathing != null && World.Pathing.Enabled ? World.Pathing : null;
            bool marchGrabBoost = MarchGrabBoostNow;
            if (marchGrabBoost != marchGrabPaceApplied) RefreshMovePace(pathing, marchGrabBoost);
            double vx = Dx, vy = Dy;
            BehaviorVelocity(dt, ref vx, ref vy);
            double pace = (Leader ?? this).AiFormationSpeedLimit;
            if (!marchGrabBoost && !BehaviorDodging && PathMode is WpMode.Move or WpMode.Attack or WpMode.Agro && vx * vx + vy * vy > pace * pace)
            {
                double ratio = pace / Math.Sqrt(vx * vx + vy * vy);
                vx *= ratio;
                vy *= ratio;
            }
            BehaviorLimitStep(dt, ref vx, ref vy);
            double nx = LocX + (vx * dt) + XOver, ny = LocY + (vy * dt) + YOver;
            if (IsHovercraft) HoverStep(dt,ref nx,ref ny);
            if (IsGeneralBike)
            {
                // A step past an exact curb can hit the neighbouring solid
                // pixel before ReachedTarget corrects it. Stop at the corner.
                nx = PosX + BikeLimit(nx - PosX, cur.x - CenterX - XOver);
                ny = PosY + BikeLimit(ny - PosY, cur.y - CenterY - YOver);
            }
            bool guardMinion = pathing != null && IsMinion && stoppable;
            if (pathing != null && !pathing.Gate(this, ref nx, ref ny)) { if (IsRobot) WalkDisengage(); return true; }
            if (stoppable && RadarMoving && (!IsZ(vx) || !IsZ(vy)))
            {
                bool blockedTerrain = !RadarTerrainStep(nx, ny);
                if (blockedTerrain || !RadarActualStep(nx, ny))
                {
                    NoteRadarStop(vx, vy, blockedTerrain);
                    if (BehaviorDodging)
                    {
                        FinishBehaviorDodge(blockedTerrain ? "Radar blocked by terrain" : "Radar blocked by unit");
                        StopMove();
                        return true;
                    }
                    stopX = stopY = -1; // A combat manoeuvre stops without creating an attack order for the blocker.
                    return false;
                }
            }
            int inx = (int)Math.Floor(nx), iny = (int)Math.Floor(ny);
            if (World.EntersForbiddenIce(this, inx, iny)) return ReachedTarget();
            if (IsHovercraft && World.Path.HoverEntersFoot(LocX, LocY, inx, iny, WidthPix, HeightPix, out stopX, out stopY))
                return false;
            if (IsMinion) stoppable = false;                                           // minions never stoppable
            if (guardMinion && ((pathing.MinionWouldClip(this, inx, iny, out stopX, out stopY) && !pathing.SoftStep(this, inx, iny)) || pathing.SoftHardStep(this, inx, iny, ref stopX, ref stopY))) return ReachedTarget();   // (pathing v3 DV47: on debris never into a hard tile)   // research 11.9
            if (stoppable && World.Path.WithinImpassable(inx + 1, iny + 1, WidthPix - 2, HeightPix - 2, out stopX, out stopY, IsRobot)
                && !(pathing != null && (pathing.EmbeddedEscape(this, inx, iny) || pathing.SoftStep(this, inx, iny))))   // pathing v3 DV47: over soft blockers (ZPathV3.cs)
                return ReachedTarget();
            if (!stoppable && LavaWalkHalt(inx, iny)) return true;                     // DV152: a walk into / out of lava never enters a rock, building or cliff tile; it ends there (ZWorld.Lava.cs)
            if (IsRobot) WalkDisengage();                                              // robots don't attack while moving (DV57: grunt / psycho / laser keep firing, ZObject.FireOnMove.cs)
            if (IsGeneralBike)
            {
                // The view predicts one tick ahead. Never coast past the
                // waypoint only to snap back when we turn in place.
                double lx = cur.x - (WidthPix >> 1) - nx, ly = cur.y - (HeightPix >> 1) - ny;
                BikeStepX = BikeLimit(nx - PosX, lx);
                BikeStepY = BikeLimit(ny - PosY, ly);
            }
            if (dt > 0)
            { BehaviorStepDx = (float)((nx - PosX) / dt); BehaviorStepDy = (float)((ny - PosY) / dt); }
            if (BehaviorDodging)
            {
                if (Behavior != null) BehaviorRecordTravel(Math.Sqrt((nx - PosX) * (nx - PosX) + (ny - PosY) * (ny - PosY)));
                World.UnitTesting?.RecordDodgeStep(this, inx - LocX, iny - LocY);
            }
            XOver = nx - inx; YOver = ny - iny;
            LocX = inx; LocY = iny;
            CenterX = LocX + (WidthPix >> 1); CenterY = LocY + (HeightPix >> 1);
            World.NbMoved(this);                                                       // 1.4 speed-up 5 (Sim/ZWorld.NeighbourGrid.cs): the neighbour grid follows the step
            NoteFacing();                                                              // combat_nb_v1 DV27: last heading (hits from behind)
            if (!IsZ(Dx) || !IsZ(Dy))
            {
                RefreshMovePace(pathing, marchGrabBoost);
                if (SprintNow) World.SprintTicks++;
            }
            return true;
        }

        void RefreshMovePace(ZPathing pathing, bool marchGrabBoost)
        {
            double previous = RealMoveSpeed;
            double tile = World.Map.TileWalkSpeed(CenterX, CenterY);
            if (pathing != null) tile = pathing.SafeTileSpeed(this, tile);
            double plain = MoveSpeed * BizonWadePace(tile) * DamagedSpeed();
            marchGrabPaceApplied = marchGrabBoost;
            if (marchGrabBoost)
                RealMoveSpeed = OnReturnLeg || OnErrand ? SquadRunPace(plain) : Math.Min(plain + 54, 216);
            else
            {
                double run = RunSpeed();
                if (MoveBoost1996) run = Math.Max(run, ZWorld.SprintPct / 100.0);
                RealMoveSpeed = IsRobot ? UnderFireSpeed(plain, run) : plain * run;
            }
            if (strikePace < 1.0) RealMoveSpeed *= StrikePaceNow;
            PremiumDodgePace();
            SprintPace();
            if (RealMoveSpeed == previous) return;
            if (previous > 0) { Dx = (float)(Dx / previous); Dy = (float)(Dy / previous); }
            Dx = (float)(Dx * RealMoveSpeed); Dy = (float)(Dy * RealMoveSpeed);
            UpdatedVelocity = true;
        }

        public void SetTarget(int x, int y)
        {
            cur.x = x; cur.y = y; cur.sx = CenterX; cur.sy = CenterY;
            cur.adx = Math.Abs(cur.x - cur.sx); cur.ady = Math.Abs(cur.y - cur.sy);
        }

        bool ReachedTarget()
        {


            if (IsHovercraft) return Math.Abs(CenterX + XOver - cur.x) < .00001 && Math.Abs(CenterY + YOver - cur.y) < .00001;
            // On a negative axis, floor() reaches the last pixel before
            // the bike does. Keep its fractional travel to avoid a short jump.
            if (IsGeneralBike && ((cur.sx > cur.x && CenterX == cur.x && XOver > .00001) ||
                                  (cur.sy > cur.y && CenterY == cur.y && YOver > .00001))) return false;
            if (BehaviorReached(out bool reached)) return reached;
            if (CenterX == cur.x && CenterY == cur.y) { XOver = YOver = 0; return true; }
            if (Math.Abs(CenterX - cur.sx) >= cur.adx && Math.Abs(CenterY - cur.sy) >= cur.ady)
            {
                SetCords(cur.x - (WidthPix >> 1), cur.y - (HeightPix >> 1));
                XOver = YOver = 0;
                return true;
            }
            return false;
        }

        public void SetVelocity()
        {
            float oldDx = Dx, oldDy = Dy;
            if (Waypoints.Count > 0)
            {
                Dx = cur.x - CenterX; Dy = cur.y - CenterY;
                // Attack orders refresh velocity every tick. Use the bike's actual
                // position, otherwise the last pixel of a diagonal leg alternates
                // between diagonal and sideways, triggering false braking and turns.
                if (IsGeneralBike || IsHovercraft) { Dx -= (float)XOver; Dy -= (float)YOver; }
                if (!IsZ(Dx) || !IsZ(Dy))
                {
                    float mag = (float)Math.Sqrt((float)((float)(Dx * Dx) + (float)(Dy * Dy)));
                    Dx /= mag; Dy /= mag;
                    Dx = (float)(Dx * RealMoveSpeed); Dy = (float)(Dy * RealMoveSpeed);
                }
            }
            else StopMove();
            if (!IsGeneralBike && !IsHovercraft)
            {
                if (Math.Abs((float)(Dx - oldDx)) < 0.1) Dx = oldDx;
                if (Math.Abs((float)(Dy - oldDy)) < 0.1) Dy = oldDy;
            }
            if (Dx != oldDx || Dy != oldDy) UpdatedVelocity = true;
        }

        public bool StopMove()
        {
            BehaviorActualSpeed = 0;
            CripplingActualSpeed = 0;
            if (!IsMoving) return false;
            Dx = 0; Dy = 0; UpdatedVelocity = true;
            return true;
        }

        void KillWP()
        {
            UpdatedWaypoints = true;
            if (Waypoints.Count > 0) Waypoints.RemoveAt(0);
            StopMove();
            lastWp = ZWaypoint.Cleared;
        }

        /// <summary>zobject.cpp:3354-3384: a force move, or a crane / repair / fort entry past its approach stage, can't be overwritten.</summary>
        public bool CanOverwriteWP()
        {
            if (Waypoints.Count == 0) return true;
            switch (Waypoints[0].mode)
            {
                case WpMode.ForceMove: return false;
                case WpMode.CraneRepair: return cur.stage == Stage.GotoEntrance;
                case WpMode.UnitRepair: return cur.stage == Stage.GotoEntrance || cur.stage == Stage.Wait;
                case WpMode.EnterFort: return cur.stage == Stage.GotoEntrance;
            }
            return true;
        }

        // ------------------------------------------------------------------ waypoints: combat
        /// <summary>zobject.cpp:3285-3339 attack-move: a random enemy unit within agro range gets an ATTACK waypoint in front.</summary>
        bool CheckAttackTo(ZWaypoint wp)
        {
            if (!wp.attackTo || !CanOverwriteWP()) return false;
            List<ZObject> choices = null;


            var squad = Leader ?? this;
            bool assist = ZWorld.CalmMoveDeviation && IsRobot && wp.playerGiven && wp.mode == WpMode.Move &&
                          !HoldPosition && !IsFortDefender && !squad.Patrolling && !squad.StrikeHeld && !squad.CpuRepairHeld && !squad.CpuDefendHeld &&
                          !World.IsHumanTeam(Owner);
            bool nearbyFight = false;
            foreach (var o in World.NearUnits(CenterX, CenterY, NbAgroReach(), ZWorld.PerfFastRules ? World.UnitObjects : World.Objects))   // 1.3 item 25 (units, same order); 1.4 speed-up 5 (Sim/ZWorld.NeighbourGrid.cs): only the units in agro reach, same order: the same choices and the same draw
            {
                if (!o.IsUnit || o.Owner == Team.Neutral || World.AreAllied(Owner, o.Owner) || o.Destroyed) continue;
                if (ZAi2026.IsRobotAgainstTank(this, o) && !WithinAttackRadius(o) && World.HasModernBot(Owner)) continue;
                if (!WithinAgroRadius(o) || !CalmMayFight(o) || !CanAutomaticallyApproachTowerGun(o)) continue;
                if (DeferredApproach(WpMode.Agro, o)) continue;
                if (assist && (o.KillAt >= 0 || !CanAttackObject(o))) continue;
                var ally = o.AttackObject;
                if (assist && ally != null && World.AreAllied(Owner, ally.Owner) && ally.IsUnit &&
                    !ally.Destroyed && ally.KillAt < 0 && WithinAttackRadius(o))
                {
                    if (!nearbyFight) { choices?.Clear(); nearbyFight = true; }
                }
                else if (nearbyFight || SkipUnreachable(o)) continue;
                (choices ??= new List<ZObject>()).Add(o);
            }
            if (choices == null) return false;
            var c = RamFirstPrefer(choices, choices[World.Rng.Next(choices.Count)]); /* 1.5 DV189 (kit ram_first): the nearest RAM-FIRST choice, the draw kept */                           // quirk 11.11: random, not closest
            Waypoints.Insert(0, new ZWaypoint { mode = WpMode.Attack, refId = c.Id, x = c.CenterX, y = c.CenterY });
            return true;
        }

        /// <summary>zobject.cpp:2233-2328</summary>
        void ProcessAgroWP(double dt, bool isNew)
        {
            var wp = Waypoints[0];
            if (isNew) { cur.agroX = CenterX; cur.agroY = CenterY; cur.stage = Stage.Attack; }
            var t = World.Get(wp.refId);
            if (!CanAttackObject(t)) { KillWP(); return; }
            if (!Within(t.CenterX, t.CenterY, cur.agroX, cur.agroY, AgroReachTo(t) + wp.leash))   // DV53: a help call's leash reaches the attacker
            {
                if (ElectroSteady || SniperNoWalkBack()) { KillWP(); return; }          // DV83: the Electrobot stays where the chase ended, no walk back; DV120: a sniper too
                if (cur.stage != Stage.Return) { DuelLeftRange(false); cur.stage = Stage.Return; SetTarget(cur.agroX, cur.agroY); SetVelocity(); }
            }
            else if (cur.stage != Stage.Attack) { cur.stage = Stage.Attack; SetTarget(t.CenterX, t.CenterY); SetVelocity(); }
            if (cur.stage == Stage.Attack)
            {
                if (TacticalRouteStep(t, dt, true)) return;
                if (!CanSee(t)) { KillWP(); return; }
                if (RamFirstStep(t, dt, false)) return;   // 1.5 DV189 (kit ram_first): Sim/ZObject.RamFirst.cs: a RAM-FIRST target in gun range: drive in, the gun on it
                int dm = WithinAttackRadius(t) && !ElectroCloseIn(t) && !SniperCloseIn(t) ? DuelStep(t, dt, true) : -1;   // DV9 (ZObject.Duel.cs): manoeuvre / approach engaged / Zod; DV83: the Electrobot closes in on a target that moves away first; DV120: a sniper closes in 16 px inside its range
                if (dm == ZDuel.Stand) { StopMove(); Engage(t); }
                else if (dm != ZDuel.Manoeuvre) { if (dm < 0) DuelLeftRange(false); SetTarget(t.CenterX, t.CenterY); SetVelocity(); if (!ProcessMoveOrKillWP(dt)) return; }
            }
            else
            {
                if (!ProcessMoveOrKillWP(dt)) return;
                if (!ReachedTarget()) return;
                KillWP();
            }
        }

        bool attackingFogContact, approachingFogContact;
        int fogAttackX, fogAttackY;

        void ProcessFogAttack(double dt, int x, int y, bool isNew)
        {
            Disengage();
            if (!attackingFogContact || isNew || x != fogAttackX || y != fogAttackY)
            {
                StopMove();
                ClearCur();
                attackingFogContact = true;
                fogAttackX = x;
                fogAttackY = y;
            }
            if (Within(CenterX, CenterY, x, y, AttackRadius) && (!LosActive || World.Sight.Clear(CenterX, CenterY, World.Sight.ExemptOf(this), x, y, 0)))
            {
                StopMove();
                FireAtFogContact(x, y);
                return;
            }
            if (!CanMove || cur.pathFindingId != 0) return;
            if (!cur.gotPfResponse)
            {
                SetTarget(x, y);
                StartPath();
                return;
            }
            SetVelocity();
            if (!ProcessMoveOrKillWP(dt)) return;
            if (ReachedTarget() && !NextPathPoint()) StopMove();
        }

        void FireAtFogContact(int x, int y) => FireAtPoint(x, y, playerGiven: true);

        bool FireAtPoint(int x, int y, bool playerGiven)
        {
            double time = World.Time;
            if (!CanAttack() || BehaviorHoldFire() || time < nextDamageTime) return false;
            nextDamageTime = time + AttackSpeed;
            if (!DamageIsMissile)
            {
                World.Emit(ZEventType.Hitscan, this, null, x, y);
                return true;
            }
            if (World.UsesHowitzerSpread(Type)) World.ScatterHowitzerShot(ref x, ref y);
            var shell = new ZMissile { team = Owner, attackerId = Id, x = x, y = y, damage = Damage,
                radius = DamageRadius, playerGiven = playerGiven };
            shell.CalcExplodeTime(CenterX, CenterY, MissileSpeed, time);
            World.AddMissile(shell);
            World.Emit(ZEventType.MissileFired, this, null, x, y, (float)(shell.explodeTime - time), shell.radius);
            return true;
        }

        /// <summary>zobject.cpp:2330-2479</summary>
        double nextApproach;
        bool SquadApproach(ZObject target)
        {
            if (!IsMinion || Leader.Destroyed || Leader.PathMode != WpMode.Attack ||
                Leader.Waypoints[0].refId != target.Id || Leader == target ||
                target.ShuttleAirborne || World.Pathing.Reach == null) return false;
            double radius = Math.Min(RangeTo(target), HeroPlanRadius()) - 8;
            double ax = Leader.CenterX - target.CenterX, ay = Leader.CenterY - target.CenterY;
            double dist = Math.Sqrt(ax * ax + ay * ay);
            if (radius < 40 || dist < 1 || dist > radius + 180 ||
                !Within(CenterX, CenterY, target.CenterX, target.CenterY, radius + 248)) return false;

            // Sweep a footprint, using the same four-pixel sampling as pathing.
            // Never ignore a closed passage or the normal unit spacing gate.
            double side = ((CenterY - Leader.CenterY) * ax - (CenterX - Leader.CenterX) * ay);
            double bend = Math.Abs(side) > dist * 2 ? Math.Sign(side) : ((MemberIndex & 1) == 1 ? 1 : -1);
            double step = (ZPathing.SquadSpacing * ZFormation.BodyScale(Type) + 8) / radius;
            var reach = World.Pathing.Reach;
            bool line = NeedsSightTo(target);
            int ex = line ? World.Sight.ExemptOf(target) : 0;
            int count = Math.Min(6, Leader.Minions.Count * 2);
            for (int k = 0; k < count; ++k)
            {
                double angle = ((k >> 1) + 1) * ((k & 1) == 0 ? bend : -bend) * step;
                double c = Math.Cos(angle) * radius / dist, s = Math.Sin(angle) * radius / dist;
                int x = target.CenterX + (int)Math.Round(ax * c - ay * s);
                int y = target.CenterY + (int)Math.Round(ax * s + ay * c);
                if (Math.Abs(x - CenterX) + Math.Abs(y - CenterY) < 2) continue;
                bool blocked = false;
                foreach (var mate in Leader.Minions)
                {
                    if (mate == null || mate == this || mate.Destroyed) continue;
                    if (Within(x, y, mate.CenterX, mate.CenterY, 22) ||
                       (mate.IsMoving && mate.PathMode == WpMode.Attack && Within(x, y, mate.PathTargetX, mate.PathTargetY, 22)))
                    { blocked = true; break; }
                }
                if (blocked || !InReach(target, x, y, RangeTo(target)) ||
                    World.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                    (line && !World.Sight.Clear(x,y,0,target.CenterX,target.CenterY,ex))) continue;
                int steps = (int)(Dist(CenterX, CenterY, x, y) / 4) + 1;
                for (int j = 1; j <= steps; j++)
                {
                    int lx = LocX + (int)Math.Round((x - CenterX) * (double)j / steps);
                    int ly = LocY + (int)Math.Round((y - CenterY) * (double)j / steps);
                    if (!reach.BoxFree(lx, ly, WidthPix, HeightPix, true, false))
                    { blocked = true; break; }
                }
                if (blocked) continue;
                SetTarget(x, y);
                cur.initAttackX = target.CenterX; cur.initAttackY = target.CenterY;
                cur.gotPfResponse = true;
                cur.pfPoints = null;
                return true;
            }
            return false;
        }

        void ProcessAttackWP(double dt, bool isNew)
        {
            var wp = Waypoints[0];
            var t = World.Get(wp.refId);
            if (wp.aiStationaryReply && (!IsMinion || t == null || t.Destroyed || World.HiddenFromOrders(Owner, t) ||
                !WithinAttackRadius(t) || nextDamageTime > World.Time || t.AttackObject != this))
            {
                Disengage();
                KillWP();
                return;
            }
            if (World.TryFogAttack(Owner, wp, t, out var point))
            {
                ProcessFogAttack(dt, point.X, point.Y, isNew);
                return;
            }
            if (attackingFogContact) { attackingFogContact = false; StopMove(); ClearCur(); }
            if (World.HiddenFromOrders(Owner, t) || !CanAttackObject(t)) { Disengage(); KillWP(); return; }
            if (t.IsUnit)
            {
                LastUnitAttackId = t.Id;
                LastUnitAttackAt = World.Time;
            }
            if (!FortGunAnswering(t) && CalmNoChase(t)) { KillWP(); return; }                                   // b49: an attack on the way of the player's order ends when its target is out of range (ZObject.Calm.cs)
            if (IsEvilZod && EvilDashOrder(wp, t, isNew)) return;                       // DV161: on a given attack order the power dash before any walking step (Sim/ZEvilZod.cs)
            if (BotAttackThroughCover(t)) return;
            if (botAttackCover != null)
            {
                if (AttackObject == botAttackCover && t != botAttackCover) Disengage();
                botAttackCover = null;
            }
            if (RamFirstStep(t, dt, true)) return;   // 1.5 DV189 (kit ram_first): Sim/ZObject.RamFirst.cs: a RAM-FIRST target in gun range: drive in, the gun on it
            if (TacticalRouteStep(t, dt, false)) return;
            if (WithinAttackRadius(t))
            {                                                                           // DV9 (ZObject.Duel.cs): a vehicle duel manoeuvres and fires; at the
                int dm = DuelStep(t, dt, false);                                        // very edge of range it keeps driving its approach, engaged
                if (dm == ZDuel.Manoeuvre) return;
                if (dm == ZDuel.Stand)
                {
                    if (IsRobot && !IsEvilZod && IsRunning && HumanDirectOrder && !wp.aiPlanned && ZWorld.ApproachDeviation &&
                        World.Pathing?.Enabled == true && t.IsUnit) IsRunning = false;
                    StopMove(); Engage(t); return;
                }
            }
            else DuelLeftRange(true);                                                   // DV9: a manoeuvre that lost range re-plans the chase from here
            if (cur.pathFindingId != 0) return;
            if (IsRobot && !IsEvilZod && ZWorld.ApproachDeviation && World.Pathing?.Enabled == true &&
                HumanDirectOrder && !wp.aiPlanned && CanMove && t.IsUnit)
            {
                bool shifted = Math.Abs(t.CenterX - cur.initAttackX) + Math.Abs(t.CenterY - cur.initAttackY) > 24;
                bool replan = !cur.gotPfResponse || !IsMoving || PathHeld || shifted;
                if (replan && (isNew || World.Time >= nextApproach))
                {
                    nextApproach = World.Time + .35;
                    if (!ShowDamaged && Stamina >= 1 && (!IsMoving || isNew || shifted)) IsRunning = true;
                    // Reacquire from the place we planted our feet. An old end
                    // point can be behind us after the target changes direction.
                    if (!SquadApproach(t) && cur.gotPfResponse && shifted && PS.level == 0 &&
                        (!IsMoving || (cur.pfPoints == null || cur.pfPoints.Count == 0) && !PathHeld))
                        ClearCur();
                }
            }
            if (!cur.gotPfResponse)
            {
                bool zodGoal = t.NearestAttackLoc(LocX, LocY, out int ex, out int ey, AttackRadius, IsRobot);
                if (!zodGoal) { ex = t.LocX + 8; ey = t.LocY + 8; }
                int gx = ex, gy = ey;
                if (!ApproachPlan(t, ref ex, ref ey) &&                                 // combat_nb_v1 DV28: the nearest reachable spot in range, not the target itself
                    !LosPlanAttack(t, zodGoal && ex == t.CenterX && ey == t.CenterY, ref ex, ref ey)) { TowerPlanFailed(t); FortGunPlanFailed(t); if (!OrderPlanFallback(wp, t)) KillWP(); return; }   // DV23: no spot with a clear shot anywhere; DV153: a fort tower gun is then remembered as unreachable (Sim/ZObject.TowerAnswer.cs)
                SetTarget(ex, ey);
                bool losSpot = ex != gx || ey != gy;                                    // DV23: re-plan when the TARGET moves (not the shot spot)
                cur.initAttackX = losSpot ? t.CenterX : cur.x; cur.initAttackY = losSpot ? t.CenterY : cur.y;
                if (ApproachWalk()) return;                                             // combat_nb_v1 DV28: the breadth-first path round parked units
                StartPath();
                return;
            }
            if (Math.Abs(t.CenterX - cur.initAttackX) > AttackRadius || Math.Abs(t.CenterY - cur.initAttackY) > AttackRadius)
            { StopMove(); ClearCur(); return; }                                         // target moved away: re-plan
            SetVelocity();
            if (!ProcessMoveOrKillWP(dt)) return;
            if (!ReachedTarget()) return;
            if (!NextPathPoint()) { StopMove(); ClearCur(); }
        }

        ZObject botAttackCover;
        internal ZObject LastCoverShot { get; private set; }

        bool BotAttackThroughCover(ZObject target)
        {
            if (!LosActive || !DamageIsMissile || !HasExplosivesFlag || target.Owner == Team.Neutral ||
                World.IsHumanTeam(Owner) || !InPlannedReach(target, CenterX, CenterY, AttackRadius) ||
                !World.EngageBarrierBetween(CenterX, CenterY, target.CenterX, target.CenterY))
                return false;

            var cover = World.AttackCoverBetween(this, target);
            if (cover == null || !CanAttackObject(cover) || !WithinAttackRadius(cover) ||
                World.HiddenFromOrders(Owner, cover))
                return false;

            // Keep the original attack order while the hostile shot opens the line.
            if (World.AttackCoverOpening(this, cover))
            {
                StopMove();
                Disengage();
                return true;
            }

            // Use a clean breach from the current position. Leave longer breaches to the normal approach.
            if (cover.Health > Damage || !World.SafeAttackCoverShot(this, cover)) return false;
            StopMove();
            Engage(cover);
            botAttackCover = cover;
            return true;
        }

        void ClearCur() { var k = cur; cur = default; cur.agroX = k.agroX; cur.agroY = k.agroY; }

        /// <summary>zobject.cpp:1985-2040 (called on the target): where the attacker should walk to.</summary>
        public bool NearestAttackLoc(int sx, int sy, out int ex, out int ey, int aaRadius, bool isRobot)
        {
            var pf = World.Path;
            ex = CenterX; ey = CenterY;
            if (pf.ShouldBeAbleToMoveTo(sx, sy, ex, ey, isRobot)) return true;
            ex = LocX + 8; ey = LocY + 8;
            if (ex != CenterX && ey != CenterY && pf.ShouldBeAbleToMoveTo(sx, sy, ex, ey, isRobot)) return true;
            foreach (var (ox, oy) in new[] { (LocX + 8, LocY + 8 - 32), (LocX + 8 + 48, LocY + 8), (LocX + 8 - 48, LocY + 8) })
            {
                ex = ox; ey = oy;
                if (ex != CenterX && ey != CenterY && pf.ShouldBeAbleToMoveTo(sx, sy, ex, ey, isRobot)) return true;
            }
            foreach (var (lx, ly) in ZPathFinder.Bresenham(CenterX >> 4, CenterY >> 4, sx >> 4, sy >> 4, pf.W, pf.H))
            {
                ex = (lx << 4) + 8; ey = (ly << 4) + 8;
                if (!Within(CenterX, CenterY, ex, ey, aaRadius)) break;
                if (pf.ShouldBeAbleToMoveTo(sx, sy, ex, ey, isRobot)) return true;
            }
            return false;
        }

        /// <summary>zobject.cpp:2481-2557</summary>
        void ProcessPickupWP(double dt, bool isNew)
        {
            var wp = Waypoints[0];
            var t = World.Get(wp.refId);
            if (!CanPickupGrenades() || t == null || t.Type != "grenades") { KillWP(); return; }
            if (t.UnderCursor(CenterX, CenterY))
            {
                KillWP();
                if (!IsMinion) { Grenades += t.Grenades; t.Grenades = 0; DeleteGrenadeBoxId = t.Id; World.Emit(ZEventType.GrenadesPicked, this, t); }
                return;
            }
            if (isNew) { directRetries = 0; SetTarget(wp.x, wp.y); StartPath(); AttemptStartRun(wp.x, wp.y); }
            if (CheckAttackTo(wp)) return;
            if (!cur.gotPfResponse) return;
            if (!ProcessMoveOrKillWP(dt)) return;
            if (!ReachedTarget()) return;
            if (!NextPathPoint() && !RetryDirect(t)) KillWP();
        }

        /// <summary>DV16: a human's direct enter / pickup order whose path ended next to the target (a squad mate or a parked unit
        /// in the last tile) walks on to the object's centre instead of silently ending (Zod needs the unit's centre inside the box).</summary>
        int directRetries;
        bool RetryDirect(ZObject t)
        {
            if (t == null || !HumanDirectOrder || directRetries >= 8) return false;
            directRetries++;
            SetTarget(t.CenterX, t.CenterY); StartPath();
            return true;
        }

        /// <summary>zobject.cpp:2584-2667</summary>
        void ProcessEnterWP(double dt, bool isNew)
        {
            var wp = Waypoints[0];
            if (isNew) { directRetries = 0; var (ex, ey) = ShuttleEnterSpot(wp); SetTarget(ex, ey); StartPath(); if (!MarchGrabBoostNow) CaptureRun(ex, ey); }   // DV54: running to the empty vehicle; DV118: into the shuttle = to its own back slot (Sim/ZWorld.ShuttleRamp.cs)
            var t = World.Get(wp.refId);
            if (t == null || !EvilMayEnter(t) || !(t.CanBeEntered() || t.CanTakePassengers(this))) { if (!EnterFallback(t, wp)) KillWP(); return; }   // apc_v1 DV15: or an own APC taking passengers; DV59: a player's order walks on to the spot (ZObject.BoardingRules.cs)
            if (!wp.playerGiven && t.AutoEnterLocked) { KillWP(); return; }                    // DV58: a cannon the player just ejected: no auto entry
            if (t.IsShuttle) { if (ShuttleEnterStep(t, dt)) return; }                       // DV118: the shuttle is boarded at its ramp foot, the ramp down (Sim/ZWorld.ShuttleRamp.cs)
            else if (t.UnderCursor(CenterX, CenterY)) { bool mb = MinionBoards(t) || Leader?.Runner == this && SquadErrand == t; KillWP(); if (!IsMinion || mb) EnteredTargetId = t.Id; return; }   // boarding_nb_v1 DV35: the first on it gets in
            if (FollowBoardTarget(t)) return;                                              // apc_v1 DV15: the APC drove on: aim at where it is now
            if (CheckAttackTo(wp)) return;
            if (!cur.gotPfResponse) return;
            if (!ProcessMoveOrKillWP(dt)) return;
            if (!ReachedTarget()) return;
            if (!NextPathPoint() && !RetryDirect(t)) KillWP();
        }

        /// <summary>zobject.cpp:2669-2694: straight line, no path-finding, tries to run.</summary>
        void ProcessDodgeWP(double dt, bool isNew)
        {
            var wp = Waypoints[0];
            if (isNew) { SetTarget(wp.x, wp.y); SetVelocity(); AttemptStartRun(); }
            if (CalmDodgeOver()) { World.DebugDecision?.Invoke(this, "Dodging", "Finished: native blast window closed"); KillWP(); return; }
            if (!ProcessMoveOrKillWP(dt)) { World.DebugDecision?.Invoke(this, "Dodging", "Movement blocked during dodge"); return; }
            if (!ReachedTarget()) return;
            FinishBehaviorDodge("Destination reached");
        }

        /// <summary>
        /// True while this unit runs a human player's direct order (enter, attack, grenade pickup, repair, fort entry). Deviation DV16.</summary>
        /// <summary>The minion that took over this dead leader's squad (RemoveObjectFromGroup), for the player's selection.</summary>

        public ZObject Successor;

        public bool HumanDirectOrder
        {
            get
            {
                if (!ZWorld.OrderPriorityDeviation || Waypoints.Count == 0 || !Waypoints[0].playerGiven || !World.IsHumanTeam(Owner)) return false;
                var m = Waypoints[0].mode;
                return m == WpMode.Enter || m == WpMode.Attack || m == WpMode.PickupGrenades || m == WpMode.UnitRepair || m == WpMode.CraneRepair || m == WpMode.EnterFort;
            }
        }

        /// <summary>A teammate's leader walks to enter `v` / pick up crate `v` on a direct player order: nobody else auto-grabs it (DV16).</summary>
        /// <summary>DV38: the player's last command for this unit was a player order (set by SendWaypoints on a human team): it holds
        /// where it was sent and never auto-grabs flags, vehicles or crates (it still engages enemies).</summary>
        public bool PlayerHold;

        /// <summary>DV38: another unit of this team (a leader) already has a waypoint on t (walking to capture / enter / pick it up).</summary>
        bool GrabClaimed(ZObject t)
        {
            foreach (var o in World.Objects)
            {
                if (o == this || o.Owner != Owner || o.IsMinion || o.Destroyed || o.Waypoints.Count == 0) continue;
                foreach (var w in o.Waypoints) if (w.refId == t.Id && (w.mode == WpMode.Move || w.mode == WpMode.Enter || w.mode == WpMode.PickupGrenades)) return true;
            }
            return false;
        }

        bool TeammateEntering(ZObject v)
        {
            foreach (var o in World.Objects)
                if (o != this && o.Owner == Owner && !o.IsMinion && o.IsRobot && !o.Destroyed && o.Waypoints.Count > 0 && (o.Waypoints[0].mode == WpMode.Enter || o.Waypoints[0].mode == WpMode.PickupGrenades) && o.Waypoints[0].refId == v.Id && o.HumanDirectOrder) return true;
            return false;
        }

        /// <summary>zobject.cpp:3657-3714 (called on the missile's target)</summary>
        public bool DodgeMissile(int tx, int ty, double timeTillExplode, ZThreatKind kind = ZThreatKind.Shell, int damage = 0, int attacker = -1, bool nearby = false, int radius = 0)
        {
            if (Behavior != null) return BehaviorDodge(tx, ty, timeTillExplode, kind, damage, attacker, nearby, radius);
            World.DebugDecision?.Invoke(this, "Dodging", FormattableString.Invariant(
                $"Native threat: {kind}; attacker={attacker}; impact=({tx},{ty}); eta_s={timeTillExplode:F3}; damage={damage}; radius={radius}; nearby={nearby}; order={PathMode}"));
            if (nearby) return DebugDodgeRefused("Native logic requires a direct threat");
            if (Stunned) return DebugDodgeRefused("Stunned");                                                 // electrobot_v1 DV45: stunned, before any rand() draw
            if (ElectroSteady) return DebugDodgeRefused("Electrobot stands firm");                                           // DV83: the Electrobot never steps aside for a shell (before any rand() draw; ZObject.ElectroSteady.cs)
            if (IsEvilZod) return DebugDodgeRefused("Evil Zod stands firm");                                               // DV161: nor does EvilZod (Sim/ZEvilZod.cs)
            if (BizonHoldsCourse) { BizonDodgesHeld++; return DebugDodgeRefused("Bizon holds course"); }                   // 1.5 DV180 / DV181: nor does the Bizon, before any rand() draw (Sim/ZBigTanks.cs)
            if (RamNoDodgeNow()) return DebugDodgeRefused("Ram committed");                                         // 1.5 DV182: nor does a ramming Mammoth, before any rand() draw (Sim/ZObject.MammothRam.cs)
            if (!CanOverwriteWP() || MoveSpeed <= 0 || RealMoveSpeed <= 0) return DebugDodgeRefused("Order protected or unit cannot move");
            if (HumanDirectOrder) return DebugDodgeRefused("Native direct order protected");
            if (ChargeNoDodgeNow()) return DebugDodgeRefused("Charge committed");                                      // DV121: a jeep driving at a robot to run him over does not step aside (Sim/ZObject.JeepCharge.cs)
            if (fortRush || FortRunOn) return DebugDodgeRefused("Fort transition");                                   // boarding_nb_v1 DV34: through the fort door, no sidestep; DV102: nor in the wide ring (ZObject.FortRun.cs)
            if (IsRobot && AttackObject != null) return DebugDodgeRefused("Robot engaged");
            if (Owner == Team.Neutral) return DebugDodgeRefused("Neutral unit");
            // A random step can restart the attack path on every shell before the first shot.
            if (Kind == ZKind.Vehicle && PathMode is WpMode.Attack or WpMode.Agro &&
                Waypoints[0].refId == attacker && AiWeaponWait <= ZConst.TICK &&
                World.Get(attacker) is { Kind: ZKind.Cannon } gun && World.HasModernBot(Owner) &&
                CanAttackObject(gun) && !WithinAttackRadius(gun) && !PathUnreachable(gun) && !HasOtherGunAttacker(gun))
                return DebugDodgeRefused("Keep the firing approach against the gun");
            if (CalmHoldsDodge(timeTillExplode)) return DebugDodgeRefused("Native stand-and-fire or dodge timing restriction");
            double dps = UnderFirePlanSpeed(DodgePlanSpeed);
            double dist = timeTillExplode > Stamina ? timeTillExplode * dps : timeTillExplode * dps * World.S.run_unit_speed;
            int mDist = (int)(dist * 2.0 / 4.0), fDist = (int)(dist * 4.0 / 4.0);
            if (mDist <= 0) mDist = 1;
            int moveDist = fDist + World.Rng.Next(mDist);
            int k = World.Rng.Next(1000); if (k == 0) k = 1000;                          // quirk 11.3 kept, minus the divide by zero
            double theta = (2 * 3.14159) * (1000.0 / k);                                // Zod's PI is 3.14159 (constants.h:46); vehicle_combat_v1 parity
            int nx = (int)(CenterX + (moveDist * Math.Cos(theta))), ny = (int)(CenterY + (moveDist * Math.Sin(theta)));   // int nx = center_x + (move_dist * cos(theta)): Zod truncates the SUM (zobject.cpp:3680-3681)
            if (HoverCrewed) HoverSidestep(tx, ty, Math.Max(4, moveDist), ref nx, ref ny);
            else if (ScoutSteer && !ScoutDodge(tx, ty, moveDist, ref nx, ref ny)) return DebugDodgeRefused("No safe steering path");
            if (Kind == ZKind.Vehicle && radius > 0 && !HoverCrewed && !ScoutSteer)
                foreach (var bot in World.Bots)
                    if (!bot.Ignored && bot.Team == Owner && bot.Difficulty == ZBotDifficulty.Zod)
                    {
                        bot.ModernController?.SeparateArmorDodge(this, attacker, tx, ty, radius, timeTillExplode, moveDist, ref nx, ref ny);
                        if (kind == ZThreatKind.Shell && PathMode == WpMode.Attack && Waypoints[0].refId == attacker &&
                            !HumanDirectOrder && AiWeaponWait <= 0 && World.Get(attacker) is ZObject peer &&
                            peer.Type == Type && peer.WithinAttackRadius(this) && RangeTo(peer) == peer.RangeTo(this) &&
                            WithinAttackRadius(peer) && CanAttackObject(peer) &&
                            bot.ModernController?.KeepPeerApproach(this, peer, nx, ny, tx, ty) == true)
                            return DebugDodgeRefused("Keep the first shot in range against the pursuing tank");
                        break;
                    }
            World.DebugDecision?.Invoke(this, "Dodging", FormattableString.Invariant(
                $"Native {(BehaviorDodging ? "replanned" : "started")}: goal=({nx},{ny}); plan_speed={dps:F2}; travel_px={moveDist}; stamina={Stamina:F3}; premium_driver={PremiumDriven}"));
            if (Waypoints.Count > 0 && Waypoints[0].mode == WpMode.Dodge) { var w = Waypoints[0]; w.x = nx; w.y = ny; Waypoints[0] = w; }
            else Waypoints.Insert(0, new ZWaypoint { mode = WpMode.Dodge, refId = -1, x = nx, y = ny });
            return true;
        }

        // A second attacker can use the opening while the targeted vehicle dodges.
        internal bool HasOtherGunAttacker(ZObject gun)
        {
            foreach (var ally in World.UnitObjects)
                if (ally != this && ally.Owner == Owner && !ally.Destroyed && !ally.Stunned &&
                    (ally.AttackObject == gun || ally.PathMode is WpMode.Attack or WpMode.Agro &&
                        ally.Waypoints[0].refId == gun.Id) && ally.CanAttackObject(gun) &&
                    ZAiGeometry.Distance(ally, gun) <= ally.RangeTo(gun) + ZAiOrders.SynchronizedAttackSeconds * ally.AiTravelSpeed)
                    return true;
            return false;
        }

        // ------------------------------------------------------------------ engagement
        public bool WithinAttackRadius(ZObject o) =>
            o != null && !World.HiddenFromOrders(Owner, o) && InWeaponReach(o, AttackRadius) &&
            (o.IsDestroyableImpass || o.ShuttleAirborne || !World.EngageBarrierBetween(CenterX, CenterY, o.CenterX, o.CenterY)) && HasLineOfSight(o);   // DV23: direct fire needs a line; DV118: no ground tile stops a shot at the flying shuttle
        public bool WithinAgroRadius(ZObject o) =>
            o != null && !World.HiddenFromOrders(Owner, o) && Within(CenterX, CenterY, o.CenterX, o.CenterY, AgroReachTo(o)) &&
            (o.IsDestroyableImpass || o.ShuttleAirborne || !World.EngageBarrierBetween(CenterX, CenterY, o.CenterX, o.CenterY)) && CanSee(o);

        public void Engage(ZObject t)
        {
            if (t == null || World.HiddenFromOrders(Owner, t)) { Disengage(); return; }
            if (AttackObject != t)
            {
                AttackObject = t;
                if (t.CanSnipe) SignalLidShouldOpen();
            }
        }

        public bool Disengage()
        {
            if (AttackObject == null) return false;
            if (AttackObject.IsUnit && World != null)
            {
                LastUnitAttackId = AttackObject.Id;
                LastUnitAttackAt = World.Time;
            }
            AttackObject = null; SignalLidShouldClose();
            return true;
        }

        void SignalLidShouldOpen()
        {
            if (!HasLid || LidRollShut(World.Rng.Next(5))) return;
            if (HatchShutSpot(World.Time, true))
            {
                if (ZWorld.HatchesHeld < int.MaxValue) ZWorld.HatchesHeld++;
                return;
            }
            LidOpen = true;
        }
        void SignalLidShouldClose()
        {
            if (!HasLid) return;
            if (LidOpen && !doCloseLid) { doCloseLid = true; nextCloseLidTime = World.Time + 0.1 * World.Rng.Next(15); }
        }
        void ResetServerOutputs()
        {
            BehaviorStepDx = BehaviorStepDy = 0;
            if (!IsMoving || PathHeld) CripplingActualSpeed = 0;
            BehaviorMotionPhase = "Idle";
            UpdatedWaypoints = UpdatedVelocity = UpdatedAttackObjectHealth = UpdatedAttackObjectDriverHealth = false;
            EnteredTargetId = DeleteGrenadeBoxId = DestroyFortId = EnteredRepairId = -1;
        }

        void ProcessServerLid(double time) { if (doCloseLid && time >= nextCloseLidTime) { doCloseLid = false; LidOpen = false; } }

        /// <summary>zobject.cpp:1603-1853, every 0.5 s</summary>
        void CheckPassiveEngage(double time, bool engageOnly = false) { if (time < nextPassiveCheck) return; int rp = ZRuleProf.Enter(ZRuleProf.Targets); CheckPassiveEngageCore(time, engageOnly); ZRuleProf.Exit(rp); }   // b109: rule tick timer per part, log only (Sim/ZRuleProf.cs)
        void CheckPassiveEngageCore(double time, bool engageOnly)                      // electrobot_v1 DV45: engageOnly = stunned (no new waypoint)
        {
            if (time < nextPassiveCheck) return;
            nextPassiveCheck = time + 0.5;
            GrabWatch(time);                                                                   // DV84: an own auto-capture that failed or stalls is given up and remembered (ZObject.GrabCertain.cs)
            AutoFlagDrop(time);                                                                // DV130: a flag run of its own ends while the squad is under fire (a player's robot; Sim/ZObject.NoAutoFlag.cs)
            if (World.GameOver && ZWorld.EndFreezeDeviation) return;                           // endgame_ui_v1 (DV10): no enemy left; idle robots no longer walk off to vehicles, flags, crates
            if (!CanAttack() || Owner == Team.Neutral || !IsUnit) return;
            // Passive attacks can continue during a ride and at the destination.
            // No automatic counter-charge back up a route the player just completed.
            if (IsGeneralBike && (Waypoints.Count == 0
                ? PlayerHold && World.IsHumanTeam(Owner)
                : BikeRideThrough(Waypoints[0]))) engageOnly = true;
            // Once either giant is in the last stretch, a passive reply to a
            // more distant tower must not insert a turn ahead of the ram.
            if (ZWorld.BigTankRamFirstDeviation && RamFirstUnit() &&
                (RamApproachOrder(0, RamCommitGap) || RamFirstPassive(engageOnly, true))) return;
            if (FortGunAnswer(engageOnly)) return;                                             // 1.5 DV204 (kit fort_gun_target_r3): an enemy fort tower gun shooting at this unit (or its side, this unit in its reach) comes first: an attack on it in front of a move / chase (Sim/ZObject.FortGunAnswer.cs)
            if (IsRobot && IsMoving && !LayerShuffle) { if (!FiresOnMove) return; engageOnly = true; }   // bundle_bugs_ai_combat (13): OpenZ's pathing shuffles are not orders; DV57: a walking light robot engages in range (no new waypoint)
            if (RamFirstPassive(engageOnly)) return;   // 1.5 DV189 (kit ram_first): Sim/ZObject.RamFirst.cs: an idle big tank takes the nearest RAM-FIRST target first and drives in
            if (AttackObject != null && !HeavyRockYields()) { if (!WithinAttackRadius(AttackObject)) Disengage(); else if (PrefersExposed) SwitchToExposed(); return; }   // combat_nb_v1 DV27
            // Save a classic salvo for the player's target when closing the last reload's worth of distance.
            if (UsesClassicMissileLauncher && IsMoving && HumanDirectOrder && PathMode == WpMode.Attack &&
                World.Get(Waypoints[0].refId) is ZObject priority && CanAttackObject(priority) &&
                !World.HiddenFromOrders(Owner, priority) && !PathUnreachable(priority) &&
                InWeaponReach(priority, AttackRadius + (int)(MoveSpeed * AttackSpeed)) &&
                (priority.CenterX - CenterX) * Dx + (priority.CenterY - CenterY) * Dy > 0) return;
            // Keep defending while the squad checks the route or a sniper is boarding.
            if (World.GhillieEnabled && (Leader ?? this).SalvageTarget != null) engageOnly = true;
            List<ZObject> agro = null, enter = null, flags = null, crates = null;
            ZObject inRange = null;                                                     // combat_nb_v1 DV27: first enemy in range (an exposed driver goes first)
            bool idle = Waypoints.Count == 0 && Kind != ZKind.Cannon && !engageOnly && !HoldPosition &&
                !(Leader ?? this).AiWaitingForFormationVolley && !CrocWary;   // electrobot_v1 DV45: a stunned unit adds no agro / enter waypoint; DV68: hold position
            // On a human team a flag / vehicle / crate another unit
            // is already heading for is not auto-grabbed, and a unit the player ordered last stays where it was sent (it still fights)
            bool human = ZWorld.GrabPolicyDeviation && World.IsHumanTeam(Owner);
            bool grabOne = human, grabHold = human && PlayerHold;
            bool startHold = World.CalmStart(Owner);                                           // DV69 calm start: nothing self-started in the first 20 s (human teams)
            foreach (var o in World.NearUnits(CenterX, CenterY, NbPassiveReach(idle && !startHold), World.Objects))   // 1.4 speed-up 5 (Sim/ZWorld.NeighbourGrid.cs): only the units in range, agro or grab reach, same order
            {
                if (!o.IsUnit || o.Destroyed || o.KillAt >= 0) continue;
                if (o.Owner != Team.Neutral && o.Owner != Owner && CanAttackObject(o))
                {
                    if (WithinAttackRadius(o)) { if (!PrefersExposed || o.CanBeSniped()) { Engage(o); return; } inRange ??= o; }   // combat_nb_v1 DV27
                    if (idle && !startHold && WithinAgroRadius(o) && !PathUnreachable(o) && CanAutomaticallyApproachTowerGun(o) &&
                        (!ZAi2026.IsRobotAgainstTank(this, o) || !World.HasModernBot(Owner)) && !DeferredApproach(WpMode.Agro, o))
                        (agro ??= new List<ZObject>()).Add(o);   // DV69: no chase in the calm start
                }
                if (idle && !startHold && !IsMinion && agro == null && IsRobot && !NoAutoEnter && (!grabHold || CloseGrab(o)) && o.CanBeEntered() && Within(CenterX, CenterY, o.CenterX, o.CenterY, World.S.auto_grab_vehicle_distance) && !(grabOne && GrabClaimed(o))
                    && !(o.Kind == ZKind.Vehicle && o.Type == "apc") && !(JustLeftCannon && o.Kind == ZKind.Cannon) && !o.AutoEnterLocked && !CrocSwampWay(o) && !PathUnreachable(o) && !TeammateEntering(o) && CanSee(o)
                    && !(grabOne && CloserGrabber(o, true)) && World.AllowsPassiveBotBoarding(Owner, o))                                   // DV55: held units take VERY close vehicles; the closest unit goes
                    (enter ??= new List<ZObject>()).Add(o);
            }
            if (inRange != null) { Engage(inRange); return; }                          // combat_nb_v1 DV27: no exposed driver in range: Zod's first pick
            if (agro != null && SniperInPosition(time)) return;                       // DV120: a sniper squad that just fired keeps its position: no creep after each kill (ZObject.SniperSteady.cs)
            if (engageOnly) return;                                                    // electrobot_v1 DV45: stunned: engage only
            if (!IsMinion && agro == null && Waypoints.Count == 0 && !HoldPosition && !CrocWary)       // DV68: a unit holding position takes no flag / crate by itself
            {
                if (CanMove && !startHold) foreach (var f in World.Flags)
                        if (!World.AreAllied(Owner, f.Owner) && (!grabHold || CloseGrabFlag(f)) && Within(CenterX, CenterY, f.CenterX, f.CenterY, World.S.auto_grab_flag_distance) && !(grabOne && GrabClaimed(f)) && !CrocSwampWay(f) && !PathUnreachable(f) && CanSee(f)
                            && !(grabOne && CloserGrabber(f, false)) && !DeferredApproach(WpMode.Move, f))
                            (flags ??= new List<ZObject>()).Add(f);
                if (!grabHold && !startHold && CanPickupGrenades() && !World.UsesMissionGrenadeStops(Owner)) foreach (var g in World.GrenadeCratesOr(World.Objects))
                        if (g.Type == "grenades" && !g.Destroyed && g.KillAt < 0 && Within(CenterX, CenterY, g.CenterX, g.CenterY, World.S.auto_grab_vehicle_distance) && !(grabOne && GrabClaimed(g)) && !CrocSwampWay(g) && !PathUnreachable(g) && !TeammateEntering(g) && CanSee(g)) (crates ??= new List<ZObject>()).Add(g);
            }
            if (agro != null)
            {
                var c = Closest(agro);
                Waypoints.Add(new ZWaypoint { mode = ChaseMode(c), refId = c.Id, x = c.CenterX, y = c.CenterY });   // DV153: a fort tower gun out of reach: an ATTACK to a spot with a clear shot (Sim/ZObject.TowerAnswer.cs); else Zod's AGRO
                return;
            }
            if (flags != null && AutoFlagHeld()) flags = null;                                 // DV130: a player's robot under fire takes no flag by itself (Sim/ZObject.NoAutoFlag.cs)
            bool e = enter != null, f2 = flags != null, g2 = crates != null;
            bool doE = false, doF = false, doG = false;
            if (e && f2 && g2) { int r = World.Rng.Next(3); doE = r == 0; doF = r == 1; doG = r == 2; }
            else if (e && f2) { if (World.Rng.Next(2) != 0) doE = true; else doF = true; }
            else if (e && g2) { if (World.Rng.Next(2) != 0) doE = true; else doG = true; }
            else if (f2 && g2) { if (World.Rng.Next(2) != 0) doF = true; else doG = true; }
            else if (e) doE = true; else if (f2) doF = true; else if (g2) doG = true;
            var list = doE ? enter : doF ? flags : doG ? crates : null;
            if (list == null || list.Count == 0) return;
            var ch = Closest(list);
            Waypoints.Add(new ZWaypoint { mode = doE ? WpMode.Enter : doG ? WpMode.PickupGrenades : WpMode.Move, refId = ch.Id, x = ch.CenterX, y = ch.CenterY, attackTo = true });
            if (grabOne) GrabNote(ch);                                                 // DV84: its own try is watched from now on (human teams)
            CloneMinionWayPoints();
        }

        /// <summary>
        /// Zod only picks a crate up in PICKUP_GRENADES_WP (zobject.cpp:2481-2557, ordered or idle auto-grab);
        /// here a moving squad leader without grenades also takes a crate it walks across. Same pickup as the waypoint.</summary>
        void CheckWalkOverCrate()
        {
            if (!World.WalkOverGrenadePickup || !IsRobot || IsMinion || !IsMoving || !CanPickupGrenades() || DeleteGrenadeBoxId >= 0) return;
            if (Owner == Team.Neutral) return;
            foreach (var t in World.GrenadeCratesOr(World.Objects))   // 1.4 speed-up 5 (Sim/ZWorld.NeighbourGrid.cs): only the crates, same order
            {
                if (t.Type != "grenades" || t.Destroyed || t.KillAt >= 0 || t.Grenades <= 0) continue;
                if (!t.UnderCursor(CenterX, CenterY)) continue;
                Grenades += t.Grenades; t.Grenades = 0; DeleteGrenadeBoxId = t.Id; World.Emit(ZEventType.GrenadesPicked, this, t);
                return;
            }
        }

        ZObject Closest(List<ZObject> l)
        {
            ZObject best = l[0]; double bd = DistanceFrom(best);
            for (int i = 1; i < l.Count; i++) { double d = DistanceFrom(l[i]); if (d < bd) { bd = d; best = l[i]; } }
            return best;
        }
        double DistanceFrom(ZObject o) => Dist(CenterX, CenterY, o.CenterX, o.CenterY);

        // Incoming fire and a newly accepted move have separate lifetimes on the simulation clock.
        const int EnemyFireMemoryTicks = 75, MoveBoostTicks = 120;
        long enemyFireUntil1996 = -1, moveBoostUntil1996 = -1;

        internal void NoteEnemyFire1996()
        {
            if (World.TickIndex > enemyFireUntil1996) moveBoostUntil1996 = -1;
            enemyFireUntil1996 = World.TickIndex + EnemyFireMemoryTicks;
        }

        internal void ApplyMoveOrder1996(bool move)
        {
            moveBoostUntil1996 = move && World.TickIndex <= enemyFireUntil1996
                ? World.TickIndex + MoveBoostTicks : -1;
        }

        internal void ClearMoveSpeed1996()
        {
            enemyFireUntil1996 = moveBoostUntil1996 = -1;
        }

        bool MoveBoost1996 => World.MoveSpeed1996 && World.TickIndex <= moveBoostUntil1996 &&
            World.TickIndex <= enemyFireUntil1996 && Waypoints.Count > 0 && Waypoints[0].IsMoveBoostOrder1996;

        internal double AiMoveBoostWindow1996(bool startMove = false)
        {
            if (!World.MoveSpeed1996 || !startMove && !MoveBoost1996) return 0;
            long end = startMove ? World.TickIndex + MoveBoostTicks : moveBoostUntil1996;
            return Math.Max(0, Math.Min(end, enemyFireUntil1996) - World.TickIndex) * ZConst.TICK;
        }

        // ------------------------------------------------------------------ firing
        /// <summary>zobject.cpp:2102-2213</summary>
        void ProcessAttackDamage(double time, bool playerGiven)
        {
            if (BehaviorHoldFire()) return;
            HeavyPairStep(time);                                                                      // vehicles_nb_v1 DV30: the heavy's second barrel (ZObject.VehiclesNb.cs)
            var t = AttackObject;
            if (t == null || Damage == 0) return;
            if (FortTargetDistance(t, out double fortDistance) && fortDistance > HighRangeFlat(AttackRadius, t)) { Disengage(); return; }
            if (KnockHold(time)) return;
            if (ChargeToughWait(time)) return;                                                       // DV121: a Tough a jeep drives at fires at it as it closes in (Sim/ZObject.JeepCharge.cs)
            if (ToughPrepareHold(time)) return;                                                      // weapons_v2 DV11: Tough prepare (0.1 + 0.7 s, ZObject.ToughPrepare.cs)
            if (ApcDriverPopHold(time)) return;                                                      // DV87: the APC's lone driver comes up through the roof hatch first (ZObject.DriverFire.cs)
            if (IsElectroWeapon) { ElectroFire(time, playerGiven); return; }                          // electrobot_v1 DV45: windup, bolt, stun, recharge (ZObject.Electro.cs)
            if (IsEvilZod || IsGeneralBike) { EvilFire(time); return; }                                                // DV161: his shot: no roll, the damage by range (Sim/ZEvilZod.cs)
            if (Type == ZFlameTank.Type) { FlameTankFire(time, t); return; }
            if (time < nextDamageTime) return;
            if (WalkShotOutOfRange(t)) { Disengage(); return; }                        // DV57: a walker's target left its range (no cooldown used)
            if (DodgeRadar && CanAttackObject(t) && LosHoldShot(t)) return;             // A blocked shot leaves the gun ready for the next opening.
            nextDamageTime = time + AttackSpeed;
            if (!CanAttackObject(t)) { Disengage(); return; }
            if (LosHoldShot(t)) return;                                                 // DV23: never a direct shot into a wall
            FortTurretRofReload(time);                                                      // DV177: a missile cannon on a fort's tower waits its reload twice after a shot that leaves (Sim/ZObject.FortTurretRof.cs); any other unit: returns at once
            CalmShot(time);                                                             // b49: the squad has fired (ZObject.Calm.cs)
            behaviorShots++;
            bool nades = Grenades > 0 || (Leader != null && Leader.Grenades > 0);
            if (nades && ZWorld.GrenadeRuleDeviation && GrenadeRuleType != "grunt" && t.Kind == ZKind.Robot) nades = false;   // DV40: only grunts throw grenades at robots (KH: Alan throws by the sniper's rule, Sim/ZHeroSquad.Kh.cs)
            bool walking = WalkingShot;                                                 // DV57: fired while walking: the gun only, lower accuracy
            if (walking || GhillieHidden) nades = false;
            if (DamageIsMissile || nades)
            {
                if (!EstimateMissileTarget(t, MissileSpeed, out int tx, out int ty)) { tx = t.CenterX; ty = t.CenterY; }
                if (t.ReachToWalls) WallAim(t, out tx, out ty);                          // combat_nb_v1 DV26: the nearest wall section
                if (!nades && UsesClassicMissileLauncher)
                {
                    FireClassicMissileSalvo(t, tx, ty, time, playerGiven);
                    return;
                }
                var m = new ZMissile { team = Owner, attackerId = Id, targetId = t.Id, playerGiven = playerGiven, onlyId = HeavyRockShell(t) };
                if (nades)
                {
                    tx += World.Rng.Next(48) - 24; ty += World.Rng.Next(48) - 24;
                    m.damage = World.ThrownGrenadeDamage; m.radius = World.ThrownGrenadeRadius;   // DV104: Zod's grenade_damage x MAX_UNIT_HEALTH and grenade_damage_radius; with the rule on radius x 1.2, a direct hit x 1.15 (ZWorld.GrenadeBoost.cs)
                    HeroGrenade(m);                                                             // DV112 (item 257): a hero's thrown grenade x 1.20, direct and area hit (Sim/ZHeroSquad.Kh4.cs)
                    m.x = tx; m.y = ty; m.CalcExplodeTime(CenterX, CenterY, World.S.grenade_missile_speed, time);
                    if (Grenades > 0) Grenades--; else Leader.Grenades--;
                    nextDamageTime = time + World.S.grenade_attack_speed;
                    m.grenade = true;
                }
                else
                {
                    if (World.UsesHowitzerSpread(Type)) World.ScatterHowitzerShot(ref tx, ref ty);
                    else
                    {
                        int scatter = World.ShellScatter(Type);
                        tx += BehaviorScatter(AimScatter(World.Rng.Next(scatter * 2) - scatter));
                        ty += BehaviorScatter(AimScatter(World.Rng.Next(scatter * 2) - scatter));
                    }
                    ChargeRocketAim(t, ref tx, ref ty);                                                  // DV121: a Tough's rocket at a vehicle that drives at him aims true (Sim/ZObject.JeepCharge.cs)
                    HeavyRockAim(t, ref tx, ref ty);                                                     // DV164: at the rock's drawn foot (Sim/ZObject.HeavyRock.cs)
                    ShellOverCover(t, ref tx, ref ty); ShuttleKickAimPast(t, m, ref tx, ref ty);   // DV129: at a flipping shuttle some are aimed past its hull (Sim/ZWorld.ShuttleKick.cs)                                  // DV122: a flat shell at a kneeling / lying sniper may skim over him (Sim/ZObject.ProneTarget.cs)
                    m.damage = HeavyPairFirst(time, t, playerGiven, tx, ty); m.radius = DamageRadius;   // vehicles_nb_v1 DV30: Zod = Damage; the heavy's first barrel = half
                    m.x = tx; m.y = ty; m.CalcExplodeTime(CenterX, CenterY, MissileSpeed, time);
                }
                World.AddMissile(m);
                World.Emit(ZEventType.MissileFired, this, t, tx, ty, (float)(m.explodeTime - time), m.radius, m.grenade);
                LastCoverShot = t.IsDestroyableImpass ? t : null;
                if (!m.grenade) HandGunRocketFired(time, tx, ty);                                       // DV146: a rocket left: the mech's hand gun may fire while they reload (ZObject.MechHandGun.cs)
                World.AlertBehaviorThreat(t, m, nades ? ZThreatKind.Grenade : BehaviorRocketWeapon ? ZThreatKind.Rocket : ZThreatKind.Shell);
            }
            else
            {
                if (GhillieHidden)
                {
                    (Leader ?? this).GhillieFired = t;
                    if (GhillieVehicle(t)) AmbushedVehicle = t;
                }
                bool followUp = IsAmbushFollowUp(t);
                bool crewAllowed = !followUp || TakeFollowUp();
                bool miss = CoverMiss(t, World.Rng.Roll(), HitChance() * BehaviorAccuracy * (walking ? ZWorld.WalkHitFactor : 1.0));
                if (t.Kind == ZKind.MapItem && World.IceLive) World.IceFordBurnShot(this, t);
                if (IsRobot && Type == "pyro") GroundFireShot(t);                          // DV117: the shot lights the ground at its target, hit or miss (Sim/ZWorld.GroundFire.cs)
                if (walking) NoteWalkShot(!miss);
                if (miss) { World.Emit(ZEventType.Hitscan, this, t, t.CenterX, t.CenterY, 0, 0, false); return; }   // miss (veterancy_v1 DV12: HitChance = Zod's damage_chance, veterans x1.10)
                bool ambush = GhillieHidden && GhillieVehicle(t);
                bool snipe = crewAllowed && CanSnipe && (ambush || t.CanBeSniped()) && World.Rng.Roll() <= (ambush ? GhillieChance(t) : SnipeChanceAt(t) * (followUp ? .5 : 1)) && !World.SnipeHeld(t);   // combat_nb_v1 DV27: x2 from behind (Zod: SnipeChance); DV82: never on a bridge or in a door lane (the roll is drawn all the same, the hit goes to the hull; ZWorld.SnipeSafe.cs)
                if (snipe)
                {
                    t.DamageDriverHealth(ambush ? GhillieDamage(t) : World.DriverHitDamage(this, t) / (followUp ? 2 : 1), Id);
                    UpdatedAttackObjectDriverHealth = true;
                    if (followUp && t.CanBeEntered())
                    {
                        var squad = Leader ?? this;
                        squad.SalvageTarget = t;
                        squad.NextGrabCheck = time;
                    }
                }
                else { t.DamageHealth(HeadshotHit(t, DirectHitDamage(t)), Id); t.LastEnemyHit = time; UpdatedAttackObjectHealth = true; }   // DV78 rifle pair (ZObject.RiflePair.cs), else combat_nb_v1: DV29 chip (off: Zod's Damage), NB31; DV116: a sniper's headshot on a robot (ZObject.Headshot.cs)
                if (IsRobot && Type == "pyro") t.LastFireHit = time;
                World.Emit(ZEventType.Hitscan, this, t, t.CenterX, t.CenterY, 0, 0, true, snipe);
            }
        }

        /// <summary>zobject.cpp:1855-1983 intercept of a moving target (straight missile at missile_speed from the centre).</summary>
        bool EstimateMissileTarget(ZObject target, int missileSpeed, out int tx, out int ty)
        {
            tx = ty = 0;
            if (missileSpeed <= 0) return false;
            if (ExperimentalDodging && target.Kind == ZKind.Vehicle && Behavior[ZBehaviorKey.ExperimentalAimPrediction] > 0)
                return TryExperimentalAim(target, missileSpeed, out tx, out ty);
            if (IsZ(target.Dx) && IsZ(target.Dy)) return false;
            double dx = target.Dx, dy = target.Dy, xo = target.CenterX, yo = target.CenterY, x2o = CenterX, y2o = CenterY;
            double Cu = yo - y2o, Cd = xo - x2o, ms = missileSpeed;
            double a = Cu * Cu + Cd * Cd;
            double b = (2 * Cu * Cd * dy) - (2 * Cu * Cu * dx);
            double c = (Cd * Cd * dy * dy) - (2 * Cu * Cd * dx) + (Cu * Cu * dx * dx) - (Cd * Cd * ms * ms);
            double d = b * b - 4 * a * c;
            if (d <= 0.00001 || IsZ(a)) return false;
            double dx2 = (-b - Math.Sqrt(d)) / (2 * a);
            double g = ms * ms - dx2 * dx2;
            if (g <= 0.00001) { dx2 = (-b + Math.Sqrt(d)) / (2 * a); g = ms * ms - dx2 * dx2; if (g <= 0.00001) return false; }
            double dy2 = Math.Sqrt(g), t, dd;
            if (!IsZ(dd = dx - dx2)) t = -Cd / dd; else if (!IsZ(dd = dy - dy2)) t = -Cu / dd; else return false;
            if (t < 0)
            {
                dx2 = (-b + Math.Sqrt(d)) / (2 * a); g = ms * ms - dx2 * dx2; if (g <= 0.00001) return false;
                dy2 = Math.Sqrt(g);
                if (!IsZ(dd = dx - dx2)) t = -Cd / dd; else if (!IsZ(dd = dy - dy2)) t = -Cu / dd; else return false;
                if (t < 0) return false;
            }
            tx = (int)(dx * t + xo); ty = (int)(dy * t + yo);
            return true;
        }

        // ------------------------------------------------------------------ damage
        /// <summary>zobject.cpp:309-381</summary>
        public void SetHealth(int h, int attackerId = -1) => SetHealth(h, attackerId, null);

        void SetHealth(int h, int attackerId, Team? attackerTeam)
        {
            World.UnitTesting?.HealthChange(this, ref h, attackerId);
            bool was = Destroyed;
            int previous = Health;
            Health = Math.Max(0, Math.Min(MaxHealth, h));
            if (Health < previous && (World.MoveSpeed1996 || UnderFireUnit || IsUnit || IsFort))
            {
                var source = World.GetAny(attackerId);
                var attacker = attackerTeam ?? source?.Owner ?? Team.Neutral;
                if (IsUnit || IsFort) World.AdaptiveMusic.Contact(World, source, attackerId, attacker, this, damage: true);
                if (IsUnit && attacker != Team.Neutral && !World.AreAllied(Owner, attacker))
                {
                    LastEnemyDamageSource = attackerId;
                    LastEnemyDamageAt = World.Time;
                }
                if (World.MoveSpeed1996) World.NoteEnemyFire1996(this, attacker);
                else if (UnderFireUnit) UnderFireDamage(attacker);
            }
            if (previous != Health)
                World.DebugDecision?.Invoke(this, "Health", $"{previous} -> {Health}, attacker {attackerId}");
            if (was && !Destroyed) World.OnRevive(this);
            else if (!was && Destroyed) World.OnKilled(this);
        }
        public int DamageHealth(int amount, int attackerId = -1) => DamageHealth(amount, attackerId, null);

        internal int DamageHealth(int amount, int attackerId, Team? attackerTeam)
        {
            if (Health <= 0) return Health;
            int before = Health;
            SetHealth(Health - amount, attackerId, attackerTeam);
            CripplingHit(before - Health, attackerId);
            if (Kind == ZKind.Building) RecalcBuildTime();                                                 // every hit (:361-381)
            return Health;
        }
        public int DamageDriverHealth(int amount, int attackerId = -1)
        {
            if (World.UnitTesting != null && World.UnitTesting.DriverDamage(this, amount, attackerId)) return 1;
            if (Drivers.Count == 0 || Drivers[0] <= 0) return 0;
            if (amount > 0)
            {
                var source = World.GetAny(attackerId);
                if (source != null) World.AdaptiveMusic.Contact(World, source, attackerId, source.Owner, this, damage: true);
            }
            Drivers[0] -= amount;
            if (Drivers[0] <= 0) { SnipedFrom = Owner; Drivers.Clear(); ResetDamageInfo(); Owner = Team.Neutral; UnmannedStop(false, true); }   // DV79 unmanned stop: it stops in this very step; its target stays for this tick's server pass, which books what it hit itself and then drops it (ZObject.Unmanned.cs; Zod: at the server level, zobject.cpp:354-355)
            return 1;
        }

        // ------------------------------------------------------------------ speed factors, running
        public bool ShowDamaged => Kind == ZKind.Vehicle && MaxHealth > 0 &&
            ((long)Health * 5 < (long)MaxHealth * 2 ||
                ZWorld.DamagedAt40Deviation && (long)Health * 5 == (long)MaxHealth * 2);
        public bool ShowPartiallyDamaged { get { if (Kind != ZKind.Vehicle || MaxHealth <= 0) return false; double p = (double)Health / MaxHealth; return p > 0.4 && p < 0.7; } }
        double DamagedSpeed() => ShowPartiallyDamaged ? World.S.partially_damaged_unit_speed : ShowDamaged ? World.S.damaged_unit_speed : 1.0;

        double RunSpeed()
        {
            double behaviorRun = BehaviorRunSpeed();
            if (behaviorRun >= 0) return behaviorRun;
            if (IsEvilZod) return ZEvilZod.WalkFactor;                                                 // DV161: he never runs, door, step aside and crocodile included: his walk is his walk (Sim/ZEvilZod.cs)
            if (fortRush) return World.S.run_unit_speed;                              // boarding_nb_v1 DV34: running speed through the fort door
            if (ZPathing.Yielding(this)) return World.S.run_unit_speed;               // vehicles first: stepping aside for a vehicle of its team at Zod's running speed, stamina untouched (ZYield.cs)
            if (CrocHurry(out double crocSpeed)) return crocSpeed;                    // level 16: wading near a hunting crocodile, 1.3 times as fast, stamina untouched (ZWorld.Crocodiles.cs)
            if (RamHurry(out double ramSpeed)) return ramSpeed;                       // 1.5 DV182: a Mammoth ramming an enemy vehicle, x1.35 (Sim/ZObject.MammothRam.cs)
            if (ChargeHurry(out double chargeSpeed)) return chargeSpeed;              // DV121: a jeep driving at a robot to run him over, x1.15 (Sim/ZObject.JeepCharge.cs)
            if (MTankHurry(out double mh)) return Math.Max(mh, IsRunning && !ShowDamaged ? World.S.run_unit_speed : 1.0);   // DV150: a medium tank fighting under fire x1.10, x1.15 against a longer range (Sim/ZObject.MTankHurry.cs); Zod's run still wins
            if (Leader != null) return (Leader.IsRunning || (IsRunning && Leader.Stunned && PathMode == WpMode.Move) ||
                (IsRunning && PathMode == WpMode.Attack && HumanDirectOrder && !Waypoints[0].aiPlanned &&
                ZWorld.ApproachDeviation && World.Pathing?.Enabled == true)) && !ShowDamaged ? World.S.run_unit_speed : 1.0;
            return IsRunning && !ShowDamaged ? World.S.run_unit_speed : 1.0;
        }

        void ProcessRunStamina(double dt)
        {
            if (BehaviorStamina(dt)) return;
            if (IsRunning) { Stamina -= dt; if (Stamina < 0) { Stamina = 0; IsRunning = false; } }
            else { Stamina += dt * World.S.run_recharge_rate; if (Stamina > MaxStamina) Stamina = MaxStamina; }
        }

        public void AttemptStartRun(int x, int y)
        {
            if (!Within(CenterX, CenterY, x, y, (int)(MoveSpeed * Stamina))) return;   // CanReachTargetRunning; parity P9: points_within_distance takes an int (common.cpp:156, zobject.cpp:2058-2065)
            AttemptStartRun();
        }
        public void AttemptStartRun()
        {
            if (BehaviorStartRun()) return;
            if (IsRunning) return;
            if (World.Rng.Next(5) == 0) { if (BehaviorDodging) DebugDodgeBoost("Native chance rejected"); return; }
            if (Stamina < 0.3) { if (BehaviorDodging) DebugDodgeBoost("Native stamina below minimum"); return; }
            IsRunning = true;
            if (BehaviorDodging) DebugDodgeBoost("Native sprint started");
        }

        static double Dist(int ax, int ay, int bx, int by) => Math.Sqrt((double)(ax - bx) * (ax - bx) + (double)(ay - by) * (ay - by));
        internal static bool Within(int ax, int ay, int bx, int by, double d) => Dist(ax, ay, bx, by) <= d;   // points_within_distance

        // ------------------------------------------------------------------ squads
        public void CloneMinionWayPoints(bool command = false)
        {
            if (!command && (SquadReturning || SquadErrand != null)) return;
            foreach (var m in Minions)
            {
                if (m == null) continue;
                if (!command && (m.SquadReturning || m.SquadErrand != null)) continue;
                m.Waypoints.Clear(); m.Waypoints.AddRange(Waypoints);
                if (command) m.AfterSquadCommand();
                m.SetVelocity();
                m.JustLeftCannon = JustLeftCannon;
            }
        }

        /// <summary>ZObject::RemoveObject (zobject.cpp:4051-4068): forget a deleted object.</summary>
        internal void ForgetObject(ZObject o)
        {
            if (AttackObject == o) Disengage();
        }

        public override string ToString() => $"{Type}#{Id} {Owner} @({CenterX},{CenterY})";
    }

    /// <summary>damage_missile (zdamagemissile.h): only a timer and a point; it never collides on the way.</summary>
    public sealed class ZMissile
    {
        internal bool blastAtFortBase;
        internal double towerBlastX, towerBlastY;
        internal int towerBlastHeight;
        internal int fortRange = -1, fortRangeX, fortRangeY, fortRangeLevel;
        public int x, y, damage, radius, attackerId = -1, targetId = -1;
        public Team team;
        public bool playerGiven, grenade, debris;
        public bool driver;                         // DV87: the rocket of a Tough who drives a tank, fired from its hatch (ZObject.DriverFire.cs); the view draws its blast as a bazooka's
        public sbyte kick;                          // DV129: fired at a flipping shuttle: 1 = keeps its aim, -1 = aimed past it (never hurts it), 0 = not decided (Sim/ZWorld.ShuttleKick.cs)
        public int areaDamage;                      // DV112 (item 257): a hero's thrown grenade: its area hit's HP at the centre of the blast (0 = the game's, ZWorld.ThrownGrenadeAreaDamage; Sim/ZHeroSquad.Kh4.cs)
        public int onlyId = -1;                     // DV164: the one object this blast hurts, -1 = all it reaches (Sim/ZObject.HeavyRock.cs)
        public bool nuke;                           // 1.3 item 2: the Unit editor's NUKE (Sim/ZWorld.Playground.cs PlaygroundNuke): all the HP of everything inside its radius; never made in a level
        public double explodeTime;
        internal ZPlaygroundTesting.ProjectileSample testingSample;
        public void CalcExplodeTime(int fx, int fy, int speed, double now) =>
            explodeTime = now + Math.Sqrt((double)(x - fx) * (x - fx) + (double)(y - fy) * (y - fy)) / Math.Max(1, speed);
    }

    public enum ZEventType
    {
        Hitscan, MissileFired, MissileExploded, Death, Sniped, DriverHit, Entered, Ejected, GrenadesPicked, Created, OwnerChanged, Revived,
        // rules: flag = zone captured (objId flag, value = new team, radius = old team); UnitBuilt (objId unit, otherId building);
        // CannonStored / CannonPlaced (building, cannon); RepairIn / RepairOut (vehicle, station); CraneAnim (crane, building, flag = on);
        // FortEntered (unit, fort); TeamEliminated (objId fort, value = team); GameOver (value = winner team, -1 = none)
        FlagCaptured, UnitBuilt, CannonStored, CannonPlaced, RepairIn, RepairOut, CraneAnim, FortEntered, TeamEliminated, GameOver, ProductionChanged,
        // electrobot_v1 DV45 (ZObject.Electro.cs): ElectroCharge (attacker, target; x, y target centre; value windup s; radius windup ticks),
        // ElectroBolt (attacker, target; value HP removed; radius recharge ticks; flag stunned; flag2 killed), ElectroFizzle (attacker, target
        // or -1), ElectroReady (attacker), StunStart / StunRefresh (unit, attacker; value stun s; radius stun ticks; StunStart flag = fresh),
        // StunPulse (unit; value whole seconds left), StunEnd (unit; flag = ended early)
        ElectroCharge, ElectroBolt, ElectroFizzle, ElectroReady, StunStart, StunRefresh, StunPulse, StunEnd,
        Promoted,                                                               // veterancy_v1 DV12: objId = the promoted crew (squad leader / vehicle / cannon), value = kills
        RunOverHit,                                                             // DV65 (ZWorld.RunOver.cs): objId = the robot, otherId = the vehicle; value = HP removed; flag = glancing
        DriverShot,                                                             // DV87 (ZObject.DriverFire.cs): objId = the tank whose hatch driver fired, otherId = his target; x, y = the aim point; flag = hit;
                                                                                // the Tough's rocket: value = flight s, radius = splash px; the Electrobot's bolt: value = HP removed, flag = stunned, flag2 = killed
        MechHandGun,                                                            // DV146 (ZObject.MechHandGun.cs): objId = the mech, otherId = the robot; x, y = its centre; value = HP removed; flag = hit; flag2 = killed
        LavaStep,                                                               // DV152 (ZWorld.Lava.cs): objId = the robot; x, y = its centre; value = its heat 0..1; radius = 1 stepped in, 0 stepped out, 2 critical (heat 0.75)
        // DV161 (Sim/ZEvilZod.cs). objId he, otherId the target. EvilDashStart: x, y landing spot, value s to the stop, radius burst ticks. EvilDashGo: x, y landing spot, radius burst
        // ticks. EvilDashEnd: x, y where he stopped, flag reached the spot. EvilDashCancel, EvilDashReady: nothing more. EvilShot: x, y target centre, value HP removed, radius d px,
        // flag dash shot, flag2 killed. EvilReload: value s left, radius ticks left. EvilHealStep: value HP given since the last one.
        EvilDashStart, EvilDashGo, EvilDashEnd, EvilDashCancel, EvilDashReady, EvilShot, EvilReload, EvilHealStep,
        DragonEvent,                                                            // DV163 (ZWorld.Dragons.cs): level 7, one moment of a dragon pass; radius = ZDragonKind + 256 x dragon
        EvilGuardOut,                                                           // DV165 (Sim/ZEvilZod.Appear.cs): objId EvilZod, otherId his fort; x, y his guard spot: he comes out as its last defense (his line)
        EvilConeHit,                                                            // DV167 (Sim/ZEvilZod.Cone.cs): objId EvilZod, otherId a robot his shot hit in its cone (not its target); x, y its centre; value HP removed; radius d px; flag dash shot; flag2 killed
        MammothRam,                                                             // 1.5 DV182 (Sim/ZObject.MammothRam.cs): objId the Mammoth, otherId its target; x, y the target's centre (start) / the contact point (impact); radius the hold ticks; flag = the impact (off = the start: the boost)
        BizonCrush,                                                              // 1.5 DV183 (kit bizon_crush) (Sim/ZObject.BizonCrush.cs): objId the Bizon, otherId its target; x, y the target's centre (start) / the contact point (contact); radius the longest hold ticks; flag = the contact (off = the start: the boost)
        IceStage, IceBreak, IceSink, IceRefreeze, DustImpact // The Wall battlefield events.
    }

    /// <summary>Sim -> view events (sounds, FX, animation), consumed by the view once per frame.</summary>
    // duel event wire serialization
            [System.Serializable] public struct ZEvent
    {
        public ZEventType type;
        public int objId, otherId, x, y, radius;
        public float value;
        public bool flag, flag2;
        public bool driver;         // DV87, MissileExploded only: the blast of a hatch driver's own rocket (ZMissile.driver), not of the vehicle's gun
        public bool freeAimSky;    // no landing for this untargeted shot, independent of tracer height
        public float freeAimHeight; // elevation of an untargeted tracer, visual only
        public double end;
    }
}

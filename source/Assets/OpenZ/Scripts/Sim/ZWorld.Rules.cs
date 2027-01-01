using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenZ.Sim
{
    /// <summary>Zone rectangle in pixels (zmap.h:97-103, built in zmap.cpp:1676-1771; owner starts NULL).</summary>
    public sealed class ZZone
    {
        public int Id, X, Y, W, H;
        public Team Owner = Team.Neutral;
        internal bool HasFort;
        public ZObject Flag;                                   // null = fort zone (no flag)
        public bool Contains(int px, int py) => X <= px && px <= X + W && Y <= py && py <= Y + H;   // inclusive (zmap.cpp:1656-1669)
    }

    /// <summary>
    /// The rules of Z (zserver.cpp, zcore.cpp, zbuilding.cpp, oflag.cpp): zones and flags (touch = capture, checked every
    /// 0.2 s), production with the flag-fraction build time, unit cap 70, cannon storage (4 per zone) and placement, the
    /// repair station, crane repairs, fort entry, team elimination, and the 1 s game-end check.
    /// </summary>
    public sealed partial class ZWorld
    {
        public const int MAX_UNITS_PER_TEAM = 70;              // constants.h:21
        /// <summary>OpenZ override: robots also pick up grenade crates they walk over (Zod: pickup order / idle auto-grab only).</summary>
        public bool WalkOverGrenadePickup = true;
        public readonly List<ZZone> Zones = new List<ZZone>();
        public bool GameOver { get; private set; }
        public Team Winner { get; private set; } = Team.Neutral;
        /// <summary>
        /// at the game over every factory and fort stops producing (queues cleared), the CPU bots stop, every unit still on the map
        /// stops and disengages (so the winners stand and cheer), and PlayerInput takes no more orders. Zod keeps processing objects
        /// after ProcessEndGame (zserver.cpp:277-300: game_on only gates the end check) until the map resets 10 s later. Post-game
        /// only: nothing before the game over changes (parity rows and bot matches end at the game over).</summary>
        public static bool EndFreezeDeviation = true;
        /// <summary>
        /// the last unit is a per-building REPEAT toggle (Zod: always). Off = Zod's LIFO queue with its repeat copy.</summary>
        public static bool FifoQueueDeviation = true;
        double nextFlagCheck, nextEndCheck;

        public ZZone ZoneOf(ZObject o) => o != null && o.ZoneIndex >= 0 && o.ZoneIndex < Zones.Count ? Zones[o.ZoneIndex] : null;

        /// <summary>zmap.cpp:1656-1669 GetZone: the FIRST zone in list order containing the point (inclusive edges).</summary>
        public int GetZoneIndex(int px, int py)
        {
            for (int i = 0; i < Zones.Count; i++) if (Zones[i].Contains(px, py)) return i;
            return -1;
        }

        void BuildZones()
        {
            Zones.Clear();
            if (Map.zones == null) return;
            for (int i = 0; i < Map.zones.Count; i++)
            {
                var z = Map.zones[i];
                Zones.Add(new ZZone { Id = i, X = z.x * 16, Y = z.y * 16, W = z.w * 16, H = z.h * 16 });
            }
        }

        /// <summary>zserver.cpp:551-606: in object order, forts claim their zone and its buildings, flags link their zone's
        /// buildings and give them the flag's owner; then default productions and the flag fractions.</summary>
        void InitRules()
        {
            foreach (var o in Objects)
            {
                var z = ZoneOf(o); if (z == null) continue;
                if (o.IsFort)
                {
                    z.HasFort = true;
                    z.Owner = o.Owner;
                    foreach (var b in Objects) if (b.Kind == ZKind.Building && b.ZoneIndex == o.ZoneIndex) SetOwnerZod(b, o.Owner, false);
                }
                else if (o.Type == "flag")
                {
                    z.Flag = o; z.Owner = o.Owner;
                    o.LinkedObjects.Clear();
                    foreach (var b in Objects) if (b.Kind == ZKind.Building && b.ZoneIndex == o.ZoneIndex) { o.LinkedObjects.Add(b); SetOwnerZod(b, o.Owner, false); }
                }
            }
            foreach (var b in Objects) if (b.IsProducer) b.SetBuildingDefaultProduction();
            ResetZoneOwnagePercentages();
            nextFlagCheck = Time; nextEndCheck = Time;
        }

        /// <summary>ResetObjectTeam for rules: bridges ignore owners (bbridge.cpp:449-452).</summary>
        void SetOwnerZod(ZObject o, Team t, bool emit = true)
        {
            if (o.IsBridge) return;
            if (o.Owner != t && o.IsProducer) o.RepeatProduction = true;                        // DV21: a captured factory starts with REPEAT on
            if (o.Owner != t && o.IsProducer) o.RepeatQueue = false;                           // DV169: a captured factory starts with REPEAT QUEUE off (Sim/ZObject.RepeatQueue.cs)
            bool rescale = o.IsProducer && CpuBuildFaster(o.Owner) != CpuBuildFaster(t);         // 1.4 DV175: between a faster and a plain side (never when no side is faster)
            o.Owner = t;
            if (rescale && o.CurUnit != null) { o.RecalcBuildTime(); CpuBuildFasterRecalcs++; }   // 1.4 DV175: its running item takes the new owner's time at once, from its start (Sim/ZWorld.CpuBuild.cs)
            if (emit) Emit(ZEventType.OwnerChanged, o, null, 0, 0, (float)t);
        }

        // ------------------------------------------------------------------ flags + zones (zserver.cpp:1967-2063, 2600-2632)
        public double TeamFlagFraction(Team t)
        {
            if (Flags.Count == 0) return 0;
            int n = 0; foreach (var f in Flags) if (f.Owner == t) n++;
            return (double)n / Flags.Count;
        }

        double AlliedFlagFraction(Team team)
        {
            if (!SkirmishHasTeams || Flags.Count == 0) return TeamFlagFraction(team);
            int count = 0;
            foreach (var flag in Flags) if (AreAllied(team, flag.Owner)) count++;
            return (double)count / Flags.Count;
        }

        void ResetZoneOwnagePercentages()
        {
            foreach (var b in Objects) if (b.IsProducer) b.ResetBuildTime(AlliedFlagFraction(b.Owner));
        }

        /// <summary>Checks capture rights against the flag's current owner, including transfers within an alliance.</summary>
        internal bool CanCaptureFlag(Team claimant, ZObject flag)
        {
            Team owner = flag.Owner;
            if (claimant == Team.Neutral || owner == claimant) return false;
            if (!AreAllied(claimant, owner)) return true;

            ZObject claimantFort = null, ownerFort = null;
            int claimantFactories = 0, ownerFactories = 0;
            foreach (var building in Objects)
            {
                bool ours = building.Owner == claimant;
                if ((!ours && building.Owner != owner) || building.Kind != ZKind.Building || building.KillAt >= 0) continue;
                if (building.IsFort && !building.Destroyed)
                {
                    if (ours) claimantFort = building;
                    else ownerFort = building;
                }
                else if (building.Type == "robot_factory" || building.Type == "vehicle_factory")
                {
                    if (ours) claimantFactories++;
                    else ownerFactories++;
                }
            }
            return claimantFactories < ownerFactories && claimantFort != null && ownerFort != null &&
                FlagFortDistanceSquared(flag, claimantFort) < FlagFortDistanceSquared(flag, ownerFort);
        }

        static long FlagFortDistanceSquared(ZObject flag, ZObject fort)
        {
            long dx = flag.CenterX - fort.CenterX, dy = flag.CenterY - fort.CenterY;
            return dx * dx + dy * dy;
        }

        /// <summary>Aim an explicit capture order at the pole, even when the raised banner was clicked.</summary>
        public static void AimFlagMove(ZObject unit, ZObject flag, ref ZWaypoint wp)
        {
            if (!GrabCertainDeviation || flag == null || flag.Type != "flag" || !unit.CanMove || unit.IsShuttle ||
                flag.Owner == unit.Owner || wp.mode != WpMode.Move || wp.refId != flag.Id) return;
            wp.x = flag.CenterX;
            wp.y = flag.CenterY;
        }

        // A unit explicitly sent to the pole must not abandon it just because a teammate stopped nearby.
        internal bool NeedsFlagContact(ZObject unit, ZWaypoint wp)
        {
            if (!GrabCertainDeviation || !unit.IsMobile || unit.IsShuttle || wp.mode != WpMode.Move || wp.refId < 0) return false;
            var f = Get(wp.refId);
            return f != null && f.Type == "flag" && f.Owner != unit.Owner && wp.x == f.CenterX && wp.y == f.CenterY &&
                   !f.IntersectsObject(unit);
        }
        internal bool OpenToFlag(ZObject o, ZObject f, int ox, int oy)
        {
            int dx = f.CenterX - ox, dy = f.CenterY - oy;
            int x = ox >> 4, y = oy >> 4;
            int ex = f.CenterX >> 4, ey = f.CenterY >> 4;
            int sx = Math.Sign(dx), sy = Math.Sign(dy);
            int bx = sx > 0 ? 16 - (ox & 15) : ox & 15;
            int by = sy > 0 ? 16 - (oy & 15) : oy & 15;
            using (Path.Kind(GridKindOf(o)))
            {
                while (x != ex || y != ey)
                {
                    int tx = x == ex ? int.MaxValue : bx * Math.Abs(dy);
                    int ty = y == ey ? int.MaxValue : by * Math.Abs(dx);
                    if (tx == ty && (!Path.TilePassable(x + sx, y, o.IsRobot) || !Path.TilePassable(x, y + sy, o.IsRobot)))
                        return false;
                    if (tx <= ty) { x += sx; bx += 16; }
                    if (ty <= tx) { y += sy; by += 16; }
                    if (!Path.TilePassable(x, y, o.IsRobot)) return false;
                }
            }
            return true;
        }

        // Measure the open space between the two footprints, not centre
        // distance. One tile accommodates formation spacing and pole collision.
        // Passing traffic must still physically touch, unless ordered here.
        const int FlagArrivalGap = 16;
        internal static bool FlagInRange(ZObject o, ZObject f, int x, int y)
        {
            int dx = Math.Max(0, Math.Abs(x - f.CenterX) - ((o.WidthPix + f.WidthPix) >> 1));
            int dy = Math.Max(0, Math.Abs(y - f.CenterY) - ((o.HeightPix + f.HeightPix) >> 1));
            return dx <= FlagArrivalGap && dy <= FlagArrivalGap && dx * dx + dy * dy <= FlagArrivalGap * FlagArrivalGap;
        }
        double finishedAt;
        public double MatchTime => GameOver ? finishedAt : Time;
        public bool FactoryOrdersClosed => GameOver;

        static bool CanTakeFlag(ZObject o) =>
            o.Owner != Team.Neutral && o.IsMobile && !o.IsFortDefender && !o.EvilGuarding && !o.IsShuttle &&
            !o.Destroyed && o.KillAt < 0 && (o.IsRobot || o.Drivers.Count > 0);

        bool ArrivedAtFlag(ZObject o, ZObject f)
        {
            if (o.PathInBuildingStage || !FlagInRange(o, f, o.CenterX, o.CenterY)) return false;
            if (o.IsMoving && !o.PathHeld &&
                (o.Waypoints.Count == 0 || o.PathMode != WpMode.Move || o.Waypoints[0].refId != f.Id)) return false;
            return OpenToFlag(o, f, o.CenterX, o.CenterY);
        }

        // Physical occupants retain priority. A nearby team can only
        // capture unopposed. Never launch a new order or clear a queue.
        void CheckFlagCaptures()
        {
            if (Time <= nextFlagCheck) return;
            nextFlagCheck = Time + 0.2;
            if (GrabCertainDeviation && GameOver) return;
            foreach (var f in Flags)
            {
                ZObject contact = null, arrival = null;
                bool defended = false, contested = false;
                foreach (var o in UnitObjects)
                {
                    if (GrabCertainDeviation ? !CanTakeFlag(o) :
                        o.Owner == Team.Neutral || !o.IsMobile || o.IsFortDefender || o.EvilGuarding || o.IsShuttle) continue;
                    if (f.IntersectsObject(o))
                    {
                        if (o.Owner == f.Owner || !CanCaptureFlag(o.Owner, f)) { defended = true; continue; }
                        contact = o;
                        break;
                    }
                    if (!GrabCertainDeviation || defended || contested || !ArrivedAtFlag(o, f)) continue;
                    if (arrival != null && arrival.Owner != o.Owner && !AreAllied(arrival.Owner, o.Owner)) contested = true;
                    else if (arrival == null || arrival.Owner == f.Owner) arrival = o;
                }
                var winner = contact ?? (defended || contested ? null : arrival);
                if (winner == null || !CanCaptureFlag(winner.Owner, f) || !FlagCaptureAllowed(f)) continue;
                AwardZone(f, winner.Owner, winner);
                FlagStepOffNote(f, winner);
            }
        }

        /// <summary>zserver.cpp:2009-2063: flag, linked buildings (default production if idle) and zone switch team;
        /// an occupied repair pad transfers with its station; build times re-scale to the new flag fractions.</summary>
        public void AwardZone(ZObject flag, Team team, ZObject conqueror = null)
        {
            var z = ZoneOf(flag);
            var old = z?.Owner ?? flag.Owner;
            SetOwnerZod(flag, team);
            bool radar = false;
            foreach (var b in flag.LinkedObjects)
            {
                var previousOwner = b.Owner;
                bool assisted = ApplyDuelAiBeforeCapture(b, team);
                SetOwnerZod(b, team);
                b.DiscardGruntOrdersForBot();
                if (previousOwner != team && b.RepairingUnit && b.CanRepairUnit(team))
                {
                    var vehicle = Get(b.RepairOccupantId);
                    if (vehicle != null && !vehicle.Destroyed && vehicle.KillAt < 0 && vehicle.Owner != Team.Neutral &&
                        vehicle.Owner != team && vehicle.OnRepairPad(b.Id))
                    {
                        vehicle.DiscardCapturedRepairOrders();
                        ResetObjectTeam(vehicle, team);
                    }
                }
                if (!assisted && b.SetBuildingDefaultProduction())
                    Emit(ZEventType.ProductionChanged, b);
                if (b.Type == "radar") radar = true;
            }
            if (z != null) z.Owner = team;
            Events.Add(new ZEvent { type = ZEventType.FlagCaptured, objId = flag.Id, otherId = conqueror?.Id ?? -1, x = flag.CenterX, y = flag.CenterY,
                                    value = (float)team, radius = (int)old, flag = radar });
            ResetZoneOwnagePercentages();
        }

        // ------------------------------------------------------------------ production output (zserver.cpp:1573-1637)
        public int UnitCount(Team t)
        {
            int n = 0;
            foreach (var o in UnitObjects) if (o.Owner == t && !o.IsFortDefender) n++;
            return n;
        }
        internal void CountMatchForces(int[] counts)
        {
            foreach (var unit in UnitObjects)
                if (unit.Owner != Team.Neutral && !unit.IsFortDefender) counts[(int)unit.Owner - 1]++;
        }

        public bool UnitLimitReached(Team t) => t != Team.Neutral && UnitCount(t) >= MAX_UNITS_PER_TEAM;

        /// <summary>zbuilding.cpp:429-452: stored cannons of every building in the zone + every cannon object in the zone (any team).</summary>
        public int CannonsInZone(ZObject b)
        {
            int n = b.StoredCannons.Count;
            if (b.ZoneIndex < 0) return n;
            foreach (var o in Objects)
            {
                if (o.ZoneIndex != b.ZoneIndex) continue;
                if (o != b && o.Kind == ZKind.Building) n += o.StoredCannons.Count;
                if (o.Kind == ZKind.Cannon) n++;
            }
            return n;
        }

        internal bool NoFortMissiles { get; set; }
        internal bool BlocksMissiles(ZObject obj) =>
            NoFortMissiles && (obj.IsFort || ZoneOf(obj)?.HasFort == true);

        // Run after all map, balancing and player overrides. Keep the saved loadout intact.
        internal bool ApplyStartingMissileRule()
        {
            if (!NoFortMissiles) return false;
            bool changed = false;
            foreach (var gun in Objects.Where(o => o.Type == "missile_cannon" && BlocksMissiles(o)).ToArray())
            {
                changed = true;
                bool door = FortDoorGuns.Remove(gun);
                DeleteObject(gun);
                if (!DuelAllowsUnit("howitzer")) continue;
                var replacement = CreateObject("cannon", "howitzer", gun.LocX, gun.LocY, gun.Owner,
                    healthPercent: gun.Destroyed ? 0 : 100, src: gun.Source);
                if (!gun.Destroyed)
                    replacement.Health = Math.Max(1, (int)Math.Round((double)gun.Health * replacement.MaxHealth / gun.MaxHealth));
                replacement.Ejectable = gun.Ejectable;
                if (door) FortDoorGuns.Add(replacement);
            }
            return changed;
        }

        ZObject BuildingCreateUnit(ZObject b, string type)
        {
            if (!DuelAllowsUnit(type) || type == "missile_cannon" && BlocksMissiles(b)) return null;
            if (ZBuildLists.IsCannon(type))
            {
                b.StoredCannons.Add(type);
                Emit(ZEventType.CannonStored, b, null, 0, 0, (float)(Time - b.BInit));
                return null;
            }
            if (!b.GetCreationPoint(out int cx, out int cy)) return null;
            ZObject u;
            if (ZBuildLists.IsRobot(type))
            {
                u = CreateRobotGroup(type, cx, cy, b.Owner);
                int w = u.WidthPix, h = u.HeightPix;
                u.SetCords(cx - (w >> 1), cy - (h >> 1)); foreach (var m in u.Minions) m.SetCords(cx - (w >> 1), cy - (h >> 1));
            }
            else
            {
                u = CreateObject("vehicle", type, cx, cy, b.Owner);
                u.SetCords(cx - (u.WidthPix >> 1), cy - (u.HeightPix >> 1));
            }
            if (b.GetCreationMovePoint(out int ex, out int ey))
                AddExitWaypoints(b, u, cx, cy, ex, ey);                                   // Zod: FORCE_MOVE to the exit; DV66: a taken exit -> the nearest free exit cell (ZWorld.ExitLanes.cs)
            u.CloneMinionWayPoints();
            StrikeNoteBuilt(b, u);                                                       // DV107: the building's owner, when a computer plays it, hears of its new unit (ZBot.StrikeGroup.cs)
            Emit(ZEventType.Created, u, b); foreach (var m in u.Minions) Emit(ZEventType.Created, m, b);
            if (type != ZElectro.Type) b.BuiltCount++;                                   // DV71: the CPU's Laser mix counts a producer's built units (ZBot.LaserPick); the Electrobot is outside that rhythm
            BotMixNoteBuilt(b, type);                                                    // DV115: the CPU's mix counts a producer's vehicles from 8:00 and its robot squads (ZBot.HeavyMix.cs)
            MechMixNoteBuilt(b, type);                                                   // DV148: a mech or a medium tank tells the computer of its team (ZBot.MechMix.cs)
            Emit(ZEventType.UnitBuilt, u, b, 0, 0, (float)(Time - b.BInit));              // value = elapsed build time
            return u;
        }

        /// <summary>zserver.cpp:1496-1571: the fresh vehicle leaves the station and resumes its orders.</summary>
        void BuildingRepairUnit(ZObject st)
        {
            if (!st.GetRepairCenter(out int x, out int y)) return;
            Team owner = SkirmishHasTeams ? st.RepairTeam : st.Owner;
            if (SkirmishHasTeams && SkirmishEliminated(owner)) return;
            var u = CreateObject("vehicle", st.RepairType, x, y, owner);
            if (st.RepairDrivers.Count > 0) { u.DriverType = st.RepairDriverType; u.Drivers.Clear(); u.Drivers.AddRange(st.RepairDrivers); u.ResetDamageInfo(); }
            if (st.RepairDrivers.Count > 0) u.SetCrew(st.RepairCrew);                                    // veterancy_v1 DV12
            st.RestoreRepairPassengers(u);                                                               // apc_v1 DV15
            st.HeroSeatsRestore(u);                                                                      // DV108: who of a hero squad sits where (Sim/ZHeroSquad.cs)
            st.GunLossRestore(u);                                                                        // DV149: the fresh vehicle has no hand gun if the one that drove in had lost it (Sim/ZObject.MechGunLoss.cs)
            u.SetCords(x - (u.WidthPix >> 1), y - (u.HeightPix >> 1));
            st.GetRepairEntrance(out int ex, out int ey);
            u.Waypoints.Add(new ZWaypoint { mode = WpMode.ForceMove, refId = -1, x = ex, y = ey });
            for (int i = 1; i < st.RepairWaypoints.Count; i++) u.Waypoints.Add(st.RepairWaypoints[i]);
            u.CloneMinionWayPoints();
            Emit(ZEventType.Created, u, st);
            Emit(ZEventType.RepairOut, u, st);
        }

        /// <summary>zserver.cpp:1350-1373</summary>
        void UnitEnterRepairBuilding(ZObject u, ZObject st)
        {
            if (u == null || st == null) return;
            if (!st.SetRepairUnit(u)) return;
            u.KillAt = Time;                                                                                // DoKillMe(0): gone, not dead
            Emit(ZEventType.RepairIn, u, st);
        }

        /// <summary>Side effects of the rules for one object (zserver.cpp:1217-1280, same order).</summary>
        void RulesSideEffects(ZObject o)
        {
            if (o.DestroyFortId >= 0)
            {
                var f = Get(o.DestroyFortId);
                if (f != null && !f.Destroyed) { Emit(ZEventType.FortEntered, o, f); f.SetHealth(0); UpdateObjectHealth(f, o.Id); }
            }
            if (o.BuildUnitType != null)
            {
                var type = o.BuildUnitType; o.BuildUnitType = null;
                // A finished cannon waits for a slot. The original queue mode discards overflow.
                bool full = ZBuildLists.IsCannon(type) && (o.StoredCannons.Count >= ZObject.MAX_STORED_CANNONS ||
                    CannonsInZone(o) >= ZObject.MAX_STORED_CANNONS);
                if (!full || !FifoQueueDeviation)
                {
                    var u = full ? null : BuildingCreateUnit(o, type);
                    o.ResetProduction();
                    Emit(ZEventType.ProductionChanged, o);
                    if (u != null) { foreach (var r in o.RallyPoints) u.Waypoints.Add(r); u.CloneMinionWayPoints(); }
                }
            }
            if (o.RepairUnitReady) { o.RepairUnitReady = false; BuildingRepairUnit(o); }
            if (o.EnteredRepairId >= 0) UnitEnterRepairBuilding(o, Get(o.EnteredRepairId));
        }

        // ------------------------------------------------------------------ elimination + game end (zserver.cpp:277-367, 1675-1729)
        int skirmishEliminated;
        int skirmishEliminationEvent = -1;
        int linkedDefeatFort = -1;
        int multiplayerHumanSeats;
        readonly Team?[] eliminationSources = new Team?[(int)Team.Black + 1];
        readonly Team[] lastZodEliminatedByTeam = new Team[(int)Team.Black + 1];
        int directEliminations;
        bool MultiplayerHumansEliminated => multiplayerHumanSeats != 0 &&
            (skirmishEliminated & multiplayerHumanSeats) == multiplayerHumanSeats;

        internal void SetMultiplayerHumanSeats(IEnumerable<Team> teams)
        {
            multiplayerHumanSeats = 0;
            foreach (var team in teams) multiplayerHumanSeats |= 1 << (int)team;
        }

        internal Team LocalSkirmishPlayer { get; set; }
        internal bool LocalSkirmishDefeat => SkirmishEliminated(LocalSkirmishPlayer);
        internal bool IsDraw => Winner == Team.Neutral && !LocalSkirmishDefeat;

        internal Team LinkedDefeatLeader(Team team)
        {
            int index = Events.FindIndex(e => e.type == ZEventType.TeamEliminated && e.flag2 && (Team)(int)e.value == team);
            if (index < 0) return Team.Neutral;
            return GetAny(Events[index].otherId)?.Owner ?? Team.Neutral;
        }

        internal bool IsFinalSkirmishFort(Team team) => HasIndividualDefeatSequence && GameOver &&
            Events.Exists(e => e.type == ZEventType.TeamEliminated && e.flag && (Team)(int)e.value == team);

        public bool SkirmishEliminated(Team team) => Map.skirmish && team != Team.Neutral && (DuelIsReplica
            ? !Objects.Any(o => o.IsFort && o.Owner == team && !o.Destroyed)
            : (skirmishEliminated & (1 << (int)team)) != 0);

        Team surrenderingTeam;

        void SurrenderFort(ZObject fort)
        {
            surrenderingTeam = fort.Owner;
            try { fort.SetHealth(0); UpdateObjectHealth(fort); }
            finally { surrenderingTeam = Team.Neutral; }
        }

        public bool SurrenderSkirmish(Team team)
        {
            if (!Map.skirmish || GameOver || team == Team.Neutral || SkirmishEliminated(team)) return false;
            var fort = Objects.FirstOrDefault(o => o.IsFort && o.Owner == team && !o.Destroyed);
            if (fort == null) return false;
            SurrenderFort(fort);
            if (HasIndividualDefeatSequence || LocalSkirmishDefeat || MultiplayerHumansEliminated) CheckEndGame();
            return true;
        }

        internal Team LastDirectlyEliminatedZod(Team team) => lastZodEliminatedByTeam[(int)team];

        internal bool DirectlyEliminatedByZod(Team team)
        {
            if (!WasDirectlyEliminated(team)) return false;
            Team source = eliminationSources[(int)team] ?? Team.Neutral;
            return source != Team.Neutral && !AreAllied(team, source) &&
                Bots.Any(bot => bot.Team == source && bot.Difficulty == ZBotDifficulty.Zod);
        }

        bool WasDirectlyEliminated(Team team) => (directEliminations & (1 << (int)team)) != 0;

        internal bool EliminatedByZodAlliance(Team team)
        {
            Team source = eliminationSources[(int)team] ?? Team.Neutral;
            return source != Team.Neutral && !AreAllied(team, source) &&
                Bots.Any(bot => bot.Difficulty == ZBotDifficulty.Zod && AreAllied(bot.Team, source));
        }

        void EliminateTeam(ZObject fort, Team team, Team attacker)
        {
            Team linkedTeam = linkedDefeatFort >= 0 ? GetAny(linkedDefeatFort)?.Owner ?? Team.Neutral : Team.Neutral;
            bool linked = linkedTeam != Team.Neutral && AreAllied(team, linkedTeam);
            if (Map.skirmish)
            {
                if (HasIndividualDefeatSequence && SkirmishEliminated(team)) return;
                bool localFort = LocalSkirmishPlayer != Team.Neutral &&
                    (team == LocalSkirmishPlayer || SkirmishAllForOne && AreAllied(team, LocalSkirmishPlayer));
                if (HasIndividualDefeatSequence && !linked && !GameOver && !NoGameEnd &&
                    !MultiplayerHumansEliminated && (localFort || !LocalSkirmishDefeat))
                    skirmishEliminationEvent = Events.Count;
                skirmishEliminated |= 1 << (int)team;
            }
            if (!GameOver && !NoGameEnd && !eliminationSources[(int)team].HasValue)
            {
                eliminationSources[(int)team] = linked ? eliminationSources[(int)linkedTeam] ?? Team.Neutral : attacker;
                if (!linked && attacker != Team.Neutral)
                {
                    directEliminations |= 1 << (int)team;
                    if (!AreAllied(attacker, team) && Bots.Any(bot => bot.Team == team && bot.Difficulty == ZBotDifficulty.Zod))
                        lastZodEliminatedByTeam[(int)attacker] = team;
                }
            }
            Events.Add(new ZEvent { type = ZEventType.TeamEliminated, objId = fort.Id, x = fort.CenterX, y = fort.CenterY,
                value = (float)team, flag2 = linked, otherId = linked ? linkedDefeatFort : -1 });
            foreach (var o in Objects.ToList())
                if (o != fort && o.Owner == team && o.Kind != ZKind.MapItem && !o.Destroyed && o.MaxHealth > 0) { o.SetHealth(0); UpdateObjectHealth(o); }
            foreach (var f in Flags.ToList()) if (f.Owner == team) AwardZone(f, Team.Neutral);
            if (!Map.skirmish || !SkirmishAllForOne || linked) return;

            int previousDefeatFort = linkedDefeatFort;
            linkedDefeatFort = fort.Id;
            try
            {
                foreach (var allyFort in Objects.Where(o => o.IsFort && o.Owner != team && AreAllied(team, o.Owner) && !o.Destroyed).ToArray())
                {
                    if (allyFort.Destroyed) continue;
                    allyFort.SetHealth(0);
                    UpdateObjectHealth(allyFort);
                }
            }
            finally { linkedDefeatFort = previousDefeatFort; }
        }

        /// <summary>Checks surviving forces every second and resolves decisive fort losses in the same tick.</summary>
        void CheckEndGame()
        {
            if (NoGameEnd) return;                                                                   // 1.2 item 6: the Unit editor's playground never ends (Sim/ZWorld.Playground.cs; off in every other world)
            if (GameOver) { if (EndFreezeDeviation) HoldAfterGameOver(); return; }
            int elimination = skirmishEliminationEvent;
            skirmishEliminationEvent = -1;
            bool humansEliminated = MultiplayerHumansEliminated;
            if (Time < nextEndCheck && elimination < 0 && !LocalSkirmishDefeat && !humansEliminated) return;
            if (Time >= nextEndCheck) nextEndCheck = Time + 1.0;
            Team winner;
            if (humansEliminated) winner = StrongestSurvivingBotAlliance();
            else
            {
                var teams = new HashSet<Team>();
                foreach (var o in Objects) if (CountsForElimination(o)) teams.Add(o.Owner);   // fort_defender_v1 DV41
                winner = teams.Count == 0 ? Team.Neutral : teams.Min();
                if (teams.Any(team => !AreAllied(winner, team)))
                {
                    if (!LocalSkirmishDefeat) return;
                    winner = Team.Neutral;
                }
                if (LocalSkirmishDefeat && AreAllied(winner, LocalSkirmishPlayer)) winner = Team.Neutral;
            }
            finishedAt = Time; GameOver = true; Winner = winner;
            if (elimination >= 0)
            {
                // The replicas receive the same decisive fort even when several forts fall in one tick.
                var finalFort = Events[elimination];
                finalFort.flag = true;
                Events[elimination] = finalFort;
            }
            Events.Add(new ZEvent { type = ZEventType.GameOver, value = winner != Team.Neutral ? (float)winner : -1 });
            if (EndFreezeDeviation) FreezeAfterGameOver();                                     // endgame_ui_v1 (DV10)
        }

        internal static bool CountsForElimination(ZObject unit) =>
            unit.IsUnit && unit.Owner != Team.Neutral && !unit.Destroyed && !unit.IsFortDefender;

        /// <summary>endgame_ui_v1 (DV10): production off, every unit on the map halts (queued orders dropped, targets released). Units in
        /// a step that Zod never interrupts (a force move, the inside of a repair / crane / fort entry) finish it. No events.</summary>
        void FreezeAfterGameOver()
        {
            foreach (var o in Objects)
            {
                if (o.Destroyed) continue;
                if (o.IsProducer && (o.Building || o.CurUnit != null || o.Queue.Count > 0)) o.StopBuildingProduction();
                if (o.IsUnit) o.Disengage();
                if (!o.IsMobile || o.IsMinion || !o.CanOverwriteWP()) continue;
                o.Waypoints.Clear(); o.CloneMinionWayPoints();
                o.StopMove(); foreach (var m in o.Minions) { m.StopMove(); m.Disengage(); }
            }
        }

        /// <summary>
        /// waypoint a unit picks up later is automatic: the pathing layer's step-aside off a bridge deck (ZBridges.SendOutOfKeep), back-off,
        /// squad regroup and waiting-bay MOVEs, Zod's ScuffleUnits nudge, a dodge, or the rally points left behind a factory exit's force
        /// move. The winners stand: each tick after the game over those are dropped (a step Zod never interrupts, CanOverwriteWP false,
        /// still finishes first). Runs in CheckEndGame, after Pathing.EndTick, so a waypoint added in the tick is gone before it moves.</summary>
        void HoldAfterGameOver()
        {
            foreach (var o in Objects)
            {
                if (o.Destroyed || !o.IsMobile || o.Waypoints.Count == 0 || !o.CanOverwriteWP()) continue;
                o.Waypoints.Clear();
                if (!o.IsMinion) o.CloneMinionWayPoints();
                o.StopMove();
            }
        }

        /// <summary>zobject.cpp:4215-4232 HasDestroyedFortInZone. Zod tests `oid == FORT_FRONT || oid == FORT_FRONT`, so only a
        /// destroyed FORT_FRONT blocks the auto-repair of its zone's buildings (kept 1:1; after an elimination the game is over anyway).</summary>
        bool HasDestroyedFortInZone(ZObject b)
        {
            if (b.ZoneIndex < 0) return false;
            foreach (var o in Objects) if (o.Kind == ZKind.Building && o.ZoneIndex == b.ZoneIndex && o.Destroyed && o.Type == "fort_front") return true;
            return false;
        }

        // ------------------------------------------------------------------ commands (zserver_events.cpp: START/STOP/QUEUE/CANCEL/PLACE)
        static bool Owns(Team team, ZObject b) => b != null && team != Team.Neutral && b.Owner == team && b.Kind == ZKind.Building;

        internal readonly int[] CancelledBuilds = new int[9];
        internal readonly double[] CancelledBuildSeconds = new double[9];

        void RecordBuildCancellation(Team team, double seconds)
        {
            CancelledBuilds[(int)team]++;
            CancelledBuildSeconds[(int)team] += seconds;
        }

        public bool StartBuilding(Team team, ZObject b, string unit)
        {
            // OpenZ duel command: Build
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = DuelOrderKind.Build, Unit = unit });
            if (!Owns(team, b)) return false;
            bool replacing = b.Building && !b.Destroyed;
            double invested = replacing ? b.InvestedBuildSeconds : 0;
            bool ok = b.SetBuildingProduction(unit);
            if (ok && replacing) RecordBuildCancellation(team, invested);
            if (ok) { b.AiHelpFactoryFor = Team.Neutral; Emit(ZEventType.ProductionChanged, b); }
            return ok;
        }
        public bool StopBuilding(Team team, ZObject b, bool clearQueue = true)
        {
            // OpenZ duel command: StopBuild
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = clearQueue ? DuelOrderKind.StopBuild : DuelOrderKind.StopBuildKeepQueue });
            if (!Owns(team, b)) return false;
            if (b.Building && !b.Destroyed) RecordBuildCancellation(team, b.InvestedBuildSeconds);
            b.StopBuildingProduction(clearQueue); b.AiHelpFactoryFor = Team.Neutral; Emit(ZEventType.ProductionChanged, b); return true;
        }
        public bool RestartBuilding(Team team, ZObject b, string unit)
        {
            if (unit == "grunt" && RejectsGruntProduction(team)) return false;
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = DuelOrderKind.RestartBuild, Unit = unit });
            if (!Owns(team, b) || b.Destroyed || !ProductionUnits(b).Contains(unit)) return false;
            return StopBuilding(team, b) && StartBuilding(team, b, unit);
        }
        public bool BuildShortcut(Team team, ZObject b, string unit)
        {
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = DuelOrderKind.BuildShortcut, Unit = unit });
            if (!Owns(team, b) || b.Destroyed || !b.IsProducer || UnitLimitReached(team) || !ProductionUnits(b).Contains(unit)) return false;
            if (b.Building && b.CurUnit == unit) return AddBuildingQueue(team, b, unit);
            if (b.StoredCannons.Count > 0) return false;
            return b.Building ? RestartBuilding(team, b, unit) : StartBuilding(team, b, unit);
        }
        public bool AddBuildingQueue(Team team, ZObject b, string unit)
        {
            // OpenZ duel command: Queue
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = DuelOrderKind.Queue, Unit = unit });
            if (!Owns(team, b)) return false;
            bool ok = !b.Building ? b.SetBuildingProduction(unit) : b.AddBuildingQueue(unit);
            if (ok) Emit(ZEventType.ProductionChanged, b); return ok;
        }
        /// <summary>DV21 command: the REPEAT toggle of a factory / fort the team owns.</summary>
        public bool SetBuildingRepeat(Team team, ZObject b, bool repeat)
        {
            // OpenZ duel command: Repeat
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = DuelOrderKind.Repeat, Enabled = repeat });
            if (!Owns(team, b) || !b.IsProducer) return false;
            b.RepeatProduction = repeat; Emit(ZEventType.ProductionChanged, b); return true;
        }
        public bool CancelBuildingQueue(Team team, ZObject b, int i, string unit)
        {
            // OpenZ duel command: CancelQueue
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = DuelOrderKind.CancelQueue, Index = i, Unit = unit });
            if (!Owns(team, b)) return false;
            bool ok = b.CancelBuildingQueue(i, unit); if (ok) Emit(ZEventType.ProductionChanged, b); return ok;
        }
        public bool SetRallyPoints(Team team, ZObject b, IList<ZWaypoint> pts)
        {
            // OpenZ duel command: Rally
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = DuelOrderKind.Rally, Points = new List<ZWaypoint>(pts).ToArray() });
            if (!Owns(team, b) || !b.IsProducer) return false;
            b.RallyPoints.Clear();
            foreach (var p in pts) b.RallyPoints.Add(new ZWaypoint { mode = WpMode.Move, refId = -1, x = p.x, y = p.y, attackTo = p.attackTo });   // MOVE only (zcore.cpp:189-194)
            return true;
        }

        /// <summary>zcore.cpp:637-676: 2x2 tiles inside the zone shrunk by 16 px, overlapping nothing but robots/vehicles
        /// (fort turret spots may overlap their fort); no terrain check, no distance limit.</summary>
        public bool CannonPlacable(ZObject b, int tx, int ty, bool allowReplacement = true) =>
            CannonPlacable(b, tx, ty, allowReplacement, out _, out _);

        static readonly (int x, int y)[] FortTurretSpots = { (16, 0), (16, 48), (112, 0), (112, 48) };

        internal static bool IsFortTurretOffset(int x, int y) => (x == 16 || x == 112) && (y == 0 || y == 48);

        bool CannonPlacable(ZObject b, int tx, int ty, bool allowReplacement, out ZObject fort, out ZObject outgoing)
        {
            fort = outgoing = null;
            int x = tx * 16, y = ty * 16, right = x + 32, bottom = y + 32;
            if (tx < 0 || ty < 0 || tx > Map.width || ty > Map.height) return false;
            var z = ZoneOf(b); if (z == null) return false;
            if (!CannonInsideZone(x, y, z.X, z.Y, z.W, z.H)) return false;
            bool replace = allowReplacement && ReplaceFortTurrets;
            foreach (var o in Objects)
            {
                if (o.Kind == ZKind.Vehicle || o.Kind == ZKind.Robot) continue;
                if (!CannonNotPlacable(o, x, right, y, bottom))
                {
                    if (replace && o.IsFort && o.Owner == b.Owner && !o.Destroyed &&
                        IsFortTurretOffset(x - o.LocX, y - o.LocY)) fort = o;
                    continue;
                }
                if (!replace || outgoing != null || o.Kind != ZKind.Cannon || o.Owner != b.Owner ||
                    o.Destroyed || o.KillAt >= 0 || o.LocX != x || o.LocY != y) return false;
                outgoing = o;
            }
            if (outgoing != null && fort == null) return false;
            if (!GunGroundOk(tx, ty)) return false;                                                    // DV80 gun ground: not on water, not on impassable ground (ZWorld.GunGround.cs)
            return true;
        }
        static bool WithinSelection(ZObject o, int l, int r, int t, int btm) =>
            !(l >= o.LocX + o.WidthPix || r <= o.LocX || t >= o.LocY + o.HeightPix || btm <= o.LocY);   // zobject.cpp:940-951
        static bool CannonNotPlacable(ZObject o, int l, int r, int t, int btm)
        {
            if (o.IsFort)                                                                                   // bfort.cpp:534-548
            {
                int lx = l - o.LocX, ly = t - o.LocY;
                if (IsFortTurretOffset(lx, ly)) return false;
            }
            return WithinSelection(o, l, r, t, btm);
        }
        internal bool AreaIsFortTurret(int tx, int ty)                                                      // zcore.cpp:678-699
        {
            int x = tx * 16, y = ty * 16;
            foreach (var o in Objects) if (o.IsFort && WithinSelection(o, x, x + 32, y, y + 32) && !CannonNotPlacable(o, x, x + 32, y, y + 32)) return true;
            return false;
        }

        /// <summary>place_cannon_event (zserver_events.cpp:557-598): the first stored cannon, with a Grunt driver; the unit
        /// cap does not apply; on a fort turret spot it becomes non-ejectable.</summary>
        public ZObject PlaceCannon(Team team, ZObject b, int tx, int ty, int index = 0)
        {
            // OpenZ duel command: PlaceCannon
            if (DuelDefersOrders) return DuelSend(team, b, new DuelOrder { Kind = DuelOrderKind.PlaceCannon, X = tx, Y = ty, Index = index }) ? b : null;
            if (!Owns(team, b) || index < 0 || index >= b.StoredCannons.Count) return null;
            if (!DuelAllowsUnit(b.StoredCannons[index]) || b.StoredCannons[index] == "missile_cannon" && BlocksMissiles(b)) return null;
            if (!CannonPlacable(b, tx, ty, true, out var fort, out var outgoing)) return null;
            if (outgoing != null) ReplaceFortTurret(fort, outgoing);
            var type = b.StoredCannons[index]; b.StoredCannons.RemoveAt(index);
            var c = CreateObject("cannon", type, tx * 16, ty * 16, b.Owner);
            if (AreaIsFortTurret(tx, ty)) c.Ejectable = false;
            Emit(ZEventType.Created, c, b);
            Emit(ZEventType.CannonPlaced, c, b);
            return c;
        }

        void ReplaceFortTurret(ZObject fort, ZObject outgoing)
        {
            int bestDistance = int.MaxValue;
            int bestX = 0, bestY = 0;
            foreach (var (offsetX, offsetY) in FortTurretSpots)
            {
                int x = fort.LocX + offsetX, y = fort.LocY + offsetY;
                int dx = x - outgoing.LocX, dy = y - outgoing.LocY;
                int distance = dx * dx + dy * dy;
                if (distance == 0 || distance >= bestDistance || !CannonPlacable(fort, x / 16, y / 16, allowReplacement: false))
                    continue;
                bestDistance = distance;
                bestX = x;
                bestY = y;
            }
            if (bestDistance == int.MaxValue)
            {
                FortDoorGuns.Remove(outgoing);
                DeleteObject(outgoing);
                return;
            }
            outgoing.SetCords(bestX, bestY);
            outgoing.ZoneIndex = GetZoneIndex(bestX, bestY);
            outgoing.Ejectable = false;
        }
    }
}

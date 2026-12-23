using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                                                                                                                                 
    public enum K26
    {
        None = 0,
        Grunt, Psycho, Sniper, Tough, Pyro, Laser, Electrobot, Hero, EvilZod,
        Jeep, Light, Mech, MTank, Heavy, Mlrs, Apc, Crane, Mammoth, Bizon, Shuttle,
        Gatling, Gun, Howitzer, MissileCannon,
    }

                 
                                                                                                                                              
                                                                                                                                               
                                                                                                                                               
       
                                                                                                                                             
                                                                                                                                             
                                                                                                        
       
                                                                                                                                         
                                                                                                                                             
                                                                                                                                       
                                                                                                                                               
                                                                                                                         
                  
    public sealed partial class ZBot26
    {
        // ------------------------------------------------------------------ the skill (one fixed tier, in ticks and per mille)
        public const int ClicksPerMinute = 80, BurstClicks = 5, UnitsPerTurn = 7;
        public const int FirstActTicks = 90, TacticsTicks = 45, StrategyTicks = 500, ProductionTicks = 90;
        public const int EngageAt = 960, HoldAt = 900, ReengageAt = 1200;
        public const int CaptureCancelRoll = 850, GroupMax = 3, DefendersMax = 4;
        const int ActionUnits = 6000, MinuteTicks = 6000;

        readonly ZWorld W;
        readonly ZBot Bot;
        public readonly Team Team;
        readonly uint seed;
        long now;
        long nextTactics, nextStrategy, nextProduction;
        int cursor;

        // ---- statistics (checks, bot match reports)
        public int Actions { get; private set; }
        public int ActionsRefused { get; private set; }
        public int Retreats, Kites, Crossfires, DriverCrossfires, Defends, Assaults, AssaultOrders, Decoys, GateRushes, SalvageWon, SalvageLost,
                   Denies, Guards, Finishes, BridgeShots, BridgePreShots, IceHolds, IceResends, BizonIceHeld, ApcBoards, ApcEjects, CaptureCancels,
                   GunsBuilt, GunsPlaced, TowerGunsPlaced, ObjectiveOrders, GroupOrders, RepairOrders, CraneOrders, Turns, FortDefends;
                                                                                                                      
        public readonly List<string> BuildLog = new List<string>();

        public ZBot26(ZWorld world, ZBot owner, Team team, int seed)
        {
            W = world; Bot = owner; Team = team;
            this.seed = unchecked((uint)seed * 2654435761u + (uint)team * 40503u + 0x2026u);
            nextTactics = FirstActTicks + ((int)team * 3) % TacticsTicks;
            nextStrategy = nextTactics; nextProduction = nextTactics;
            credit = BurstClicks * ActionUnits;
        }

        // ------------------------------------------------------------------ the tick
        public void Tick()
        {
            now = W.TickIndex;
            Refill();
            BridgeUpkeep();                                                         // ends a pre-shot order after its one shot (Ground)
            if (now < nextTactics) return;
            nextTactics = now + TacticsTicks;
            Turns++;
            Observe();
            if (now >= nextStrategy) { nextStrategy = now + StrategyTicks; Strategy(); }
            Defence();
            if (W.IceLive) IceQueue();
            GateRush();
            DecoyTurn();
            SalvageTurn();
            BridgeTrap();
            ApcUpkeep();
            UnitsTurn();
                                                                                                                                           
                                                                                            
            if (now >= nextProduction) { nextProduction = now + ProductionTicks; ProductionTurn(); }
        }

        // ------------------------------------------------------------------ clicks a minute (1.1)
        readonly long[] actRing = new long[ClicksPerMinute];
        int actHead, actCount;
        long credit, creditTick;

        void Refill()
        {
            long dt = now - creditTick; creditTick = now;
            if (dt <= 0) return;
            long cap = (long)BurstClicks * ActionUnits;
            credit = Math.Min(cap, credit + dt * ClicksPerMinute);
        }

        bool WindowFree(int n)
        {
            if (actCount + n <= ClicksPerMinute) return true;
            // the oldest n entries must have left the 60 s window
            for (int k = 0; k < n; k++)
            {
                int idx = (actHead - actCount + k + ClicksPerMinute * 2) % ClicksPerMinute;
                if (now - actRing[idx] < MinuteTicks) return false;
            }
            return true;
        }

        /// <summary>One more action is allowed now (the minute's count and the burst credit).</summary>
        bool Available => WindowFree(1) && credit >= ActionUnits;
        /// <summary>Two actions are allowed now.</summary>
        bool CanSpendTwice => WindowFree(2) && credit >= 2L * ActionUnits;

        /// <summary>Takes one action from the budget; false = none left (the order is not given).</summary>
        bool Spend()
        {
            if (!Available) { ActionsRefused++; return false; }
            if (actCount == ClicksPerMinute) actCount--;                           // the oldest leaves the ring
            actRing[actHead] = now; actHead = (actHead + 1) % ClicksPerMinute; actCount++;
            credit -= ActionUnits; Actions++;
            return true;
        }

        // ------------------------------------------------------------------ chance: an integer hash of the seed (never W.Rng)
        /// <summary>A number 0..999 from the brain's seed, two ids and a use number (the same inputs always give the same number).</summary>
        public int Roll(int a, int b, int use)
        {
            unchecked
            {
                uint h = seed;
                h = Mix(h ^ (uint)a);
                h = Mix(h ^ ((uint)b * 0x9E3779B9u));
                h = Mix(h ^ ((uint)use * 0x85EBCA6Bu));
                return (int)(h % 1000u);
            }
        }

        static uint Mix(uint h)
        {
            unchecked { h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16; return h; }
        }

        // ------------------------------------------------------------------ knowledge (1.2)
        /// <summary>Own commandable units (squad leaders and vehicles), in object order.</summary>
        readonly List<ZObject> own = new List<ZObject>();
        /// <summary>Every own robot leader, vehicle and gun alive (also the ones other plans hold), in object order.</summary>
        readonly List<ZObject> ownArmy = new List<ZObject>();
        readonly List<ZObject> producers = new List<ZObject>(), ownForts = new List<ZObject>(), ownRepair = new List<ZObject>(), ownBuildings = new List<ZObject>();
        readonly List<ZObject> enemies = new List<ZObject>(), enemyForts = new List<ZObject>(), enemyProducers = new List<ZObject>();
        readonly List<ZObject> empties = new List<ZObject>(), grenades = new List<ZObject>(), craneJobs = new List<ZObject>(), bridges = new List<ZObject>();
        /// <summary>Target ids that an own unit already goes for (its first waypoint), filled each turn.</summary>
        readonly List<int> claimed = new List<int>();
        ZObject homeFort;
        bool radar;
        int enemyUnitCount, enemyVehicleShare;
        long[] zoneEnemyTick = new long[0];

        /// <summary>Not deleted and not a dead object about to go.</summary>
        static bool Present(ZObject o) => o != null && o.KillAt < 0 && !(o.Destroyed && o.CanBeDestroyed);
        static bool Alive(ZObject o) => o != null && o.KillAt < 0 && !o.Destroyed;

        /// <summary>The brain sees this object (no fog on this difficulty: always; the hook for a fogged mode later).</summary>
        bool Sees(ZObject o) => true;

        bool IsEnemy(ZObject o) => o != null && o.Owner != Team && o.Owner != Team.Neutral;

        /// <summary>An own unit the brain may order (1.2).</summary>
        bool Commandable(ZObject o)
        {
            if (o == null || o.Owner != Team || !o.IsMobile || !o.CanMove || o.IsMinion || !Alive(o)) return false;
            if (o.IsFortDefender || o.EvilGuarding || o.IsShuttle || o.CpuShuttleHeld || o.CpuRepairHeld || o.CpuDefendHeld || o.StrikeHeld) return false;
            if (o.UnmannedHeld || o.DoAutoRepair || o.Stunned || o.CommanderFighting) return false;
            return o.CanOverwriteWP();
        }

        void Observe()
        {
            own.Clear(); ownArmy.Clear(); producers.Clear(); ownForts.Clear(); ownRepair.Clear(); ownBuildings.Clear();
            enemies.Clear(); enemyForts.Clear(); enemyProducers.Clear(); empties.Clear(); grenades.Clear(); craneJobs.Clear(); bridges.Clear(); claimed.Clear();
            homeFort = null; radar = false; enemyUnitCount = 0;
            int ev = 0, er = 0;
            if (zoneEnemyTick.Length != W.Zones.Count) zoneEnemyTick = new long[W.Zones.Count];
            for (int k = 0; k < zoneEnemyTick.Length; k++) if (zoneEnemyTick[k] == 0) zoneEnemyTick[k] = -1000000;
            foreach (var o in W.Objects)
            {
                if (!Present(o) || !Sees(o)) continue;
                switch (o.Kind)
                {
                    case ZKind.Building:
                        if (o.Owner == Team)
                        {
                            ownBuildings.Add(o);
                            if (o.IsProducer) producers.Add(o);
                            if (!o.Destroyed)
                            {
                                if (o.IsFort) { ownForts.Add(o); if (homeFort == null || (o.Type == "fort_front" && homeFort.Type != "fort_front")) homeFort = o; }
                                if (o.Type == "radar") radar = true;
                                if (o.Type == "repair") ownRepair.Add(o);
                            }
                        }
                        else if (IsEnemy(o) && !o.Destroyed)
                        {
                            if (o.IsFort) enemyForts.Add(o);
                            else if (o.IsProducer) enemyProducers.Add(o);
                        }
                        if (o.IsBridge) bridges.Add(o);
                        if (Bot.CraneJob26(o)) craneJobs.Add(o);
                        break;
                    case ZKind.MapItem:
                        if (o.Type == "grenades" && o.Grenades > 0) grenades.Add(o);
                        break;
                    default:
                        if (!o.IsUnit) break;
                        if (o.Owner == Team)
                        {
                            if (o.Destroyed || (o.IsRobot && o.IsMinion) || o.IsFortDefender) break;
                            ownArmy.Add(o);
                            if (Commandable(o)) own.Add(o);
                            if (o.IsMobile && o.Waypoints.Count > 0) { int r = o.Waypoints[0].refId; if (r >= 0) claimed.Add(r); }
                        }
                        else if (o.Owner == Team.Neutral)
                        {
                            if (o.CanBeEntered()) empties.Add(o);
                        }
                        else
                        {
                            if (o.Destroyed || (o.IsRobot && o.IsMinion) || o.ShuttleAirborne) break;
                            enemies.Add(o);
                            if (!o.IsFortDefender) { enemyUnitCount++; if (o.IsRobot) er++; else ev++; }
                            if (o.CanAttack())
                            {
                                int zi = W.GetZoneIndex(o.CenterX, o.CenterY);
                                if (zi >= 0 && zi < zoneEnemyTick.Length) zoneEnemyTick[zi] = now;
                            }
                        }
                        break;
                }
            }
            enemyVehicleShare = ev + er > 0 ? ev * 1000 / (ev + er) : 500;
            PurgeStates();
            reachCache.Clear();
        }

        // ------------------------------------------------------------------ per-unit memory (read by key; walked by its id list)
        enum Mission { None, Assault, Decoy, GateRush, Salvage, Deny, Guard, BridgeShot, DriverCross, Repair, Crane }

        sealed class UState
        {
            public int threatId = -1, crossTargetId = -1, missionTarget = -1, iceSlab = -1;
            public long withdrawUntil, lastWithdraw = -1000000, delay, crossTick = -1000000, missionUntil, missionHp, iceSince;
            public bool reengageHigh, iceHeld, assaultSent;
            public Mission mission;
            public ZWaypoint iceWp;
        }

        readonly Dictionary<int, UState> states = new Dictionary<int, UState>();
        readonly List<int> stateIds = new List<int>();

        UState State(ZObject u)
        {
            if (!states.TryGetValue(u.Id, out var s)) { s = new UState(); states[u.Id] = s; stateIds.Add(u.Id); }
            return s;
        }

        void PurgeStates()
        {
            for (int i = stateIds.Count - 1; i >= 0; i--)
            {
                var o = W.Get(stateIds[i]);
                if (o != null && o.Owner == Team && Alive(o)) continue;
                states.Remove(stateIds[i]); stateIds.RemoveAt(i);
            }
        }

        bool OnMission(UState s) => s.mission != Mission.None && now < s.missionUntil;
        void SetMission(UState s, Mission m, int target, long until) { s.mission = m; s.missionTarget = target; s.missionUntil = until; }

        // ------------------------------------------------------------------ the units' turn (1.5, 1.7)
        void UnitsTurn()
        {
            int n = own.Count; if (n == 0) return;
            if (cursor >= n) cursor = 0;
            int looked = 0;
            for (int k = 0; k < n && looked < UnitsPerTurn; k++)
            {
                var u = own[(cursor + k) % n];
                looked++;
                if (!Available) break;
                ActUnit(u);
            }
            cursor = (cursor + looked) % Math.Max(1, n);
        }

        void ActUnit(ZObject u)
        {
            var s = State(u);
            if (fortThreats.Count > 0 && !s.iceHeld && FortDefendAct(u, s)) return;   // round 4: an enemy going into our fort comes first
            if (OnMission(s)) { MissionUpkeep(u, s); return; }
            if (s.mission != Mission.None) s.mission = Mission.None;
            if (s.iceHeld) return;                                                    // waits for its ice crossing (Ground)
            if (DriverCrossfire(u, s)) return;
            if (WithdrawUpkeep(u, s)) return;
            if (BadFight(u, s)) return;
            if (DefendAct(u, s)) return;
            if (AssaultAct(u, s)) return;
            if (FinishAct(u, s)) return;
            if (NearestAct(u, s)) return;
            if (!Idle(u)) return;
            Objective(u, s);
        }

        /// <summary>No order of its own left (an own unit: the brain knows its orders, as the player knows his).</summary>
        static bool Idle(ZObject u) => u.Waypoints.Count == 0 && u.AttackObject == null;

        // ------------------------------------------------------------------ helpers
        static long Sq(long v) => v * v;
        static long D2(int ax, int ay, int bx, int by) { long dx = ax - bx, dy = ay - by; return dx * dx + dy * dy; }
        static long D2(ZObject a, ZObject b) => D2(a.CenterX, a.CenterY, b.CenterX, b.CenterY);
        static int Dist(int ax, int ay, int bx, int by) => (int)ISqrt(D2(ax, ay, bx, by));
        static int Dist(ZObject a, ZObject b) => (int)ISqrt(D2(a, b));
        static bool Within(ZObject a, ZObject b, int r) => D2(a, b) <= Sq(r);
        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
        static long Clamp(long v, long lo, long hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>Integer square root (largest r with r * r &lt;= n), Newton's method on whole numbers.</summary>
        public static long ISqrt(long n)
        {
            if (n <= 0) return 0;
            if (n < 4) return 1;
            int bits = 0; long t = n; while (t > 0) { bits++; t >>= 1; }
            long x = 1L << ((bits + 1) / 2), y = (x + n / x) >> 1;
            while (y < x) { x = y; y = (x + n / x) >> 1; }
            while (x * x > n) x--;
            while ((x + 1) * (x + 1) <= n) x++;
            return x;
        }

        /// <summary>Squared distance from point p to the segment a-b (projection in per mille, whole numbers).</summary>
        static long SegD2(int px, int py, int ax, int ay, int bx, int by)
        {
            long dx = bx - ax, dy = by - ay, len2 = dx * dx + dy * dy;
            if (len2 == 0) return D2(px, py, ax, ay);
            long t = ((long)(px - ax) * dx + (long)(py - ay) * dy) * 1000 / len2;
            t = Clamp(t, 0L, 1000L);
            int qx = (int)(ax + dx * t / 1000), qy = (int)(ay + dy * t / 1000);
            return D2(px, py, qx, qy);
        }

        bool Claimed(int id) { for (int i = 0; i < claimed.Count; i++) if (claimed[i] == id) return true; return false; }

        /// <summary>The order point of a target, as the classic bot: an attack aims at the top-left + 8, everything else at the centre.</summary>
        static ZWaypoint Wp(WpMode mode, ZObject t, bool attackTo = true)
        {
            var wp = new ZWaypoint { mode = mode, refId = t.Id, attackTo = attackTo, playerGiven = true };
            if (mode == WpMode.Attack) { wp.x = t.LocX + 8; wp.y = t.LocY + 8; }
            else { wp.x = t.CenterX; wp.y = t.CenterY; }
            return wp;
        }

        static ZWaypoint MoveWp(int x, int y, bool attackTo, int refId = -1) =>
            new ZWaypoint { mode = WpMode.Move, refId = refId, x = x, y = y, attackTo = attackTo, playerGiven = true };

        /// <summary>Every order of the brain goes here: the click budget, the Bizon's ice rule (Ground), then the command.</summary>
        bool Order(ZObject u, ZWaypoint wp, bool spend = true)
        {
            if (u == null) return false;
            if (BizonIceBlocked(u, wp.x, wp.y)) { BizonIceHeld++; return false; }
            if (spend && !Spend()) return false;
            bool ok = Bot.Send26(u, wp);
            if (ok && wp.refId >= 0) claimed.Add(wp.refId);
            return ok;
        }

        bool Stop(ZObject u, bool spend = true)
        {
            if (u == null) return false;
            if (spend && !Spend()) return false;
            return Bot.Stop26(u);
        }

                                                                                                                                  
        bool OrderGroup(ZObject u, ZWaypoint wp, List<ZObject> group)
        {
            if (!Order(u, wp)) return false;
            if (group != null) for (int i = 0; i < group.Count; i++) if (Bot.Send26(group[i], wp)) GroupOrders++;
            return true;
        }

        // ------------------------------------------------------------------ the unit kinds (every kind has a rule; checks read RuleOf)
        public static K26 KindOf(string type)
        {
            switch (type)
            {
                case "grunt": return K26.Grunt;
                case "psycho": return K26.Psycho;
                case "sniper": return K26.Sniper;
                case "tough": return K26.Tough;
                case "pyro": return K26.Pyro;
                case "laser": return K26.Laser;
                case ZElectro.Type: return K26.Electrobot;
                case ZEvilZod.Type: return K26.EvilZod;
                case ZHovercraft.Type: case ZGeneralBike.Type: case "jeep": return K26.Jeep;
                case "light": return K26.Light;
                case "medium": return K26.Mech;
                case ZMTank.Type: return K26.MTank;
                case "heavy": return K26.Heavy;
                case "missile_launcher": return K26.Mlrs;
                case "apc": return K26.Apc;
                case "crane": return K26.Crane;
                case ZBigTanks.Mammoth: return K26.Mammoth;
                case ZBigTanks.Bizon: return K26.Bizon;
                case ZWorld.ShuttleType: return K26.Shuttle;
                case "gatling": return K26.Gatling;
                case "gun": return K26.Gun;
                case "howitzer": return K26.Howitzer;
                case "missile_cannon": return K26.MissileCannon;
            }
            return K26.None;
        }

        public static K26 KindOf(ZObject o) => o == null ? K26.None : o.Kind == ZKind.Robot && o.IsHero ? K26.Hero : KindOf(o.Type);

                                                                                       
        public static bool Builds(K26 k)
        {
            switch (k)
            {
                case K26.Grunt: case K26.Psycho: case K26.Sniper: case K26.Tough: case K26.Pyro: case K26.Laser: case K26.Electrobot:
                case K26.Jeep: case K26.Light: case K26.Mech: case K26.MTank: case K26.Heavy: case K26.Mlrs: case K26.Apc: case K26.Crane:
                case K26.Gatling: case K26.Gun: case K26.Howitzer: case K26.MissileCannon:
                    return true;
            }
            return false;
        }

        /// <summary>The rule the brain follows for each kind, in plain words (the counted check lists them; every kind has one).</summary>
        public static string RuleOf(K26 k)
        {
            switch (k)
            {
                case K26.Grunt: return "built (value x650); flags, grenades, crews for empty vehicles and guns, decoy; never chases a tank out of its range";
                case K26.Psycho: return "built (value x650, anti-robot mix); as the grunt; snipes drivers in a crossfire on a tank busy with a partner";
                case K26.Sniper: return "built (anti-vehicle mix); outranges robots and kites them; driver crossfire; APC passenger";
                case K26.Tough: return "built (anti-vehicle mix, missiles x1160 near vehicles); rockets from its range; never chases a tank out of range";
                case K26.Pyro: return "built (anti-robot mix); against robots; APC passenger";
                case K26.Laser: return "built (anti-robot mix); fast, kites robots; APC passenger; no explosives, so no fort or bridge shots";
                case K26.Electrobot: return "one at a time from a fort (DV46 claim); prefers un-stunned vehicles (x1300), spreads stuns (x600 on a stunned one); never enters a vehicle";
                case K26.Hero: return "never built (red's heroes); as an enemy a strong robot by its own numbers";
                case K26.EvilZod: return "never built; ours on guard is left alone; as an enemy a strong robot by his numbers";
                case K26.Jeep: return "built (anti-robot mix); fastest to flags (+10), decoy, run-over bonus x1500 against robots on foot";
                case K26.Light: return "built; line tank; free on ice crossings";
                case K26.Mech: return "built; line tank; one at a time on an ice crossing";
                case K26.MTank: return "built (anti-vehicle mix); line tank; one at a time on an ice crossing";
                case K26.Heavy: return "built (anti-vehicle mix); front tank; retreats only to repair under 40 %; the computer's heavy grid keeps it off ice crossings";
                case K26.Mlrs: return "built (anti-vehicle mix); long range, slow: never in a fort assault; bridge trap shooter; stands off on roads";
                case K26.Apc: return "one after 75 s once it has 4 robot squads to carry; carries a sniper, pyro or laser squad; EXIT under 35 % or beside an empty vehicle";
                case K26.Crane: return "one when a crane job exists; rebuilds bridges and ruins, mends own buildings; leaves danger; may be the decoy";
                case K26.Mammoth: return "never built; raced for when empty; prefers enemy vehicles (ram x1300); never on an ice crossing; no kiting";
                case K26.Bizon: return "never built; raced for when empty; crushes vehicles and ground guns (x1300); swims; never retreats or kites; kept off ice slabs our vehicles are on";
                case K26.Shuttle: return "never built; ours flown by the shuttle plan (DV138); an enemy one on the ground is a free target";
                case K26.Gatling: return "built for a frontier factory zone with mostly robot enemies; placed there";
                case K26.Gun: return "built for a frontier zone with vehicle enemies; third choice for a fort tower spot";
                case K26.Howitzer: return "first choice for a free tower spot of its fort (the howitzer tower), from 5:00";
                case K26.MissileCannon: return "second choice for a fort tower spot; tower gun against vehicles";
            }
            return null;
        }
    }
}

using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    /// <summary>
    /// DV214, the 2026 AI's production (DESIGN 1.14) and guns (1.15). Every 0.9 s each own producer in object order: a busy one with more than
    /// 4 s of work done on its running unit is left alone (grunts and jeeps may be switched); a capture about to happen takes its last queued unit back and stops the
    /// running build; the Electrobot claim (DV46) is kept; support first (one APC, one crane); a gun when there is a spot for it; else the best
    /// value per build time, mixed by what we see of the enemy. The command is STOP then START, as the classic bot. Not built by anyone: the
    /// Mammoth, the Bizon, the shuttle (no build list has them); the brain uses them when it owns or takes them.
    /// </summary>
    public sealed partial class ZBot26
    {
        public const int BusyTicks = 400, ApcAfterTicks = 7500, TowerFromTicks = 30000, TowerGunsMax = 2, ZoneGunsMax = 2;
        public const int FrontierMemoryTicks = 6000, GunStuckTicks = 3000, GunPauseTicks = 30000;
        long gunStuckSince = -1, gunsPausedUntil;
        int towerGunsPlaced;

        /// <summary>Ticks left of a producer's running build (its time read once, rounded to a whole tick).</summary>
        long TicksLeft(ZObject b) => b.Building && b.CurUnit != null ? Math.Max(0L, (long)Math.Round((b.BFinal - W.Time) * 100.0, MidpointRounding.AwayFromZero)) : 0;
        /// <summary>Ticks since the producer's running build started (its start time read once, rounded to a whole tick). A producer repeats its
        /// unit, so every new unit opens a short window in which a switch throws away at most BusyTicks of work.</summary>
        long TicksDone(ZObject b) => b.Building && b.CurUnit != null ? Math.Max(0L, (long)Math.Round((W.Time - b.BInit) * 100.0, MidpointRounding.AwayFromZero)) : 0;

        static bool AntiVehicle(K26 k) => k == K26.Sniper || k == K26.Tough || k == K26.Heavy || k == K26.Mlrs || k == K26.Electrobot || k == K26.MTank;
        static bool AntiRobot(K26 k) => k == K26.Pyro || k == K26.Psycho || k == K26.Laser || k == K26.Jeep || k == K26.Gatling;

        readonly List<string> armyTypes = new List<string>();
        readonly List<int> armyCounts = new List<int>();
        int armyTotal;

        void CountArmy()
        {
            armyTypes.Clear(); armyCounts.Clear(); armyTotal = 0;
            for (int i = 0; i < ownArmy.Count; i++)
            {
                var t = ownArmy[i].Type; int k = armyTypes.IndexOf(t);
                if (k < 0) { armyTypes.Add(t); armyCounts.Add(1); } else armyCounts[k]++;
                armyTotal++;
            }
        }

        int ArmyCount(string t) { int k = armyTypes.IndexOf(t); return k < 0 ? 0 : armyCounts[k]; }

        bool Building(string type)
        {
            for (int i = 0; i < producers.Count; i++) if (producers[i].Building && producers[i].CurUnit == type) return true;
            return false;
        }

        ZObject NearestEnemy(ZObject b, int r)
        {
            ZObject best = null; long bd = Sq(r) + 1;
            for (int i = 0; i < enemies.Count; i++) { var e = enemies[i]; if (F(e) <= 0) continue; long d = D2(e, b); if (d < bd) { bd = d; best = e; } }
            return best;
        }

        void ProductionTurn()
        {
            if (W.UnitLimitReached(Team) || W.GameOver) return;
            Bot.ElectrobotRound26();
            CountArmy();
            for (int i = 0; i < producers.Count; i++)
            {
                var b = producers[i];
                if (b.Destroyed) continue;
                if (!Available) break;
                if (cancelProducers.Contains(b.Id) && CaptureCancel(b)) continue;
                string cur = b.Building ? b.CurUnit : null;
                bool curGun = cur != null && ZBuildLists.IsCannon(cur);
                long done = TicksDone(b);
                string pick;
                if (b.Id == Bot.ElectrobotProducerId)   // DV46: the running build is finished first (round 4 tried the Electrobot at 0:00 as the
                                                        // classic does: the fort's start grunts, the first flag takers, were lost and L17 fell to 0 of 5)
                    pick = Bot.ElectrobotPick26(b, cur != null && !curGun ? cur : BestPick(b));
                else
                {
                    // review fix: busy = more than 4 s of work done (was "more than 4 s left", which let every build be switched in its LAST 4 s:
                    // STOP + START then threw the almost finished unit away). Grunts and jeeps are cheap: they may be switched at any time.
                    bool busy = cur != null && !curGun && done > BusyTicks && cur != "grunt" && cur != "jeep";
                    if (busy) continue;
                    // round 4: a support build (the one APC, the one crane) runs to its end; it was switched back the next pass (flip-flop)
                    if (BuildApc && (cur == "apc" || cur == "crane") && ArmyCount(cur) == 0) continue;
                    pick = GunPick(b) ?? SupportPick(b) ?? BestPick(b);
                    pick = Bot.ElectrobotPick26(b, pick);
                }
                if (pick == null || pick == b.CurUnit || !ZBuildLists.InList(b.Type, b.BuildLevel, pick)) continue;
                if (!Spend()) break;
                if (Bot.Build26(b, pick))
                {
                    if (ZBuildLists.IsCannon(pick)) GunsBuilt++;
                    if (BuildLog.Count < 2000) BuildLog.Add(pick);
                }
            }
            PlaceStoredGuns();
        }

        bool CaptureCancel(ZObject b)
        {
            bool did = false;
            if (b.Queue.Count > 0 && Available && Spend() && Bot.CancelLast26(b)) did = true;
            if (b.Building && TicksLeft(b) > BusyTicks && Available && Spend() && Bot.StopBuild26(b)) did = true;
            if (did) { CaptureCancels++; Bot.Log.Add($"{W.Time:F0}s {Team} 2026 {b.Type}#{b.Id}: capture about to happen, build stopped"); }
            return did;
        }

        /// <summary>Support first, when no enemy is near the producer: one APC (after 75 s, beside a robot factory of level 2 or more, once per
        /// 45 s window, 30 %); one crane when a crane job is within 540 px.</summary>
        string SupportPick(ZObject b)
        {
            if (NearestEnemy(b, 400) != null) return null;
            // round 4: one APC as soon as there are robots to carry (4 robot squads of ours, at least one of a kind that boards it), after 75 s;
            // was a 30 % roll per 45 s beside a level 2 robot factory, which never came up in 60 matches
            if (BuildApc && ZBuildLists.InList(b.Type, b.BuildLevel, "apc") && now >= ApcAfterTicks && ArmyCount("apc") == 0 && !Building("apc") && CarryRobots(out int boarders) >= ApcRobots && boarders > 0)
                return "apc";
            if (ZBuildLists.InList(b.Type, b.BuildLevel, "crane") && ArmyCount("crane") == 0 && !Building("crane"))
                for (int i = 0; i < craneJobs.Count; i++) if (Within(craneJobs[i], b, 540)) return "crane";
            return null;
        }

        public const int ApcRobots = 4;
        /// <summary>Round 4 switch, ON: the APC rule above and the support build kept to its end. Off = round 3's play exactly (its APC roll
        /// never came up). Harness, 60 matches: ON 21 of 60 (APC built in 15 matches); round 3 (= OFF) 25 of 60.</summary>
        public static readonly bool BuildApc = true;

        /// <summary>Own robot squads (not the hero, Evil Zod or the Electrobot); boarders = those of a kind that boards an APC.</summary>
        int CarryRobots(out int boarders)
        {
            int n = 0; boarders = 0;
            for (int i = 0; i < ownArmy.Count; i++)
            {
                var o = ownArmy[i];
                if (o.Kind != ZKind.Robot) continue;
                var k = KindOf(o);
                if (k == K26.Hero || k == K26.EvilZod || k == K26.Electrobot || k == K26.None) continue;
                n++;
                if (k == K26.Sniper || k == K26.Pyro || k == K26.Laser) boarders++;
            }
            return n;
        }

        /// <summary>The best value per build time for this producer: value x 1000 / sqrt(seconds) when no enemy is near, / seconds when one
        /// is (fast units then); mixed by the enemy's vehicle share, never too much of one type, no flip-flop.</summary>
        string BestPick(ZObject b)
        {
            var list = ZBuildLists.For(b.Type, b.BuildLevel);
            var near = NearestEnemy(b, 400);
            string best = null; long bs = -1;
            int v = enemyVehicleShare;
            for (int i = 0; i < list.Count; i++)
            {
                string t = list[i];
                if (ZBuildLists.IsCannon(t) || t == ZElectro.Type) continue;               // guns: GunPick; the Electrobot: the DV46 claim
                var k = KindOf(t);
                if (k == K26.Apc || k == K26.Crane || k == K26.None) continue;              // support: SupportPick
                long val = ValueOf(t); if (val <= 0) continue;
                int bsec = BuildSeconds(t);
                long sc = near != null ? val * 1000 / bsec : val * 1000000 / Math.Max(1, ISqrt((long)bsec * 1000000));
                if (k == K26.Grunt || k == K26.Psycho) sc = sc * 650 / 1000;
                if (near != null)
                {
                    var su = W.S.Unit(t);
                    if (MissileType(t) && near.Kind != ZKind.Robot) sc = sc * 1160 / 1000;
                    if (su != null && su.attack_radius > near.AttackRadius) sc = sc * 1200 / 1000;
                }
                if (t == b.CurUnit) sc = sc * 1120 / 1000;
                if (AntiVehicle(k)) sc = sc * (1000 + v / 2) / 1000;
                if (AntiRobot(k)) sc = sc * (1000 + (1000 - v) / 2) / 1000;
                if (armyTotal >= 5 && ArmyCount(t) * 1000 > armyTotal * 400) sc = sc * 700 / 1000;
                if (sc > bs) { bs = sc; best = t; }
            }
            return best;
        }

        // ------------------------------------------------------------------ guns (1.15)
        static readonly int[] TowerX = { 16, 112, 16, 112 }, TowerY = { 0, 0, 48, 48 };

        bool AnyStoredGun()
        {
            for (int i = 0; i < producers.Count; i++) if (producers[i].StoredCannons.Count > 0) return true;
            return false;
        }

        bool FreeTowerSpot(ZObject fort, out int tx, out int ty)
        {
            tx = ty = 0;
            if (fort == null || !fort.IsFort || fort.Destroyed) return false;
            for (int i = 0; i < 4; i++)
            {
                tx = (fort.LocX + TowerX[i]) >> 4; ty = (fort.LocY + TowerY[i]) >> 4;
                if (W.CannonPlacable(fort, tx, ty)) return true;
            }
            return false;
        }

        /// <summary>This producer's zone is a frontier: an enemy zone touches it and an armed enemy was inside it in the last 60 s.</summary>
        bool Frontier(ZObject b, out ZZone enemyZone)
        {
            enemyZone = null;
            var z = W.ZoneOf(b); if (z == null) return false;
            int zi = W.Zones.IndexOf(z);
            if (zi < 0 || zi >= zoneEnemyTick.Length || now - zoneEnemyTick[zi] > FrontierMemoryTicks) return false;
            for (int i = 0; i < W.Zones.Count; i++)
            {
                var o = W.Zones[i];
                if (o == z || o.Owner == Team || o.Owner == Team.Neutral) continue;
                if (o.X > z.X + z.W + 16 || z.X > o.X + o.W + 16 || o.Y > z.Y + z.H + 16 || z.Y > o.Y + o.H + 16) continue;
                enemyZone = o; return true;
            }
            return false;
        }

        int GroundGunsIn(ZZone z)
        {
            int n = 0;
            for (int i = 0; i < ownArmy.Count; i++) { var c = ownArmy[i]; if (c.Kind == ZKind.Cannon && c.Ejectable && z.Contains(c.CenterX, c.CenterY)) n++; }
            return n;
        }

        string FirstInList(ZObject b, params string[] types)
        {
            for (int i = 0; i < types.Length; i++) if (ZBuildLists.InList(b.Type, b.BuildLevel, types[i])) return types[i];
            return null;
        }

        /// <summary>A gun only when it has a spot: a free tower spot of its fort (howitzer, else missile cannon, else gun; 2 at most, from
        /// 5:00), or a frontier factory zone (gatling against robots, gun against vehicles; 2 per zone). One in the store at a time.</summary>
        string GunPick(ZObject b)
        {
            if (now < gunsPausedUntil || AnyStoredGun() || W.CannonsInZone(b) >= ZObject.MAX_STORED_CANNONS) return null;
            if (b.IsFort && now >= TowerFromTicks && towerGunsPlaced < TowerGunsMax && FreeTowerSpot(b, out _, out _))
            {
                var g = FirstInList(b, "howitzer", "missile_cannon", "gun");
                if (g != null) return g;
            }
            if (!b.IsFort && NearestEnemy(b, 300) == null && Frontier(b, out _))
            {
                var z = W.ZoneOf(b);
                if (z != null && GroundGunsIn(z) < ZoneGunsMax)
                    return enemyVehicleShare < 500 ? FirstInList(b, "gatling", "gun") : FirstInList(b, "gun", "gatling");
            }
            return null;
        }

        void PlaceStoredGuns()
        {
            bool stored = false;
            for (int i = 0; i < producers.Count; i++)
            {
                var b = producers[i];
                if (b.StoredCannons.Count == 0 || b.Destroyed) continue;
                stored = true;
                if (!Available) return;
                string type = b.StoredCannons[0];
                int tx = 0, ty = 0;
                bool tower = b.IsFort && type != "gatling" && FreeTowerSpot(b, out tx, out ty);
                if (!tower && !ZoneSpot(b, out tx, out ty)) continue;
                if (!Spend()) return;
                if (Bot.Place26(b, tx, ty)) { GunsPlaced++; if (tower) { TowerGunsPlaced++; towerGunsPlaced++; } gunStuckSince = -1; }
            }
            if (!stored) { gunStuckSince = -1; return; }
            if (gunStuckSince < 0) gunStuckSince = now;
            else if (now - gunStuckSince > GunStuckTicks) { gunsPausedUntil = now + GunPauseTicks; gunStuckSince = -1; }
        }

        /// <summary>The zone tile nearest the enemy side that takes a gun, 3 tiles or more inside the zone's edge.</summary>
        bool ZoneSpot(ZObject b, out int tx, out int ty)
        {
            tx = ty = 0;
            var z = W.ZoneOf(b); if (z == null) return false;
            int ax = z.X + z.W / 2, ay = z.Y + z.H / 2;
            if (Frontier(b, out var ez) && ez != null) { ax = ez.X + ez.W / 2; ay = ez.Y + ez.H / 2; }
            int x0 = (z.X >> 4) + 3, y0 = (z.Y >> 4) + 3, x1 = ((z.X + z.W) >> 4) - 5, y1 = ((z.Y + z.H) >> 4) - 5;
            long bd = long.MaxValue; bool found = false;
            for (int y = y0; y <= y1; y += 2)
                for (int x = x0; x <= x1; x += 2)
                {
                    long d = D2(x * 16 + 16, y * 16 + 16, ax, ay);
                    if (d >= bd || !W.CannonPlacable(b, x, y)) continue;
                    bd = d; tx = x; ty = y; found = true;
                }
            return found;
        }
    }
}

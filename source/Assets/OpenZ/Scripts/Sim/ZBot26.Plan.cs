using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                        
                                                                                                                                            
                  
    public sealed partial class ZBot26
    {
        public const int HomeThreatPx = 360, DefendPx = 600, AssaultPx = 820, AssaultDefPx = 430, GateRushPx = 420;
        public const int AssaultLeadTicks = 1100, AssaultHoldTicks = 900, AssaultGapTicks = 1000, EarlyRushTicks = 30000;

        // ------------------------------------------------------------------ defence (1.6)
        ZObject homeThreat; int committed; long homeUrgency;
        readonly List<int> cancelProducers = new List<int>();
        readonly Dictionary<int, long> lastSeenD2 = new Dictionary<int, long>();
        readonly List<int> lastSeenIds = new List<int>();

                                                                                                                  
        long Urgency(ZObject e, ZObject b, bool moving)
        {
            long entry = Travel(e, b.CenterX, b.CenterY);
            long u = 1000L * 1000 / (1000 + entry * 1000 / 1200);
            u += F(e) * 2800 / Math.Max(1, (long)b.MaxHealth);                    // its fire per second x 28 / the building's hit points, per mille
            if (e.AttackObject == b) u += 1000;
            if (moving) u = u * 1200 / 1000;
            return u;
        }

                                                                                                                                          
        public const int FortThreatPx = 1100, FortDefendPx = 700, FortDefendersMax = 6;
        /// <summary>Round 4 switch, OFF: the all-in answer to an enemy ordered into our fort (FortDefendAct). Measured on the harness it cost
        /// more than it saved: L17 as blue 3 of 5 without it, 1 of 5 with it (also with 500 px / 3 defenders), and L16 as red stayed 0 of 5
        /// (the entering tank comes from far; the few units within 700 px of the fort do not stop it). Kept in the code for a later fix.</summary>
        public static readonly bool FortEntryAllIn = false;
        /// <summary>Enemy units going into one of our forts (this turn), and the fort each goes for (same index): the all-in defence.</summary>
        readonly List<ZObject> fortThreats = new List<ZObject>(), fortThreatFort = new List<ZObject>();

        /// <summary>The own fort enemy e goes for. entry = it is ordered to enter that fort (the classic DV60 rush): the all-in defence.
        /// Otherwise its order point lies in that fort's zone (not used for the defence: round 4 pass 1 counted every enemy in or ordered into
        /// the zone, the army stayed home, defends 39 -> 212 and objectives 92 -> 23 on L18 seed 2, and it won less). Null: none.</summary>
        ZObject FortTarget(ZObject e, out bool entry)
        {
            entry = false;
            if (!e.IsMobile || e.IsFortDefender) return null;
            ZObject zoneFort = null;
            for (int i = 0; i < ownForts.Count; i++)
            {
                var f = ownForts[i];
                if (e.Waypoints.Count == 0) continue;
                var wp = e.Waypoints[0];
                if (wp.mode == WpMode.EnterFort && wp.refId == f.Id) { entry = true; return f; }
                var z = W.ZoneOf(f);
                if (zoneFort == null && z != null && z.Contains(wp.x, wp.y)) zoneFort = f;
            }
            return zoneFort;
        }

        bool IsFortThreat(ZObject t) { for (int i = 0; i < fortThreats.Count; i++) if (fortThreats[i] == t) return true; return false; }

        /// <summary>All in against an enemy going into our fort: every armed unit within 700 px of that fort (or with it nearly in range)
        /// attacks the nearest such enemy it can hit, 6 at most on one, whatever the odds; no withdrawal while at it.</summary>
        bool FortDefendAct(ZObject u, UState s)
        {
            if (F(u) <= 0) return false;
            ZObject best = null; long bd = long.MaxValue;
            for (int i = 0; i < fortThreats.Count; i++)
            {
                var t = fortThreats[i]; var f = fortThreatFort[i];
                if (!Alive(t) || !u.CanAttackObject(t) || !Within(t, f, FortThreatPx)) continue;
                if (!Within(u, f, FortDefendPx) && !Within(u, t, u.AttackRadius + 96)) continue;
                long d = D2(u, t);
                if (d < bd) { bd = d; best = t; }
            }
            if (best == null) return false;
            if (AttackingTarget(u, best)) { s.withdrawUntil = 0; return true; }        // keeps at it
            int n = 0;
            for (int i = 0; i < ownArmy.Count; i++) if (ownArmy[i] != u && ownArmy[i].IsMobile && AttackingTarget(ownArmy[i], best)) n++;
            if (n >= FortDefendersMax) return false;
            if (!Reach(u, best.CenterX, best.CenterY, 2)) return false;
            if (!Order(u, Wp(WpMode.Attack, best))) return true;
            s.withdrawUntil = 0; s.mission = Mission.None;
            Defends++; FortDefends++;
            return true;
        }

        void Defence()
        {
            homeThreat = null; committed = 0; homeUrgency = 0; cancelProducers.Clear();
            fortThreats.Clear(); fortThreatFort.Clear();
            ZObject zoneThreat = null; long zoneUrg = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                var ft = FortTarget(e, out bool entry);
                if (FortEntryAllIn && ft != null && entry && Within(e, ft, FortThreatPx))
                {   // only the entry counts, and it stays out of homeUrgency (an order point in the fort's zone as a home threat kept the army
                    // home, and the +2000 urgency stopped every assault and gate rush while it lasted: L17 as blue 4 of 5 -> 0-1 of 5)
                    fortThreats.Add(e); fortThreatFort.Add(ft);
                }
                if (e.IsFortDefender || F(e) <= 0) continue;
                long d2Home = homeFort != null ? D2(e, homeFort) : long.MaxValue;
                bool moving = lastSeenD2.TryGetValue(e.Id, out long was) && d2Home < was;
                if (homeFort != null && (d2Home <= Sq(HomeThreatPx) || e.AttackObject == homeFort || (moving && d2Home <= Sq(HomeThreatPx * 2))))
                {
                    long u = Urgency(e, homeFort, moving);
                    if (u > homeUrgency) { homeUrgency = u; homeThreat = e; }
                }
                // a zone that holds a factory, repair station or radar of ours (our only radar and a busy station first)
                for (int k = 0; k < ownBuildings.Count; k++)
                {
                    var b = ownBuildings[k];
                    if (b.IsFort || b.Destroyed || b.IsBridge) continue;
                    var z = W.ZoneOf(b); if (z == null || !z.Contains(e.CenterX, e.CenterY)) continue;
                    long u = Urgency(e, b, moving) / 2;
                    if (b.Type == "radar" || (b.Type == "repair" && b.RepairingUnit)) u = u * 3 / 2;
                    if (u > zoneUrg) { zoneUrg = u; zoneThreat = e; }
                }
            }
            if (homeThreat == null && zoneThreat != null) { homeThreat = zoneThreat; homeUrgency = zoneUrg; }
            if (homeThreat != null) committed = (int)Math.Min(DefendersMax, 1 + homeUrgency / 1000);
            // remember where each enemy stood (closing in or not), by its own id list
            for (int i = lastSeenIds.Count - 1; i >= 0; i--) { var o = W.Get(lastSeenIds[i]); if (o == null || !Alive(o)) { lastSeenD2.Remove(lastSeenIds[i]); lastSeenIds.RemoveAt(i); } }
            if (homeFort != null)
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (!lastSeenD2.ContainsKey(e.Id)) lastSeenIds.Add(e.Id);
                    lastSeenD2[e.Id] = D2(e, homeFort);
                }
            CaptureWatch();
        }

        /// <summary>A capture about to happen: an enemy reaches a producer's zone flag within 7 s and no friend in range wins that fight.</summary>
        void CaptureWatch()
        {
            for (int p = 0; p < producers.Count; p++)
            {
                var b = producers[p];
                if (b.IsFort || b.Destroyed) continue;
                var z = W.ZoneOf(b); var f = z?.Flag;
                if (f == null || f.Owner != Team) continue;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (!e.IsMobile || e.IsFortDefender || !Within(e, f, 400)) continue;
                    if (Travel(e, f.CenterX, f.CenterY) > 700) continue;
                    bool held = false;
                    for (int k = 0; k < ownArmy.Count && !held; k++)
                    {
                        var o = ownArmy[k];
                        if (Within(o, e, o.AttackRadius + 8) && X(o, e) > 1200) held = true;
                    }
                    if (held) continue;
                    if (Roll((int)(now / 500), b.Id, 7) < CaptureCancelRoll) cancelProducers.Add(b.Id);
                    break;
                }
            }
        }

        bool DefendAct(ZObject u, UState s)
        {
            var t = homeThreat;
            if (t == null || !Alive(t) || F(u) <= 0) return false;
            var anchor = homeFort ?? t;
            if (!Within(u, anchor, DefendPx) && !Within(u, t, DefendPx)) return false;
            if (AttackingTarget(u, t)) return true;
            int n = 0;
            for (int i = 0; i < ownArmy.Count; i++) if (ownArmy[i] != u && ownArmy[i].IsMobile && AttackingTarget(ownArmy[i], t)) n++;
            if (n >= committed || !u.CanAttackObject(t) || E(u, t) < EngageAt) return false;
            if (Order(u, Wp(WpMode.Attack, t))) Defends++;
            return true;
        }

        // ------------------------------------------------------------------ objectives for idle units (1.7) and groups (1.8)
        /// <summary>How much a flag's zone is worth: 10, +13 + 2 x level per producer in it, +6 a repair station or radar, +5 a bridge.</summary>
        int Importance(ZObject flag)
        {
            int imp = 10;
            foreach (var b in flag.LinkedObjects)
            {
                if (b == null) continue;
                if (b.IsProducer) imp += 13 + 2 * b.Level;
                else if (b.Type == "repair" || b.Type == "radar") imp += 6;
                else if (b.IsBridge) imp += 5;
            }
            return imp;
        }

        long Near(long score, ZObject u, int x, int y)
        {
            int d = Dist(u.CenterX, u.CenterY, x, y), per = Math.Max(90, u.MoveSpeed * 7);
            return score * 1000 * 1000 / (1000 + (long)d * 1000 / per);
        }

        bool EnemyNear(int x, int y, int r)
        {
            for (int i = 0; i < enemies.Count; i++) { var e = enemies[i]; if (F(e) > 0 && D2(e.CenterX, e.CenterY, x, y) <= Sq(r)) return true; }
            return false;
        }

        /// <summary>An enemy near (x, y) that u would not commit to.</summary>
        bool BadEnemyNear(ZObject u, int x, int y, int r)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (F(e) <= 0 || D2(e.CenterX, e.CenterY, x, y) > Sq(r)) continue;
                if (!u.CanAttackObject(e) || E(u, e) < EngageAt) return true;
            }
            return false;
        }

        void Objective(ZObject u, UState s)
        {
            ZObject best = null; WpMode mode = WpMode.None; long bs = 0;
            var k = KindOf(u);
            bool robot = u.Kind == ZKind.Robot;
            void Take(ZObject t, WpMode m, long baseScore)
            {
                long sc = Near(baseScore, u, t.CenterX, t.CenterY);
                if (sc > bs) { bs = sc; best = t; mode = m; }
            }
            // foreign flags
            foreach (var f in W.Flags)
            {
                if (f.Owner == Team || Claimed(f.Id) || !Present(f)) continue;
                long b0 = 64 + Importance(f) + (k == K26.Jeep ? 10 : 0) + (Bot.HoverFlag(u, f) ? 48 : 0);
                if (Near(b0, u, f.CenterX, f.CenterY) <= bs) continue;
                if (BadEnemyNear(u, f.CenterX, f.CenterY, 240) || !Reach(u, f.CenterX, f.CenterY, 2)) continue;
                Take(f, WpMode.Move, b0);
            }
            if (robot && !u.NoAutoEnter && !u.IsHero)
            {
                for (int i = 0; i < empties.Count; i++)
                {
                    var v = empties[i];
                    if (Claimed(v.Id) || (v.Kind == ZKind.Cannon && !v.Ejectable) || EnemyRobotNear(v, 320)) continue;   // contested ones: the salvage plan
                    if (Near(79, u, v.CenterX, v.CenterY) <= bs || !Reach(u, v.CenterX, v.CenterY, 2)) continue;
                    Take(v, WpMode.Enter, 79);
                }
                if (k == K26.Sniper || k == K26.Pyro || k == K26.Laser)
                    for (int i = 0; i < ownArmy.Count; i++)
                    {
                        var a = ownArmy[i];
                        if (!a.IsApc || !a.CanTakePassengers(u) || !Within(u, a, 280) || Claimed(a.Id)) continue;
                        Take(a, WpMode.Enter, 52);
                    }
                if (u.CanPickupGrenades())
                    for (int i = 0; i < grenades.Count; i++)
                    {
                        var g = grenades[i];
                        if (Claimed(g.Id) || !Within(u, g, 340) || !Reach(u, g.CenterX, g.CenterY, 1)) continue;
                        Take(g, WpMode.PickupGrenades, 67);
                    }
            }
            if (u.Kind == ZKind.Vehicle && u.CanBeRepaired() && (long)u.Health * 1000 < (long)u.MaxHealth * 720)
                for (int i = 0; i < ownRepair.Count; i++)
                {
                    var st = ownRepair[i];
                    if (!st.CanRepairUnit(Team) || st.RepairingUnit || EnemyNear(st.CenterX, st.CenterY, 240)) continue;
                    if (!st.GetRepairEntrance(out int ex, out int ey) || !Reach(u, ex, ey, 2)) continue;
                    Take(st, WpMode.UnitRepair, 190L * (u.MaxHealth - u.Health) / Math.Max(1, u.MaxHealth));
                }
            if (k == K26.Crane)
                for (int i = 0; i < craneJobs.Count; i++)
                {
                    var j = craneJobs[i];
                    if (Claimed(j.Id) || EnemyNear(j.CenterX, j.CenterY, 240)) continue;
                    if (!j.GetCraneEntrance(out int cx, out int cy, out int cx2, out int cy2)) continue;
                    if (!Reach(u, cx, cy, 2) && !Reach(u, cx2, cy2, 2)) continue;
                    Take(j, WpMode.CraneRepair, 55);
                }
            if (u.AttackRadius >= 175 && !EnemyNear(u.CenterX, u.CenterY, 300))
                for (int i = 0; i < enemyProducers.Count; i++)
                {
                    var b = enemyProducers[i];
                    if (!u.CanAttackObject(b)) continue;
                    Take(b, WpMode.Attack, 42);
                }
            if (best == null) return;                                                  // nothing to do: it stays (no fog, no scouting)
            var wp = Wp(mode, best, mode != WpMode.UnitRepair && mode != WpMode.CraneRepair);
            List<ZObject> group = mode == WpMode.Move ? Group(u, best.CenterX, best.CenterY) : null;
            if (!OrderGroup(u, wp, group)) return;
            ObjectiveOrders++;
            if (mode == WpMode.UnitRepair) { RepairOrders++; SetMission(s, Mission.Repair, best.Id, now + 6000); }
            if (mode == WpMode.CraneRepair) { CraneOrders++; SetMission(s, Mission.Crane, best.Id, now + 9000); }
            if (mode == WpMode.Enter && best.IsApc) ApcBoards++;
        }

        bool EnemyRobotNear(ZObject v, int r)
        {
            for (int i = 0; i < enemies.Count; i++) { var e = enemies[i]; if (e.IsRobot && !e.IsFortDefender && Within(e, v, r)) return true; }
            return false;
        }

        readonly List<ZObject> groupBuf = new List<ZObject>();

        /// <summary>Up to 2 more idle units of the same kind (robots with robots, vehicles with vehicles) within 100 px of u that reach (x, y).</summary>
        List<ZObject> Group(ZObject u, int x, int y)
        {
            groupBuf.Clear();
            for (int i = 0; i < own.Count && groupBuf.Count < GroupMax - 1; i++)
            {
                var o = own[i];
                if (o == u || o.Kind != u.Kind || !Idle(o) || !Within(o, u, 100)) continue;
                var so = State(o);
                if (OnMission(so) || now < so.withdrawUntil || so.iceHeld) continue;
                if (!Reach(o, x, y, 2)) continue;
                groupBuf.Add(o);
            }
            return groupBuf;
        }

        // ------------------------------------------------------------------ strategy and attack timing (1.9)
        long force = 1000, build = 1000, land = 1000, forts = 1000, strategic = 1000, fc1 = 1000, fc2 = 1000, fc3 = 1000;
        long behindSince = -1;
        bool desperate;
        readonly long[] landHist = new long[7]; int landN;
        int assaultFortId = -1; long assaultArrival, assaultHold, nextAssaultPick;

        public long StrategicRatio => strategic;
        /// <summary>The force forecasts per mille at 1/3, 2/3 and 3/3 of the 90 s horizon (reports).</summary>
        public long Forecast1 => fc1;
        public long Forecast2 => fc2;
        public long Forecast3 => fc3;
        public bool Desperate => desperate;

        static long Ratio(long a, long b) => Math.Min(3000, a * 1000 / Math.Max(1, b));

                                                                                                                                                     
        long Output(bool ours)
        {
            long sum = 0;
            var list = ours ? producers : enemyProducers;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i]; if (b.Destroyed) continue;
                string t;
                if (ours) { t = b.Building && b.CurUnit != null ? b.CurUnit : null; if (t == null) { var l = ZBuildLists.For(b); t = l.Count > 0 ? l[0] : null; } }
                else t = b.Type == "robot_factory" ? "tough" : "light";
                if (t == null || ZBuildLists.IsCannon(t)) continue;
                sum += PowerOf(t) * 90 / BuildSeconds(t);
            }
            if (!ours) for (int i = 0; i < enemyForts.Count; i++) sum += PowerOf("light") * 90 / BuildSeconds("light");
            return sum;
        }

        long FlagLand(Team t) { long s = 0; foreach (var f in W.Flags) if (f.Owner == t) s += Importance(f); return s; }

        void Strategy()
        {
            long myP = 0, enP = 0;
            for (int i = 0; i < ownArmy.Count; i++) myP += P(ownArmy[i]);
            for (int i = 0; i < enemies.Count; i++) enP += P(enemies[i]);
            long myO = Output(true), enO = Output(false);
            long enemyLand = 0; foreach (var f in W.Flags) if (IsEnemy(f)) enemyLand += Importance(f);
            force = Ratio(myP, enP); build = Ratio(myO, enO); land = Ratio(FlagLand(Team), enemyLand); forts = Ratio(ownForts.Count, enemyForts.Count);
            strategic = (400 * force + 250 * build + 200 * land + 150 * forts) / 1000;
            fc1 = Ratio(myP + myO / 3, enP + enO / 3); fc2 = Ratio(myP + myO * 2 / 3, enP + enO * 2 / 3); fc3 = Ratio(myP + myO, enP + enO);
            bool behind = force < 800 && build < 700 && fc2 < 800;
            if (behind) { if (behindSince < 0) behindSince = now; } else behindSince = -1;
            long land30 = landN >= 6 ? landHist[(landN - 6) % landHist.Length] : land;
            landHist[landN % landHist.Length] = land; landN++;
            desperate = (behindSince >= 0 && now - behindSince >= 3000)
                        || (land < 750 && land * 10 < land30 * 9 && fc2 < 850)
                        || (homeUrgency > 2000 && fc1 < 850);
            PickAssault();
        }

        /// <summary>Own units that may join a fort assault: moving, health over a third, speed 9 or more (never the missile launcher or the crane).</summary>
        bool AssaultUnit(ZObject u)
        {
            var k = KindOf(u);
            if (k == K26.Mlrs || k == K26.Crane || F(u) <= 0 || u.MoveSpeed < 9) return false;
            return (long)u.Health * 3 > u.MaxHealth;
        }

        // 1.7: On large maps the winning side can run out of objectives while its slow army
        // waits outside the assault radius. Require a sustained, uncontested lead and an idle
        // army before looking farther afield. Use the same entry, routing and click limits.
        long quietSince = -1;
        int quietActions;
        bool reliefAssault;

        bool StalledAdvance()
        {
            bool quiet = ZWorld.BotFinishDeviation && now >= EarlyRushTicks && !desperate &&
                         strategic >= 2200 && force >= 2200 && homeUrgency == 0 &&
                         own.Count >= 6 && enemyForts.Count == 1 && W.Flags.Count > 0;
            if (quiet)
            {
                int held = 0;
                foreach (var flag in W.Flags) if (flag.Owner == Team) held++;
                quiet = held * 4 >= W.Flags.Count * 3;
            }
            if (quiet)
                for (int i = 0; i < own.Count; i++)
                    if (!Idle(own[i])) { quiet = false; break; }
            if (!quiet) { quietSince = -1; return false; }
            if (quietSince < 0 || Actions != quietActions) { quietActions = Actions; quietSince = now; }
            return now - quietSince >= 4 * StrategyTicks;
        }

        void PickAssault()
        {
            bool advance = StalledAdvance();
            if (assaultFortId >= 0 && now <= assaultHold) return;
            if (assaultFortId >= 0) { assaultFortId = -1; nextAssaultPick = now + AssaultGapTicks; }
            if (now < nextAssaultPick || homeUrgency > 1500) return;
            if (now < EarlyRushTicks && !desperate) return;                               // never an early rush unless desperate
            ZObject best = null; long bestOpp = desperate ? 750 : 1450;
            for (int i = 0; i < enemyForts.Count; i++)
            {
                var g = enemyForts[i];
                if (!g.CanEnterFort(Team)) continue;
                long def = 0;
                for (int k = 0; k < enemies.Count; k++)
                {
                    var e = enemies[k]; int d = Dist(e, g); if (d >= 625 || d > AssaultDefPx) continue;
                    def += P(e) * (625 - d) / 625;
                }
                if (ZWorld.FortGunDeviation) def += FortGunP();
                int gx = 0, gy = 0;
                if (advance && !g.GetCreationMovePoint(out gx, out gy)) continue;
                long att = 0; int fast = 0, ready = 0;
                for (int k = 0; k < own.Count; k++)
                {
                    var u = own[k];
                    if (!AssaultUnit(u)) continue;
                    if (advance)
                    {
                        var state = State(u);
                        if (OnMission(state) || state.iceHeld || now < state.withdrawUntil || !Reach(u, gx, gy, 2)) continue;
                        ready++;
                    }
                    else if (!Within(u, g, AssaultPx)) continue;
                    att += P(u); if (u.MoveSpeed >= 14) fast++;
                }
                if (advance ? ready < 6 : fast < (desperate ? 1 : 2)) continue;
                long opp = (att + 15) * 1000 / (def + 15);
                if (opp >= bestOpp) { bestOpp = opp; best = g; }
            }
            if (best == null) return;
            reliefAssault = advance;
            quietSince = -1;
            assaultFortId = best.Id; assaultArrival = now + AssaultLeadTicks; assaultHold = assaultArrival + AssaultHoldTicks; decoyDone = false;
            Assaults++;
            Bot.Log.Add($"{W.Time:F0}s {Team} 2026 assault on fort#{best.Id} at +11 s (strategic {strategic}, desperate {desperate})");
        }

        bool AssaultAct(ZObject u, UState s)
        {
            if (assaultFortId < 0 || now > assaultHold || homeUrgency > 1500) return false;
            var g = W.Get(assaultFortId);
            if (g == null || !g.CanEnterFort(Team) || !AssaultUnit(u)) return false;
            if (reliefAssault ? !Idle(u) || now < s.withdrawUntil || homeUrgency != 0 : !Within(u, g, AssaultPx)) return false;
            if (!g.GetCreationMovePoint(out int gx, out int gy)) return false;
            if (!Reach(u, gx, gy, 2)) return false;
            if (now + Travel(u, gx, gy) + 200 < assaultArrival) return true;              // waits: they arrive together
            var wp = Wp(WpMode.EnterFort, g);
            var group = Group(u, gx, gy);
            for (int i = group.Count - 1; i >= 0; i--) if (!AssaultUnit(group[i])) group.RemoveAt(i);
            if (!OrderGroup(u, wp, group)) return true;
            AssaultOrders++;
            SetMission(s, Mission.Assault, g.Id, assaultHold + 3000);
            for (int i = 0; i < group.Count; i++) SetMission(State(group[i]), Mission.Assault, g.Id, assaultHold + 3000);
            return true;
        }

        // ------------------------------------------------------------------ the decoy (1.10)
        bool decoyDone;

        void DecoyTurn()
        {
            if (assaultFortId < 0 || decoyDone || now < assaultArrival - 1000 || now > assaultArrival - 400) return;
            var g = W.Get(assaultFortId);
            if (g == null || !g.CanEnterFort(Team) || !g.GetCreationMovePoint(out int gx, out int gy)) return;
            ZObject def = null;
            for (int i = 0; i < enemies.Count; i++) { var e = enemies[i]; if (F(e) > 0 && !e.IsFortDefender && Within(e, g, 240)) { def = e; break; } }
            if (def == null) return;
            int near = 0;
            for (int i = 0; i < own.Count; i++) if (D2(own[i].CenterX, own[i].CenterY, gx, gy) <= Sq(500) && State(own[i]).mission == Mission.Assault) near++;
            if (near < 3) return;
            for (int i = 0; i < own.Count; i++)
            {
                var u = own[i]; var k = KindOf(u); var s = State(u);
                if (k != K26.Jeep && k != K26.Grunt && k != K26.Crane) continue;
                if (OnMission(s) || s.iceHeld || (long)u.Health * 100 < (long)u.MaxHealth * 66 || !Within(u, def, 400)) continue;                                                    
                if (k != K26.Crane && strategic < 800) continue;
                // 120 px to the side of the gate, inside the defender's range
                int vx = gx - g.CenterX, vy = gy - g.CenterY, l = Math.Max(1, Dist(gx, gy, g.CenterX, g.CenterY));
                int sgn = (u.Id & 1) == 0 ? 1 : -1;
                int px = gx + (-vy * sgn) * 120 / l, py = gy + (vx * sgn) * 120 / l;
                if (D2(px, py, def.CenterX, def.CenterY) > Sq(def.AttackRadius) || !Reach(u, px, py, 1)) continue;
                if (!Order(u, MoveWp(px, py, false))) return;
                SetMission(s, Mission.Decoy, g.Id, now + 1500);
                Decoys++; decoyDone = true;
                return;
            }
        }

        // ------------------------------------------------------------------ the gate rush (1.11)
        readonly List<int> rushFort = new List<int>(), rushUnit = new List<int>();
        readonly List<long> rushUntil = new List<long>();

        /// <summary>Expected damage on u's way into fort g: the roof defender's two shots and two grenades, the fort gun and tower guns while u is
        /// in their reach (the gate apron, within 64 px of the walls, is out of the fort gun's reach).</summary>
        long GateDamage(ZObject u, ZObject g)
        {
            long dmg = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e.IsFortDefender || !g.Contains(e.CenterX, e.CenterY)) continue;
                dmg += 2L * e.Damage + 2L * (long)Math.Round(W.S.grenade_damage * ZConst.MAX_UNIT_HEALTH, MidpointRounding.AwayFromZero);
            }
            int spd = Math.Max(1, u.MoveSpeed);
            long fgF = FortGunF();
            if (fgF > 0)
            {
                int d = Dist(u, g), half = Math.Max(g.WidthPix, g.HeightPix) / 2 + ZObject.FortGunMinEdgePx;
                int inReach = Math.Max(0, Math.Min(d, fortGunRange) - half);
                dmg += fgF * (inReach * 100L / spd) / 1000;
            }
            for (int i = 0; i < enemies.Count; i++)
            {
                var c = enemies[i];
                if (c.Kind != ZKind.Cannon || c.Ejectable || !Within(c, g, 200)) continue;   // a tower gun of that fort
                int d = Dist(u, c), inReach = Math.Max(0, Math.Min(d, c.AttackRadius) - 32);
                dmg += F(c) * (inReach * 100L / spd) / 1000;
            }
            return dmg;
        }

        void GateRush()
        {
            for (int i = rushFort.Count - 1; i >= 0; i--)
            {
                var u = W.Get(rushUnit[i]);
                if (now > rushUntil[i] || u == null || !Alive(u)) { rushFort.RemoveAt(i); rushUnit.RemoveAt(i); rushUntil.RemoveAt(i); }
            }
            if (homeUrgency > 1500) return;
            for (int f = 0; f < enemyForts.Count; f++)
            {
                var g = enemyForts[f];
                if (!g.CanEnterFort(Team) || rushFort.Contains(g.Id) || !g.GetCreationMovePoint(out int gx, out int gy)) continue;
                bool open = true;
                for (int i = 0; i < enemies.Count && open; i++)
                {
                    var e = enemies[i];
                    if (e.IsFortDefender || F(e) <= 0) continue;
                    int r = Math.Max(160, e.AttackRadius + 32);
                    if (D2(e.CenterX, e.CenterY, gx, gy) <= Sq(r) || Within(e, g, r)) open = false;
                }
                if (!open) continue;
                ZObject best = null; long bt = long.MaxValue;
                for (int i = 0; i < own.Count; i++)
                {
                    var u = own[i]; var s = State(u);
                    if (OnMission(s) || now < s.withdrawUntil || s.iceHeld || D2(u.CenterX, u.CenterY, gx, gy) > Sq(GateRushPx)) continue;
                    if (KindOf(u) == K26.Crane && strategic < 1000) continue;
                    long t = Travel(u, gx, gy);
                    if (t >= 4000 || t >= bt || !Reach(u, gx, gy, 2)) continue;
                    if (Hp(u) <= GateDamage(u, g)) continue;
                    bt = t; best = u;
                }
                if (best == null || !Order(best, Wp(WpMode.EnterFort, g))) continue;
                GateRushes++;
                SetMission(State(best), Mission.GateRush, g.Id, now + bt + 1500);
                rushFort.Add(g.Id); rushUnit.Add(best.Id); rushUntil.Add(now + bt + 1500);
                Bot.Log.Add($"{W.Time:F0}s {Team} 2026 gate rush: {best.Type}#{best.Id} into fort#{g.Id}");
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    /// <summary>
    /// DV214, the 2026 AI's fights, per unit (DESIGN 1.5): driver crossfire, withdrawal upkeep, the bad-fight check, the finish, the nearest
    /// enemy (commit with kiting, crossfire or a plain attack, or withdraw), the retreat move. Plain player orders only (MOVE, ATTACK, STOP).
    /// </summary>
    public sealed partial class ZBot26
    {
        public const int WithdrawTicks = 800, WithdrawMaxTicks = 4800, WithdrawMemoryTicks = 6000;
        public const int KiteEdgePx = 28, CrossfireHoldTicks = 2500, DriverCrossTicks = 600;

        /// <summary>The Bizon holds its course by rule (DV181), guns and the crane never fight: no retreat, no kiting for them.</summary>
        static bool CanRetreat(ZObject u)
        {
            var k = KindOf(u);
            return u.IsMobile && k != K26.Bizon && k != K26.Crane && F(u) > 0;
        }

        static bool SlowBig(ZObject u) { var k = KindOf(u); return k == K26.Heavy || k == K26.Mammoth; }

        bool AttackingTarget(ZObject u, ZObject t) =>
            u.AttackObject == t || (u.Waypoints.Count > 0 && u.Waypoints[0].mode == WpMode.Attack && u.Waypoints[0].refId == t.Id);

        /// <summary>Some other unit of ours fires at t now.</summary>
        bool FriendFiresAt(ZObject u, ZObject t)
        {
            for (int i = 0; i < ownArmy.Count; i++) if (ownArmy[i] != u && ownArmy[i].AttackObject == t) return true;
            return false;
        }

        /// <summary>u can open a gap from t: 5 % faster and no other equally fast enemy fires at it.</summary>
        bool CanOpenGap(ZObject u, ZObject t)
        {
            if (u.MoveSpeed * 100 < t.MoveSpeed * 105) return false;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e != t && e.AttackObject == u && e.MoveSpeed >= u.MoveSpeed) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ 1. driver crossfire (sniper / psycho squads)
        bool DriverCrossfire(ZObject u, UState s)
        {
            var k = KindOf(u);
            if (k != K26.Sniper && k != K26.Psycho) return false;
            ZObject best = null, partner = null; long bd = long.MaxValue;
            for (int i = 0; i < enemies.Count; i++)
            {
                var t = enemies[i];
                if (t.Kind != ZKind.Vehicle || t.Drivers.Count == 0 || !t.CanBeSnipedFlag) continue;
                var p = t.AttackObject;
                if (p == null || p.Owner != Team || p == u) continue;
                long d = D2(u, t);
                if (d > Sq(u.AttackRadius * 3) || d >= bd) continue;
                bd = d; best = t; partner = p;
            }
            if (best == null || !u.CanAttackObject(best)) return false;
            // a flank 120 degrees round the tank from the partner, at 0.85 of our range, out of every other enemy's reach
            int vx = partner.CenterX - best.CenterX, vy = partner.CenterY - best.CenterY;
            int vl = Math.Max(1, (int)ISqrt((long)vx * vx + (long)vy * vy));
            int r = u.AttackRadius * 85 / 100;
            for (int side = 0; side < 2; side++)
            {
                int sgn = ((u.Id + side) & 1) == 0 ? 1 : -1;
                long rx = (-500L * vx - sgn * 866L * vy) / 1000, ry = (sgn * 866L * vx - 500L * vy) / 1000;
                int px = best.CenterX + (int)(rx * r / vl), py = best.CenterY + (int)(ry * r / vl);
                if (!SafeFromOthers(px, py, best) || !Reach(u, px, py, 1)) continue;
                if (!Spend()) return true;
                var move = MoveWp(px, py, false);
                var atk = Wp(WpMode.Attack, best);
                if (Bot.Send26(u, move, atk)) { DriverCrossfires++; SetMission(s, Mission.DriverCross, best.Id, now + DriverCrossTicks); }
                return true;
            }
            return false;
        }

        bool SafeFromOthers(int x, int y, ZObject except)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i]; if (e == except || F(e) <= 0) continue;
                if (D2(x, y, e.CenterX, e.CenterY) <= Sq(e.AttackRadius + 16)) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ 2. withdrawal upkeep
        bool WithdrawUpkeep(ZObject u, UState s)
        {
            if (now >= s.withdrawUntil) return false;
            var t = W.Get(s.threatId);
            if (!Alive(t)) { s.withdrawUntil = 0; return false; }
            bool inRange = Within(u, t, u.AttackRadius);
            if ((inRange && FriendFiresAt(u, t) && E(u, t) >= ReengageAt) || !CanOpenGap(u, t))
            {
                s.withdrawUntil = 0;
                if (!AttackingTarget(u, t) && u.CanAttackObject(t)) Order(u, Wp(WpMode.Attack, t));
                return true;
            }
            return true;                                                              // keeps going
        }

        // ------------------------------------------------------------------ 3. bad fight check on its current target
        bool BadFight(ZObject u, UState s)
        {
            var t = u.AttackObject;
            if (t == null || !IsEnemy(t) || !Alive(t)) return false;
            if (IsFortThreat(t)) return false;                                        // round 4: never backs off an enemy going into our fort
            if (u.Kind == ZKind.Robot && t.Kind == ZKind.Vehicle && !Within(u, t, u.AttackRadius + 8) && t != homeThreat && enemyUnitCount > 3)
            {   // robots never chase a tank out of their own range (the bot's choice only); review fix: not the home threat (DefendAct) nor in the finish
                // (FinishAct): those two give that very order again, a stop / attack loop otherwise
                return Stop(u);
            }
            long e = E(u, t);
            if (e >= HoldAt) return false;
            return Withdraw(u, t, s);
        }

        /// <summary>Withdraw from threat t: three points 92 px away (straight back, 52 px to each side), the best reachable one; nobody: STOP.</summary>
        bool Withdraw(ZObject u, ZObject t, UState s)
        {
            if (!CanRetreat(u)) return false;
            if (SlowBig(u))
            {   // too slow to kite: only to repair, under 40 %
                if (u.Health * 100 >= u.MaxHealth * 40) return false;
                var st = NearestFreeStation(u);
                if (st == null) return false;
                if (Order(u, Wp(WpMode.UnitRepair, st, false))) { RepairOrders++; Retreats++; SetMission(s, Mission.Repair, st.Id, now + 6000); }
                return true;
            }
            int dx = u.CenterX - t.CenterX, dy = u.CenterY - t.CenterY;
            int l = Math.Max(1, Dist(u, t));
            int bx = dx * 92 / l, by = dy * 92 / l, sx = -dy * 52 / l, sy = dx * 52 / l;
            int bestX = 0, bestY = 0; long bestScore = long.MinValue;
            for (int c = 0; c < 3; c++)
            {
                int px = u.CenterX + bx + (c == 1 ? sx : c == 2 ? -sx : 0), py = u.CenterY + by + (c == 1 ? sy : c == 2 ? -sy : 0);
                if (!Reach(u, px, py, 1)) continue;
                long sc = D2(t.CenterX, t.CenterY, px, py) / 1000;
                if (homeFort != null) sc -= Dist(homeFort.CenterX, homeFort.CenterY, px, py) / 28;
                if (FriendNear(u, px, py, 72)) sc += 25;
                if (u.Kind != ZKind.Robot && RoadAt(px, py)) sc += 8;
                if (sc > bestScore) { bestScore = sc; bestX = px; bestY = py; }
            }
            if (bestScore == long.MinValue)
            {
                if (u.AttackObject != null) return Stop(u);
                return false;
            }
            long delay = WithdrawTicks;
            if (s.threatId == t.Id && now - s.lastWithdraw < WithdrawMemoryTicks) delay = Math.Min(WithdrawMaxTicks, Math.Max(WithdrawTicks, s.delay * 2));
            if (!Order(u, MoveWp(bestX, bestY, false))) return true;
            s.threatId = t.Id; s.delay = delay; s.withdrawUntil = now + delay; s.lastWithdraw = now; s.reengageHigh = true;
            Retreats++;
            return true;
        }

        bool FriendNear(ZObject u, int x, int y, int r)
        {
            for (int i = 0; i < ownArmy.Count; i++) { var f = ownArmy[i]; if (f != u && F(f) > 0 && D2(f.CenterX, f.CenterY, x, y) <= Sq(r)) return true; }
            return false;
        }

        bool RoadAt(int x, int y) => W.Map.ClassAt(x >> 4, y >> 4) == ZClass.Road;

        ZObject NearestFreeStation(ZObject u)
        {
            ZObject best = null; long bd = long.MaxValue;
            for (int i = 0; i < ownRepair.Count; i++)
            {
                var st = ownRepair[i];
                if (!st.CanRepairUnit(Team) || st.RepairingUnit) continue;
                if (!st.GetRepairEntrance(out int ex, out int ey) || !Reach(u, ex, ey, 2)) continue;
                long d = D2(u.CenterX, u.CenterY, ex, ey);
                if (d < bd) { bd = d; best = st; }
            }
            return best;
        }

        // ------------------------------------------------------------------ 6. finish: few enemies left
        bool FinishAct(ZObject u, UState s)
        {
            if (enemyUnitCount > 3 || F(u) <= 0) return false;
            ZObject best = null; long bt = long.MaxValue;
            for (int i = 0; i < enemies.Count; i++)
            {
                var t = enemies[i];
                if (t.IsFortDefender || !u.CanAttackObject(t)) continue;
                long f = FAgainst(u, t); if (f <= 0) continue;
                long kill = Travel(u, t.CenterX, t.CenterY) + Hp(t) * 1000 / f;
                if (kill >= 6000 || kill >= bt) continue;
                if (E(u, t) < 850) continue;
                bt = kill; best = t;
            }
            if (best != null)
            {
                if (AttackingTarget(u, best)) return true;
                if (Order(u, Wp(WpMode.Attack, best))) Finishes++;
                return true;
            }
            // explosives near an enemy fort: in, when the fire on the way stays under 65 % of our health
            if (!u.HasExplosives()) return false;
            for (int i = 0; i < enemyForts.Count; i++)
            {
                var g = enemyForts[i];
                if (!g.CanEnterFort(Team) || !Within(u, g, 360)) continue;
                if (GateDamage(u, g) * 100 >= Hp(u) * 65) continue;
                if (u.Waypoints.Count > 0 && u.Waypoints[0].mode == WpMode.EnterFort) return true;
                if (Order(u, Wp(WpMode.EnterFort, g))) Finishes++;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ 7. the nearest enemy
        bool NearestAct(ZObject u, UState s)
        {
            if (F(u) <= 0) return CraneDanger(u);
            int reach = Math.Max(180, u.AttackRadius + 96);
            ZObject best = null; long be = -1, bd = long.MaxValue;
            for (int i = 0; i < enemies.Count; i++)
            {
                var t = enemies[i];
                long d = D2(u, t);
                if (d > Sq(reach) || !u.CanAttackObject(t)) continue;
                if (t.IsFortDefender && !Within(u, t, u.AttackRadius)) continue;
                if (u.Kind == ZKind.Robot && t.Kind == ZKind.Vehicle && !Within(u, t, u.AttackRadius + 8)) continue;   // review fix: robots never chase a tank out of range (BadFight would STOP the same order next turn: a stop / attack loop every 0.45 s)
                long e = E(u, t);
                if (e > be || (e == be && d < bd)) { be = e; bd = d; best = t; }
            }
            if (best == null) return false;
            long need = s.reengageHigh && now - s.lastWithdraw < WithdrawMemoryTicks ? ReengageAt : EngageAt;
            if (be < need)
            {
                if (Within(u, best, best.AttackRadius + 48) && CanRetreat(u)) return Withdraw(u, best, s);
                return false;
            }
            s.reengageHigh = false;
            if (Kite(u, best)) return true;
            if (Crossfire(u, best, be, s)) return true;
            if (AttackingTarget(u, best)) return true;
            Order(u, Wp(WpMode.Attack, best));
            return true;
        }

        /// <summary>The crane leaves danger (no weapon): toward home when an armed enemy is within 200 px.</summary>
        bool CraneDanger(ZObject u)
        {
            if (KindOf(u) != K26.Crane || homeFort == null) return false;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (F(e) <= 0 || !Within(u, e, 200)) continue;
                if (Within(u, homeFort, 260)) return false;
                if (!homeFort.GetCreationMovePoint(out int gx, out int gy)) { gx = homeFort.CenterX; gy = homeFort.CenterY + homeFort.HeightPix / 2 + 32; }
                if (u.Waypoints.Count > 0 && u.Waypoints[0].mode == WpMode.Move && D2(u.Waypoints[0].x, u.Waypoints[0].y, gx, gy) < 64 * 64) return true;
                Order(u, MoveWp(gx, gy, false));
                return true;
            }
            return false;
        }

        /// <summary>Kiting: a unit 28 px or more out-ranging its enemy that can open a gap steps back while it reloads inside the enemy's
        /// range; a tank on rough ground beyond that range steps onto a road tile that keeps the distance.</summary>
        bool Kite(ZObject u, ZObject t)
        {
            if (!CanRetreat(u) || SlowBig(u) || u.AttackRadius - t.AttackRadius < KiteEdgePx || F(t) <= 0 || !CanOpenGap(u, t)) return false;
            int d = Dist(u, t);
            if (u.Bot26Reloading && d <= t.AttackRadius + 12)
            {
                int l = Math.Max(1, d), step = Math.Max(32, t.AttackRadius + 24 - d);
                int px = u.CenterX + (u.CenterX - t.CenterX) * step / l, py = u.CenterY + (u.CenterY - t.CenterY) * step / l;
                if (!Reach(u, px, py, 1)) return false;
                if (Order(u, MoveWp(px, py, false))) Kites++;
                return true;
            }
            if (u.Kind != ZKind.Robot && d > t.AttackRadius + 38 && !RoadAt(u.CenterX, u.CenterY))
            {
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        if (i == 0 && j == 0) continue;
                        int px = ((u.CenterX >> 4) + i) * 16 + 8, py = ((u.CenterY >> 4) + j) * 16 + 8;
                        if (!RoadAt(px, py)) continue;
                        long dd = D2(px, py, t.CenterX, t.CenterY);
                        if (dd <= Sq(t.AttackRadius + 20) || dd > Sq(u.AttackRadius + 20) || !Reach(u, px, py, 1)) continue;
                        if (Order(u, MoveWp(px, py, true))) Kites++;
                        return true;
                    }
            }
            return false;
        }

        /// <summary>Crossfire: a friend already fires at t and the odds are good: a fast unit moves to the side first.</summary>
        bool Crossfire(ZObject u, ZObject t, long e, UState s)
        {
            if (e <= 1100 || u.MoveSpeed < 12 || !FriendFiresAt(u, t)) return false;
            if (s.crossTargetId == t.Id && now - s.crossTick < CrossfireHoldTicks) return false;
            int vx = u.CenterX - t.CenterX, vy = u.CenterY - t.CenterY, l = Math.Max(1, Dist(u, t));
            int sgn = (u.Id & 1) == 0 ? 1 : -1, r = u.AttackRadius * 7 / 10;
            int sx = t.CenterX + (-vy * sgn) * r / l, sy = t.CenterY + (vx * sgn) * r / l;
            int px = (u.CenterX + sx) / 2, py = (u.CenterY + sy) / 2;
            if (D2(px, py, t.CenterX, t.CenterY) < Sq(t.AttackRadius * 65 / 100) || !Reach(u, px, py, 1)) return false;
            s.crossTargetId = t.Id; s.crossTick = now;
            if (Order(u, MoveWp(px, py, true))) Crossfires++;
            return true;
        }

        // ------------------------------------------------------------------ missions in progress
        void MissionUpkeep(ZObject u, UState s)
        {
            switch (s.mission)
            {
                case Mission.Guard:
                    if ((long)u.Health * 100 < s.missionHp * 90) { s.mission = Mission.None; return; }   // it got hurt: the guard ends
                    break;
                case Mission.Salvage: case Mission.Deny:
                {
                    var t = W.Get(s.missionTarget);
                    if (t == null || !Alive(t) || (s.mission == Mission.Salvage && !t.CanBeEntered())) s.mission = Mission.None;
                    break;
                }
                case Mission.Decoy:
                    if (u.Health * 100 < u.MaxHealth * 45 && CanRetreat(u)) { s.mission = Mission.None; if (homeFort != null) Order(u, MoveWp(homeFort.CenterX, homeFort.CenterY + 96, false)); }
                    break;
            }
            if (s.mission != Mission.None && Idle(u)) s.mission = Mission.None;     // the order is done
        }
    }
}

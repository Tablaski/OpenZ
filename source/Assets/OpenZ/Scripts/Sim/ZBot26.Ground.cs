using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    /// <summary>
    /// DV214, the 2026 AI's ground (DESIGN 1.3, 1.13, 1.16) and the APC's exits. Where each unit can go: one question for every unit, on its
    /// own grid as it is now (ZBot.Reaches26): lava is closed (L07, DV152: plain orders never send a robot in), a downed bridge is closed, water
    /// is open to robots and to the Bizon only, the computer's heavy tank and Mammoth keep off the ice crossings (L10, DV213). Travel time in
    /// whole ticks. The bridge trap: a missile unit drops a bridge with enemies on it (our rules kill every unit on a falling bridge). The ice
    /// queue (level 10): one medium-weight vehicle of ours per crossing at a time; the Bizon keeps away from slabs our vehicles are on.
    /// </summary>
    public sealed partial class ZBot26
    {
        readonly Dictionary<long, bool> reachCache = new Dictionary<long, bool>();

        /// <summary>A spot u can stand on lies within `tiles` of (x, y) on u's own grid as it is now (cached for one tactics turn).</summary>
        bool Reach(ZObject u, int x, int y, int tiles)
        {
            int mw = Math.Max(1, W.Map.width);
            long tile = (long)Clamp(y >> 4, 0, 1 << 13) * mw + Clamp(x >> 4, 0, mw - 1);
            long key = ((long)u.Id << 34) | (tile << 4) | (long)(tiles & 15);
            if (reachCache.TryGetValue(key, out bool r)) return r;
            r = Bot.Reaches26(u, x, y, tiles);
            reachCache[key] = r;
            return r;
        }

        /// <summary>Tile speed per mille: road 1689, water 700, everything else 1000.</summary>
        int TileMille(int x, int y)
        {
            switch (W.Map.ClassAt(x >> 4, y >> 4))
            {
                case ZClass.Road: return 1689;
                case ZClass.Water: return 700;
            }
            return 1000;
        }

        /// <summary>Travel time of u to (x, y) in ticks: dist x 100 x way / (speed x ground); way 1000 on a straight line, else 1650.</summary>
        long Travel(ZObject u, int x, int y)
        {
            int d = Dist(u.CenterX, u.CenterY, x, y);
            int spd = Math.Max(1, u.MoveSpeed);
            int way = 1650;
            if (d <= 800)
            {
                bool robot = u.Kind == ZKind.Robot;
                using (W.Path.Kind(robot ? ZPathFinder.GridZod : W.GridKindOf(u)))
                    if (W.Path.DirectPathPossible(u.CenterX, u.CenterY, x, y, robot, u.HasExplosives())) way = 1000;
            }
            int mx = (u.CenterX + x) / 2, my = (u.CenterY + y) / 2;
            long ground = (TileMille(u.CenterX, u.CenterY) + 2 * TileMille(mx, my) + TileMille(x, y)) / 4;
            return (long)d * 100 * way / ((long)spd * Math.Max(1L, ground));
        }

        static long BoxD2(int x, int y, int x0, int y0, int x1, int y1)
        {
            long dx = x < x0 ? x0 - x : x > x1 ? x - x1 : 0, dy = y < y0 ? y0 - y : y > y1 ? y - y1 : 0;
            return dx * dx + dy * dy;
        }

        // ------------------------------------------------------------------ the bridge trap (1.13)
        int preShotUnit = -1, preShotBridge = -1, preShotHp;
        long preShotUntil;

        /// <summary>Every tick: a pre-shot order is stopped after its one shot, so the next shot drops the bridge under the enemy.</summary>
        void BridgeUpkeep()
        {
            if (preShotUnit < 0) return;
            var u = W.Get(preShotUnit); var b = W.Get(preShotBridge);
            if (u == null || b == null || !Alive(u) || b.Destroyed || now > preShotUntil) { preShotUnit = -1; return; }
            if (b.Health >= preShotHp) return;
            if (!Available) return;                                                   // no click left this tick: the next tick
            Stop(u);
            preShotUnit = -1;
        }

        void DeckCount(ZObject b, out int ours, out int theirs)
        {
            ours = theirs = 0;
            for (int i = 0; i < ownArmy.Count; i++) if (ownArmy[i].IsMobile && b.Contains(ownArmy[i].CenterX, ownArmy[i].CenterY)) ours++;
            for (int i = 0; i < enemies.Count; i++) if (enemies[i].IsMobile && b.Contains(enemies[i].CenterX, enemies[i].CenterY)) theirs++;
        }

        void BridgeTrap()
        {
            if (bridges.Count == 0 || !Available) return;
            for (int i = 0; i < bridges.Count; i++)
            {
                var b = bridges[i];
                if (b.Destroyed || b.Health <= 0) continue;
                DeckCount(b, out int ours, out int theirs);
                if (ours > 0) continue;                                               // never a bridge with one of ours on it
                int around = 0;
                if (theirs == 0)
                {
                    if (homeFort == null || !Within(b, homeFort, 650) || preShotUnit >= 0) continue;
                    for (int k = 0; k < enemies.Count; k++) if (enemies[k].IsMobile && Within(enemies[k], b, 250)) around++;
                    if (around < 2) continue;
                }
                else if (theirs < 2) continue;
                int half = Math.Max(b.WidthPix, b.HeightPix) / 2;
                for (int k = 0; k < own.Count; k++)
                {
                    var u = own[k];
                    if (!u.DamageIsMissile || !u.HasExplosives() || u.Damage <= 0 || !u.CanAttackObject(b)) continue;
                    if (!Within(u, b, u.AttackRadius + half) || OnMission(State(u)) || State(u).iceHeld) continue;   // review fix: not one waiting at an ice crossing
                    if (theirs >= 2 && b.Health <= u.Damage)
                    {
                        if (Order(u, Wp(WpMode.Attack, b))) { BridgeShots++; SetMission(State(u), Mission.BridgeShot, b.Id, now + 600); }
                        return;
                    }
                    if (theirs == 0 && b.Health > u.Damage && b.Health <= 2 * u.Damage)
                    {
                        if (Order(u, Wp(WpMode.Attack, b))) { BridgePreShots++; preShotUnit = u.Id; preShotBridge = b.Id; preShotHp = b.Health; preShotUntil = now + 800; SetMission(State(u), Mission.BridgeShot, b.Id, now + 800); }
                        return;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the ice queue (1.16, level 10 only)
        /// <summary>Medium-weight vehicles: one at a time on a crossing (jeep and light tank weigh nothing on the ice; the heavy tank and the
        /// Mammoth of the computer never drive on a crossing: their grid closes them).</summary>
        static bool IceMedium(K26 k) => k == K26.Mech || k == K26.MTank || k == K26.Apc || k == K26.Crane || k == K26.Mlrs;
        static bool IceLoaded(K26 k) => IceMedium(k) || k == K26.Heavy || k == K26.Mammoth || k == K26.Bizon;

        bool SlabOccupied(ZWorld.IceSlab sl, ZObject except)
        {
            for (int i = 0; i < ownArmy.Count; i++)
            {
                var v = ownArmy[i];
                if (v == except || v.Kind != ZKind.Vehicle || !IceLoaded(KindOf(v))) continue;
                if (W.IceTouches(v, sl)) return true;
            }
            return false;
        }

        static long SlabD2(ZWorld.IceSlab sl, int x, int y) => BoxD2(x, y, sl.TX0 * 16, sl.TY0 * 16, sl.TX1 * 16 + 15, sl.TY1 * 16 + 15);

        void IceQueue()
        {
            var slabs = W.IceSlabs;
            for (int i = 0; i < own.Count; i++)
            {   // the held ones: on again when their slab is clear, given up after 30 s
                var u = own[i]; var s = State(u);
                if (!s.iceHeld) continue;
                if (s.iceSlab < 0 || s.iceSlab >= slabs.Count) { s.iceHeld = false; continue; }
                var sl = slabs[s.iceSlab];
                if (now - s.iceSince >= 300 && !sl.Broken && sl.Stage == 0 && !SlabOccupied(sl, u))
                {
                    if (!Available) return;
                    s.iceHeld = false;
                    if (Order(u, s.iceWp)) IceResends++;
                }
                else if (now - s.iceSince > 3000) s.iceHeld = false;
            }
            for (int i = 0; i < own.Count; i++)
            {
                var u = own[i]; var s = State(u);
                if (s.iceHeld || u.Kind != ZKind.Vehicle || !IceMedium(KindOf(u)) || u.Waypoints.Count == 0) continue;
                var wp = u.Waypoints[0];
                int gx = wp.x, gy = wp.y;
                for (int k = 0; k < slabs.Count; k++)
                {
                    var sl = slabs[k];
                    if (sl.Broken || W.IceTouches(u, sl) || SlabD2(sl, u.CenterX, u.CenterY) > 48 * 48) continue;
                    long hx = gx - u.CenterX, hy = gy - u.CenterY, sx = sl.CenterPxX - u.CenterX, sy = sl.CenterPxY - u.CenterY;
                    bool heading = hx * sx + hy * sy > 0 && D2(u.CenterX, u.CenterY, gx, gy) > D2(u.CenterX, u.CenterY, sl.CenterPxX, sl.CenterPxY);
                    if (!heading || (sl.Stage < 1 && !SlabOccupied(sl, u))) continue;
                    if (!Available) return;
                    if (Stop(u)) { s.iceHeld = true; s.iceWp = wp; s.iceWp.playerGiven = true; s.iceSlab = k; s.iceSince = now; IceHolds++; }
                    break;
                }
            }
        }

        /// <summary>The Bizon (it breaks any slab it drives on) gets no order whose goal is within 4 tiles of a slab one of our vehicles is on.</summary>
        bool BizonIceBlocked(ZObject u, int x, int y)
        {
            if (!W.IceLive || u.Kind != ZKind.Vehicle || KindOf(u) != K26.Bizon) return false;
            var slabs = W.IceSlabs;
            for (int k = 0; k < slabs.Count; k++)
            {
                var sl = slabs[k];
                if (sl.Broken || SlabD2(sl, x, y) > 64 * 64) continue;
                if (SlabOccupied(sl, u)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the APC's exits
        /// <summary>An APC with passengers lets them out (EXIT) under 35 % health, or beside an empty vehicle or gun nobody goes for.</summary>
        void ApcUpkeep()
        {
            for (int i = 0; i < own.Count; i++)
            {
                var a = own[i];
                if (!a.IsApc || a.Passengers.Count == 0 || !Available) continue;
                bool hurt = (long)a.Health * 100 < (long)a.MaxHealth * 35, beside = false;
                for (int k = 0; k < empties.Count && !hurt && !beside; k++)
                {
                    var v = empties[k];
                    if ((v.Kind == ZKind.Cannon && !v.Ejectable) || Claimed(v.Id) || !Within(a, v, 120)) continue;
                    beside = true;
                }
                if (!hurt && !beside) continue;
                if (!Spend()) return;
                if (Bot.Eject26(a)) ApcEjects++;
                return;
            }
        }
    }
}

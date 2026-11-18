using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    /// <summary>
    /// DV214, the 2026 AI's odds (DESIGN 1.4), whole numbers only. Per unit, read when needed: hit points, firepower F (hit points per tick
    /// x 1000), power P; for a pair: exchange X, local support S and engagement E = X * S / 1000, all per mille. A squad counts as one unit
    /// (its leader's weapon times its members, their hit points summed).
    /// </summary>
    public sealed partial class ZBot26
    {
        /// <summary>Missiles always hit (Zod's rule: missile units have no hit roll).</summary>
        static bool MissileType(string t) =>
            t == "tough" || t == "light" || t == "medium" || t == ZMTank.Type || t == "heavy" || t == ZBigTanks.Mammoth || t == ZBigTanks.Bizon
            || t == "missile_launcher" || t == "gun" || t == "howitzer" || t == "missile_cannon";

        static int Round(double v, int k) => (int)Math.Round(v * k, MidpointRounding.AwayFromZero);

        /// <summary>Reload in ticks (at least 20).</summary>
        static int ReloadTicks(ZObject u) => Math.Max(20, Round(u.AttackSpeed, 100));
        /// <summary>Hit chance per mille (missiles 1000, else 50..1000).</summary>
        static int HitPm(ZObject u) => u.DamageIsMissile ? 1000 : Clamp(Round(u.DamageChance, 1000), 50, 1000);

        static int Members(ZObject u)
        {
            int n = 1;
            if (u.Kind == ZKind.Robot) foreach (var m in u.Minions) if (m != null && Alive(m)) n++;
            return n;
        }

        /// <summary>Hit points as the brain may know them: own units always; enemies only while we own a standing radar, else full.</summary>
        long HpOne(ZObject o) => o.Owner == Team || radar ? Math.Max(0, o.Health) : Math.Max(1, o.MaxHealth);

        long Hp(ZObject u)
        {
            long h = HpOne(u);
            if (u.Kind == ZKind.Robot) foreach (var m in u.Minions) if (m != null && Alive(m)) h += HpOne(m);
            return Math.Max(1, h);
        }

        /// <summary>Firepower: hit points per tick x 1000 (0 = unarmed: the crane, an empty APC, the shuttle).</summary>
        static long F(ZObject u)
        {
            if (u == null || u.Damage <= 0 || u.Destroyed || u.IsShuttle) return 0;
            return (long)u.Damage * HitPm(u) / ReloadTicks(u) * Members(u);
        }

        /// <summary>Power: sqrt(hp x F), longer range and more speed count a little more.</summary>
        long P(ZObject u)
        {
            long f = F(u); if (f <= 0) return 0;
            long p = ISqrt(Hp(u) * f);
            p = p * (600 + Math.Min(450, u.AttackRadius)) / 600;
            p = p * (180 + Math.Min(60, u.MoveSpeed)) / 180;
            return Math.Max(1, p);
        }

        /// <summary>u's firepower against t with the "skilled" extras and our own unit rules (ram, crush, run over, stuns).</summary>
        long FAgainst(ZObject u, ZObject t)
        {
            long f = F(u);
            if (f <= 0 || t == null) return 0;
            if (!u.CanAttackObject(t)) return 0;
            int edge = Clamp((u.AttackRadius - t.AttackRadius) * 1000 / 250, -350, 350);
            f = f * (1000 + edge) / 1000;
            if (u.CanSnipe && t.CanBeSniped()) f = f * (1000 + Math.Min(400, Round(u.SnipeChance, 1000))) / 1000;
            var ku = KindOf(u);
            if (ku == K26.Jeep && t.Kind == ZKind.Robot) f = f * 1500 / 1000;                              // DV121 run-over charge
            if ((ku == K26.Mammoth || ku == K26.Bizon) && t.Kind == ZKind.Vehicle && t.Drivers.Count > 0) f = f * 1300 / 1000;   // DV182 ram, DV183 crush
            if (ku == K26.Bizon && t.Kind == ZKind.Cannon && t.Ejectable) f = f * 1300 / 1000;               // DV183 a ground gun too
            if (t.Stunned) f = f * 1200 / 1000;                                                           // DV45: it cannot move away
            if (ku == K26.Electrobot && t.Kind == ZKind.Vehicle) f = f * (t.Stunned ? 600 : 1300) / 1000;  // spread the stuns
            return f;
        }

        /// <summary>Exchange per mille: how much faster u kills t than t kills u (3000 when t cannot fire back).</summary>
        long X(ZObject u, ZObject t)
        {
            long fu = FAgainst(u, t);
            if (fu <= 0) return 0;
            long ft = F(t);
            if (ft <= 0 || !t.CanAttackObject(u)) return 3000;
            long x = fu * Hp(u) * 1000 / Math.Max(1, ft * Hp(t));
            return Math.Min(6000, x);
        }

        /// <summary>Where u would fire at t from: its own spot when in range, else on the line to t at 0.9 of its range.</summary>
        static void FiringSpot(ZObject u, ZObject t, out int fx, out int fy)
        {
            int d = Dist(u, t), r = Math.Max(16, u.AttackRadius);
            if (d <= r || d == 0) { fx = u.CenterX; fy = u.CenterY; return; }
            int rr = r * 9 / 10;
            fx = t.CenterX + (u.CenterX - t.CenterX) * rr / d; fy = t.CenterY + (u.CenterY - t.CenterY) * rr / d;
        }

        /// <summary>Local support per mille: our side's power near t against t's side's power on u's way to its firing spot.</summary>
        long S(ZObject u, ZObject t)
        {
            long pu = Math.Max(1, P(u)), pt = Math.Max(1, P(t));
            long friendly = pu;
            for (int i = 0; i < ownArmy.Count; i++)
            {
                var f = ownArmy[i]; if (f == u) continue;
                long pf = P(f); if (pf <= 0) continue;
                if (D2(f, t) > Sq(f.AttackRadius + 16)) continue;
                if (f.AttackObject != null && f.AttackObject != t) continue;
                friendly += pf;
            }
            FiringSpot(u, t, out int fx, out int fy);
            long hostile = pt;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i]; if (e == t) continue;
                long pe = P(e); if (pe <= 0) continue;
                int reach = e.AttackRadius + Math.Min(96, e.MoveSpeed * 3);
                if (SegD2(e.CenterX, e.CenterY, u.CenterX, u.CenterY, fx, fy) <= Sq(reach)) hostile += pe;
            }
            for (int i = 0; i < enemyForts.Count; i++)
            {
                var g = enemyForts[i];
                if (FortGunCovers(g, fx, fy)) hostile += FortGunP();
            }
            long r1 = friendly * 1000 / pu, r2 = pt * 1000 / Math.Max(1, hostile);
            return ISqrt(Math.Min(r1, 100000L) * r2);
        }

        /// <summary>Engagement per mille: commit at 960 or more, hold at 900 or more, re-engage after a withdrawal at 1200 or more.</summary>
        long E(ZObject u, ZObject t) { long x = X(u, t); return x <= 0 ? 0 : x * S(u, t) / 1000; }

        // ------------------------------------------------------------------ the fort gun (DV7): a howitzer of the fort, never within 64 px of its walls
        long fortGunF = -1, fortGunP = -1; int fortGunRange;

        void FortGunStats()
        {
            if (fortGunF >= 0) return;
            var h = W.S.Unit("howitzer");
            if (h == null || !ZWorld.FortGunDeviation) { fortGunF = 0; fortGunP = 0; fortGunRange = 0; return; }
            int reload = Math.Max(20, Round(h.attack_speed, 100));
            fortGunF = (long)h.Damage * 1000 / reload;
            fortGunRange = ZObject.FortGunRange(h);
            fortGunP = Math.Max(1, ISqrt((long)h.MaxHealth * fortGunF) * (600 + Math.Min(450, fortGunRange)) / 600);
        }

        long FortGunF() { FortGunStats(); return fortGunF; }
        long FortGunP() { FortGunStats(); return fortGunP; }

        /// <summary>The fort's own gun reaches point (x, y): within its range of the fort's centre and 64 px or more from its walls.</summary>
        bool FortGunCovers(ZObject fort, int x, int y)
        {
            FortGunStats();
            if (fortGunF <= 0 || fort == null || fort.Destroyed) return false;
            if (D2(x, y, fort.CenterX, fort.CenterY) > Sq(fortGunRange)) return false;
            int ex = Math.Max(fort.LocX - x, Math.Max(0, x - (fort.LocX + fort.WidthPix)));
            int ey = Math.Max(fort.LocY - y, Math.Max(0, y - (fort.LocY + fort.HeightPix)));
            return Sq(ex) + Sq(ey) >= Sq(ZObject.FortGunMinEdgePx);
        }

        // ------------------------------------------------------------------ a type's value (production, salvage, strategy)
        readonly Dictionary<string, long> valueOf = new Dictionary<string, long>();
        readonly Dictionary<string, long> powerOf = new Dictionary<string, long>();

        /// <summary>Value of a unit type from its settings row: sqrt(hp x F) x range factor x group size.</summary>
        public long ValueOf(string type)
        {
            if (type == null) return 0;
            if (valueOf.TryGetValue(type, out long v)) return v;
            var s = W.S.Unit(type);
            if (s == null) { valueOf[type] = 0; return 0; }
            int reload = Math.Max(20, Round(ZWorld.ReloadOf(type, s), 100));
            int hit = MissileType(type) ? 1000 : Clamp(Round(ZWorld.HitChanceOf(type, s), 1000), 50, 1000);
            long f = Math.Max(1L, (long)s.Damage * hit / reload);
            v = ISqrt((long)Math.Max(1, s.MaxHealth) * f) * (600 + Math.Min(450, s.attack_radius)) / 600 * Math.Max(1, s.group_amount);
            valueOf[type] = v;
            return v;
        }

        /// <summary>Power of a fresh unit of this type (P from its settings row, for the strategy's forecasts).</summary>
        long PowerOf(string type)
        {
            if (type == null) return 0;
            if (powerOf.TryGetValue(type, out long p)) return p;
            var s = W.S.Unit(type);
            if (s == null || s.Damage <= 0) { powerOf[type] = 0; return 0; }
            int reload = Math.Max(20, Round(ZWorld.ReloadOf(type, s), 100));
            int hit = MissileType(type) ? 1000 : Clamp(Round(ZWorld.HitChanceOf(type, s), 1000), 50, 1000);
            int n = Math.Max(1, s.group_amount);
            long f = (long)s.Damage * hit / reload * n, hp = (long)Math.Max(1, s.MaxHealth) * n;
            p = ISqrt(hp * Math.Max(1L, f)) * (600 + Math.Min(450, s.attack_radius)) / 600 * (180 + Math.Min(60, s.move_speed)) / 180;
            powerOf[type] = p;
            return p;
        }

        /// <summary>Build seconds of a type (at least 1).</summary>
        int BuildSeconds(string type) { var s = W.S.Unit(type); return s == null ? 60 : Math.Max(1, s.build_time); }
    }
}

using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    /// <summary>
    /// DV214, the 2026 AI's vehicle race (DESIGN 1.12): every empty vehicle or gun in reach is a race between our quickest boarder and the
    /// enemy's quickest robot squad. Won: ENTER. Lost: an armed vehicle of ours that destroys it first and lives through it attacks it (deny);
    /// none can: an armed vehicle drives between to shoot the boarder (guard). One salvage order a turn; the best prize first (level 18's empty
    /// big tanks, level 17's parked cars).
    /// </summary>
    public sealed partial class ZBot26
    {
        public const int SalvageLookPx = 900;
        readonly List<ZObject> salv = new List<ZObject>();
        readonly List<long> salvQ = new List<long>();

        /// <summary>A prize's worth per mille: its type's value against a light tank's (350..5000) x the square root of its health share.</summary>
        long Quality(ZObject v)
        {
            long q = Clamp(ValueOf(v.Type) * 1000 / Math.Max(1, ValueOf("light")), 350L, 5000L);
            long share = (long)Math.Max(0, v.Health) * 1000 / Math.Max(1, v.MaxHealth);
            return q * ISqrt(share * 1000) / 1000;
        }

        /// <summary>A robot squad of ours that may board v (never the Electrobot, a hero squad or EvilZod; not on another job).</summary>
        bool Boarder(ZObject u, ZObject v)
        {
            if (u.Kind != ZKind.Robot || u.NoAutoEnter || u.IsHero || u.IsEvilZod) return false;
            var s = State(u);
            if (OnMission(s) || now < s.withdrawUntil) return false;
            if (u.AttackObject != null && Within(u, u.AttackObject, u.AttackRadius + 16)) return false;   // busy in a fight right here
            return Within(u, v, SalvageLookPx);
        }

        void SalvageTurn()
        {
            if (empties.Count == 0 || !Available) return;
            salv.Clear(); salvQ.Clear();
            for (int i = 0; i < empties.Count; i++)
            {
                var v = empties[i];
                if (v.Kind == ZKind.Cannon && !v.Ejectable) continue;                       // a fort's tower gun is not a prize
                if (KindOf(v) == K26.Crane && craneJobs.Count == 0) continue;
                if (Claimed(v.Id)) continue;
                long q = Quality(v);
                int at = salv.Count;
                while (at > 0 && (salvQ[at - 1] < q || (salvQ[at - 1] == q && salv[at - 1].Id > v.Id))) at--;   // best first, ties to the lower id
                salv.Insert(at, v); salvQ.Insert(at, q);
            }
            for (int n = 0; n < salv.Count; n++)
            {
                var v = salv[n]; long q = salvQ[n];
                ZObject ours = null; long ourT = long.MaxValue;
                for (int i = 0; i < own.Count; i++)
                {
                    var u = own[i];
                    if (!Boarder(u, v)) continue;
                    long t = Travel(u, v.CenterX, v.CenterY);
                    if (t >= ourT || !Reach(u, v.CenterX, v.CenterY, 2)) continue;
                    ourT = t; ours = u;
                }
                long enT = long.MaxValue;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (e.Kind != ZKind.Robot || e.IsFortDefender || !Within(e, v, SalvageLookPx)) continue;
                    long t = Travel(e, v.CenterX, v.CenterY);
                    if (t < enT) enT = t;
                }
                if (ours == null && enT == long.MaxValue) continue;
                long margin = 65L * 1000 / (1000 + q);
                if (ours != null && (enT == long.MaxValue || ourT + margin < enT))
                {
                    if (!Order(ours, Wp(WpMode.Enter, v))) return;
                    SalvageWon++;
                    SetMission(State(ours), Mission.Salvage, v.Id, now + ourT + 1000);
                    return;
                }
                if (enT == long.MaxValue) continue;
                SalvageLost++;
                if (Deny(v, enT)) return;
                if (GuardPrize(v, enT)) return;
            }
        }

        /// <summary>Deny: an armed vehicle of ours that destroys v before the enemy boards it and lives through it (the fire on it there stays
        /// under 65 % of its health) attacks it.</summary>
        bool Deny(ZObject v, long enT)
        {
            ZObject best = null; long bt = long.MaxValue;
            for (int i = 0; i < own.Count; i++)
            {
                var a = own[i];
                if (a.Kind != ZKind.Vehicle || OnMission(State(a)) || State(a).iceHeld || !a.CanAttackObject(v)) continue;   // review fix: not one waiting at an ice crossing
                long f = FAgainst(a, v); if (f <= 0) continue;
                int d = Dist(a, v), gap = Math.Max(0, d - a.AttackRadius);
                long tKill = (long)gap * 100 / Math.Max(1, a.MoveSpeed) + (long)Math.Max(1, v.Health) * 1000 / f;
                if (tKill >= enT || tKill >= bt) continue;
                long incoming = 0;
                for (int k = 0; k < enemies.Count; k++) { var e = enemies[k]; if (F(e) > 0 && Within(e, v, e.AttackRadius + 64)) incoming += F(e); }
                if (incoming * tKill / 1000 * 100 >= Hp(a) * 65) continue;
                bt = tKill; best = a;
            }
            if (best == null || !Order(best, Wp(WpMode.Attack, v))) return false;
            Denies++;
            SetMission(State(best), Mission.Deny, v.Id, now + bt + 500);
            return true;
        }

        /// <summary>Guard: no deny possible: an armed vehicle drives between, 52 px from the hull on our side, to shoot the boarder.</summary>
        bool GuardPrize(ZObject v, long enT)
        {
            ZObject best = null; long bd = long.MaxValue;
            for (int i = 0; i < own.Count; i++)
            {
                var a = own[i];
                if (a.Kind != ZKind.Vehicle || F(a) <= 0 || OnMission(State(a)) || State(a).iceHeld) continue;   // review fix: not one waiting at an ice crossing
                long d = D2(a, v); if (d > Sq(600) || d >= bd) continue;
                bd = d; best = a;
            }
            if (best == null) return false;
            int l = Math.Max(1, Dist(best, v));
            int px = v.CenterX + (best.CenterX - v.CenterX) * 52 / l, py = v.CenterY + (best.CenterY - v.CenterY) * 52 / l;
            if (!Reach(best, px, py, 1) || !Order(best, MoveWp(px, py, true))) return false;
            Guards++;
            var s = State(best);
            SetMission(s, Mission.Guard, v.Id, now + Math.Min(enT, 6000) + 800); s.missionHp = best.Health;
            return true;
        }
    }
}

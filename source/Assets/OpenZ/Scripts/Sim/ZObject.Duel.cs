using System;

namespace OpenZ.Sim
{
    /// <summary>Committed duel manoeuvre of a vehicle (OpenZ deviation DV9, <see cref="ZDuel"/>).</summary>
    public enum ZDuelKind { None = 0, Arc = 1, Flank = 2, Reverse = 3, Close = 4 }


    /// <summary>
    ///
    /// What Zod already does (kept exactly): vehicles keep their target and fire while they move (only robots disengage on a
    /// movement step, zobject.cpp:3519-3520; CheckPassiveEngage skips only MOVING ROBOTS, :1615), so a tank on a MOVE order
    /// shoots whatever enemy unit is in range on the way; the missile's target dodges (DodgeMissile, :3657-3714, fired from
    /// :2183) and a vehicle keeps shooting while it dodges. What Zod does NOT do: an ATTACK / AGRO waypoint whose target is in
    /// range stops dead (StopMove + Engage, :2356-2362 and :2296-2302) and stands until the target dies or leaves range.
    ///
    /// DV9 replaces only that standing phase, only for jeep / light / medium (mech) / heavy, only against a vehicle or cannon
    /// target, only inside an ATTACK or AGRO waypoint (never on a player / bot MOVE order, never for robots, APC, crane or
    /// Mobile Missile): the unit drives committed manoeuvres (Arc = circle-strafe at the preferred range, Flank = straight
    /// dash across the target's side, Reverse = short back-up when too close, Close = spiral in when near the edge of its
    /// range), each held 1-2 s (the no-jitter rule), while Zod's ProcessAttackDamage keeps firing on Zod's cooldown with Zod's
    /// damage / range / missile lead / scatter. Zod's own DodgeMissile still interrupts (the manoeuvre resumes after it).
    /// Movement is Zod's (ProcessMove: tile speeds, damage slow-down, the OpenZ pathing gate for spacing); every heading is
    /// checked before it is taken: the unit's box swept along it on the vehicle grid (no water, cliffs, rocks, buildings, map
    /// edge), no bridge / lane keep-clear area, the end point still inside attack range with a clear line of fire, not onto
    /// another unit, AGRO within Zod's agro leash. No valid heading = Zod's stop and fire. Deterministic: sim time, pixel
    /// grid, and only the world's own seeded ZWorld.DuelRng (Zod's rand() stream ZWorld.Rng is never drawn, so with the
    /// switch off every roll is Zod's). Switch: ZWorld.DuelDeviation (PlayerPrefs oz_duel_sim, default on; off in 'Zod exact'
    /// oz_zod_exact = 1 and in the parity rows). Listed as DV9 in the parity report's Deviations.
    /// </summary>
    public static class ZDuel
    {
        /// <summary>Commit window of one manoeuvre (s): uniform in [CommitMin, CommitMax] (1/100 s steps).</summary>
        public const double CommitMin = 1.0, CommitMax = 2.0;
        /// <summary>Re-aim of the manoeuvre's steering point (s) inside one commit (the arc follows the target).</summary>
        public const double AimInterval = 0.25;
        /// <summary>Steering point distance (px); a new manoeuvre sweeps max(LookPx, 1 s of travel, at most 64 px).</summary>
        public const int LookPx = 24, ShortLookPx = 8;
        /// <summary>No movement (px) for this long (s) while manoeuvring = held by traffic: end the manoeuvre, turn the other way.</summary>
        public const double HeldWindow = 0.6, HeldPx = 1.5;
        /// <summary>A pause (Zod dodge, one tick out of range) shorter than this (s) resumes the same manoeuvre (for at least
        /// CommitMin more).</summary>
        public const double ResumeGap = 3.0;
        /// <summary>Preferred range = attack radius - Margin (px); Close below AttackRadius - CloseBand; Reverse below preferred - ReverseBand.</summary>
        public const int CloseBand = 10, ReverseBand = 28, EndSlack = 4, AgroLeash = 16;
        /// <summary>A duel starts only this far (px) inside attack range: at the very edge (the target dodging in and out) the unit
        /// keeps driving its approach while it fires, so the start is not an in / out flicker.</summary>
        public const int EntryBand = 8;
        /// <summary>DuelStep results: Zod's stop-and-fire, a manoeuvre step, keep driving the approach (engaged).</summary>
        public const int Stand = 0, Manoeuvre = 1, Approach = 2;
        /// <summary>A reverse is only started with room for ReverseRoom x (own speed x its time) before the edge of the band
        /// (the target may back away or dodge at the same time), so it is not cut short by range.</summary>
        public const double ReverseRoom = 2.5;
        public static int Margin(string type) => type == "heavy" || ZBigTanks.Is(type) ? ZBigTanks.DuelMarginPx /* 1.5 DV180 / DV181 */ : type == "medium" || type == ZMTank.Type ? 24 : 22;   // DV145 the medium tank (Sim/ZMTank.cs)
        /// <summary>Manoeuvre weights in the range band (Arc, Flank, Reverse; sum 100): jeeps race and swerve, heavies circle.</summary>
        public static (int arc, int flank, int rev) Weights(string type) =>
            type == ZHovercraft.Type ? (72, 28, 0) : type == "jeep" ? (35, 45, 20) : type == "light" ? (50, 30, 20) : type == "medium" || type == ZMTank.Type ? (55, 25, 20) : (60, 20, 20);   // DV145 the medium tank (Sim/ZMTank.cs)
        /// <summary>After this many manoeuvres circling the same way, the next one turns the other way with FlipPct % chance.</summary>
        public const int FlipAfter = 2, FlipPct = 40;
        /// <summary>Chord of a flank dash: the tangent turned this far (deg) toward the target.</summary>
        public const double FlankInDeg = 20;
    }

    /// <summary>Per-vehicle state of the DV9 duel layer, with counters for the harness / parity row.</summary>
    public sealed class ZDuelState
    {
        public bool active; public ZDuelKind kind, lastKind; public int sign, lastSign, targetId = -1, seq, sameSign;
        public double start, until, lastTime = -100, nextAim, retryAt = -100, fx, fy, movedX, movedY, movedAt, endedAt = -100;
        internal double curveVariation, nextFeint, feintAxis, feintTurn, feintSwitch, feintEnd;
        internal int experimentalGear;
        internal bool feintCounted, separating;
        // counters
        public int Manoeuvres, Expired, AbortBlocked, AbortHeld, AbortRange, AbortTarget, AbortOther, ShortAborts, SignFlips, Stands, Resumes;
        public readonly int[] ByKind = new int[5];
        public double SumCommit, MinExpired = double.MaxValue, MaxExpired;
    }

    public partial class ZObject
    {


        readonly struct DuelArc
        {
            public readonly int Inset, Length;
            public readonly double Carry, Ease;
            public DuelArc(int inset, int length, double carry, double ease)
            { Inset = inset; Length = length; Carry = carry; Ease = ease; }
        }

        static readonly DuelArc MechArc = new DuelArc(7, 37, 1.10, .80);
        static readonly DuelArc MediumArc = new DuelArc(6, 40, 1.32, .94);
        static readonly DuelArc HeavyArc = new DuelArc(4, 45, 1.58, 1.06);
        static readonly DuelArc MammothArc = new DuelArc(3, 48, 1.76, 1.15);
        DuelArc VehicleArc =>
            Type == "medium" ? MechArc :
            Type == ZMTank.Type ? MediumArc :
            Type == "heavy" ? HeavyArc :
            Type == ZBigTanks.Mammoth ? MammothArc : default;
        int ScoutInward => VehicleArc.Length > 0 ? VehicleArc.Inset : 8;
        bool ScoutSteer =>
            ZWorld.DuelDeviation && Kind == ZKind.Vehicle && World.IsHumanTeam(Owner) &&
            Waypoints.Count != 0 && Waypoints[0].playerGiven && !Waypoints[0].aiPlanned &&
            (Type == "jeep" || Type == "light"
                || VehicleArc.Length > 0
            );

        static readonly double[] ScoutTurn = { 0, 15, -15, 30, -30, 45, -45, 60, -60, 75, 90 };
        static readonly (double c, double s)[] ScoutBends = Array.ConvertAll(
            new[] { 0, 20, -20, 40, -40, 65, -65, 90, -90, 120, -120, 155, -155, 180 },
            deg => (Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180)));

        bool ScoutDodge(int tx, int ty, int travel, ref int nx, ref int ny)
        {
            if (travel < 5) return false;
            double x = CenterX + XOver, y = CenterY + YOver;
            int index = Waypoints.Count != 0 && Waypoints[0].mode == WpMode.Dodge ? 1 : 0;
            if (index != 0)
            {
                // A burst need not restart a clear step, which would reset the vehicle's path and subpixel carry.
                double ex = Waypoints[0].x, ey = Waypoints[0].y;
                if (ScoutDistance(x, y, ex, ey) > Math.Max(5, travel * .32) &&
                    ScoutDistance(ex, ey, tx, ty) > ScoutDistance(x, y, tx, ty) + 2) return false;
            }
            double vx = Dx, vy = Dy, speed = Math.Sqrt(vx * vx + vy * vy);
            bool moving = speed > .001;
            if (moving) { vx /= speed; vy /= speed; }

            var order = index < Waypoints.Count ? Waypoints[index] : default;
            bool route = index < Waypoints.Count && order.mode != WpMode.Attack && order.mode != WpMode.Agro;
            var target = index < Waypoints.Count && !route ? World.Get(order.refId) : AttackObject;
            if (target != null && target.Destroyed) target = null;
            double gx = route ? order.x : target != null ? target.CenterX : x + (moving ? vx : nx - x),
                   gy = route ? order.y : target != null ? target.CenterY : y + (moving ? vy : ny - y);
            double distance = ScoutDistance(x, y, gx, gy);
            if (distance < .001) return false;
            double fx = (gx - x) / distance, fy = (gy - y) / distance;
            int sign = duel != null && target != null && duel.targetId == target.Id && duel.sign != 0
                ? duel.sign : (nx - x) * fy > (ny - y) * fx ? 1 : -1;
            double side = vx * fy - vy * fx;
            if (Math.Abs(side) > .18) sign = Math.Sign(side);

            // Close obliquely from long range. Near the target the tangent dominates,
            // so the hull actually drives around the flank. A move order keeps its course.
            double desired = route || target == null ? .90 :
                Math.Max(-.55, Math.Min(.91, (distance - (RangeTo(target) - ZDuel.Margin(Type) - ScoutInward) + 5) / 42));
            var profile = VehicleArc;
            if (profile.Length > 0 && !route && target != null)
                desired = Math.Max(-.46, Math.Min(.91,
                    (distance - (RangeTo(target) - ZDuel.Margin(Type) - profile.Inset) + 5) / (profile.Length + 8)));
            double momentum = profile.Length > 0 ? profile.Carry : 1.1;
            double cross = Math.Sqrt(1 - desired * desired) * sign;
            double ax = fx * desired + fy * cross, ay = fy * desired - fx * cross;

            double best = double.NegativeInfinity;
            // Project the likely step before replacing the waypoint. Prefer the normal step
            // length, a soft turn and separation from the predicted impact. In a tight
            // pocket a shorter step is safer than driving straight into the obstacle.
            double incoming = ScoutDistance(x, y, tx, ty);
            for (int reach = travel; reach >= Math.Max(5, travel / 2); reach /= 2)
            {
                foreach (var (c, s) in ScoutBends)
                {
                    double ux = ax * c - ay * s, uy = ay * c + ax * s;
                    int ex = (int)Math.Round(x + ux * reach), ey = (int)Math.Round(y + uy * reach);
                    double carry = moving ? ux * vx + uy * vy : 0;
                    double clear = (ScoutDistance(ex, ey, tx, ty) - incoming) / reach;
                    double score = c * 1.4 + carry * momentum + clear * .85 + (double)reach / travel;
                    if (score <= best || clear < -.2 || !ScoutLane(x, y, ex, ey)) continue;
                    nx = ex; ny = ey; best = score;
                }
            }
            return !double.IsNegativeInfinity(best);
        }

        static double ScoutDistance(double x, double y, double a, double b) => Math.Sqrt((x - a) * (x - a) + (y - b) * (y - b));

        // The discrete 3/4 px sweep can miss the corner crossed in the first
        // fractional step. Reject that heading instead of retrying it every 0.1 s.
        bool ScoutCorner(int ex, int ey)
        {
            // A rounded waypoint and its swept samples can straddle the corner of
            // a reserved lane by one pixel. Guard the interpolated centreline too.
            var lanes = World.Pathing;
            if (VehicleArc.Length > 0 && lanes != null && lanes.Enabled &&
                lanes.CrossesDuelLane(CenterX, CenterY, ex, ey)) return true;
            int dx = Math.Sign(ex - CenterX), dy = Math.Sign(ey - CenterY);
            return World.Path.WithinImpassable(LocX + 1 + Math.Min(dx, 0), LocY + 1 + Math.Min(dy, 0),
                WidthPix - 2 + Math.Abs(dx), HeightPix - 2 + Math.Abs(dy), out _, out _, false);
        }

        bool ScoutLane(double x, double y, int ex, int ey)
        {
            if (ScoutCorner(ex, ey)) return false;
            var lanes = World.Pathing != null && World.Pathing.Enabled ? World.Pathing : null;
            double len = ScoutDistance(x, y, ex, ey);
            int steps = (int)Math.Ceiling(len / 3);
            for (int i = 1; i <= steps; i++)
            {
                int px = (int)Math.Floor(x + (ex - x) * i / steps);
                int py = (int)Math.Floor(y + (ey - y) * i / steps);
                if (!DuelBoxFree(px - (WidthPix >> 1), py - (HeightPix >> 1)) ||
                    (lanes != null && lanes.DuelLaneAt(px, py))) return false;
            }
            foreach (var o in World.Objects)
            {
                if (o == this || !o.IsUnit || o.Destroyed || o.KillAt >= 0) continue;
                if (Math.Abs(o.CenterX - ex) > 64 || Math.Abs(o.CenterY - ey) > 64) continue;
                double away = ScoutDistance(ex, ey, o.CenterX, o.CenterY);
                if (away < ZPathing.MinSpacing(this, o) + 4 && away < ScoutDistance(x, y, o.CenterX, o.CenterY)) return false;
            }
            return true;
        }

        ZDuelState duel;
        enum DuelEnd { Expired, Blocked, Held, Range, Target, Other }

        /// <summary>DV9 state (null until the unit's first duel).</summary>
        public ZDuelState DuelState => duel;
        /// <summary>View: the manoeuvre the sim drives right now (None outside a duel and during a Zod dodge).</summary>
        public ZDuelKind DuelKind => duel != null && duel.active && World != null && World.Time - duel.lastTime < 0.025 && Waypoints.Count > 0 &&
                                     (Waypoints[0].mode == WpMode.Attack || Waypoints[0].mode == WpMode.Agro) ? duel.kind : ZDuelKind.None;
        /// <summary>View: increments on every new manoeuvre (the hull commits to it at once).</summary>
        public int DuelSeq => duel?.seq ?? 0;
        /// <summary>Tanks, mech (medium) and jeep: the vehicles that duel (DV9).</summary>
        public bool DuelCapable => Kind == ZKind.Vehicle && MoveSpeed > 0 && Owner != Team.Neutral &&
                                   (IsHovercraft || Type == "jeep" || Type == "light" || Type == "medium" || Type == ZMTank.Type || Type == "heavy" || Type == ZBigTanks.Mammoth || (Type == ZBigTanks.Bizon && !BizonHoldsCourse));   // 1.5 DV180 / DV181: the Mammoth duels as the heavy; the Bizon holds its course (Sim/ZBigTanks.cs)   // DV145 the medium tank (Sim/ZMTank.cs)

        /// <summary>ATTACK / AGRO waypoint, target in range (where Zod stops and fires): drive a committed manoeuvre and fire.
        /// Returns ZDuel.Manoeuvre (engaged, moved this tick), ZDuel.Approach (engaged, the waypoint keeps driving its approach:
        /// the target is at the very edge of range) or ZDuel.Stand (Zod's StopMove + Engage).</summary>
        internal int DuelStep(ZObject t, double dt, bool agro)
        {
            if (ChargeStep(t, dt, agro, out int chargeResult)) return chargeResult;     // DV121: a jeep drives at a robot it runs over, where Zod stops and fires (Sim/ZObject.JeepCharge.cs)
            if (Behavior != null && !Behavior.On(ZBehaviorKey.CombatManoeuvres) || !ZWorld.DuelDeviation || !DuelCapable || t == null || !(t.Kind == ZKind.Vehicle || t.Kind == ZKind.Cannon)
                || (ZWorld.NoTankDuelVsJeep && Type != "jeep" && t.Kind == ZKind.Vehicle && t.Type == "jeep"))   // combat_nb_v1 NB12: tanks do not manoeuvre against a jeep
            {
                if (duel != null && duel.active) EndDuel(duel, DuelEnd.Other);
                return ZDuel.Stand;
            }
            var d = duel ??= new ZDuelState();
            double now = World.Time;
            bool resumed = false;
            if (d.active)
            {
                if (d.targetId != t.Id) { d.feintEnd = 0; EndDuel(d, DuelEnd.Target); }
                else if (now - d.lastTime > ZDuel.ResumeGap) EndDuel(d, DuelEnd.Other);
                else if (now - d.lastTime > 0.015)
                {                                                                            // back from a Zod dodge: the same manoeuvre goes on, for at
                    resumed = true; d.Resumes++; d.movedAt = now; d.movedX = PosX; d.movedY = PosY;   // least another CommitMin (never a 0.1 s
                    d.until = Math.Max(d.until, now + ZDuel.CommitMin);                      // stub between a dodge and the next manoeuvre)
                }
            }
            d.lastTime = now;
            if (ExperimentalDodging) ObserveExperimentalMotion(t);
            Engage(t);                                                                       // fire (Zod's ProcessAttackDamage, own cooldown)
            if (d.active && now >= d.until) EndDuel(d, DuelEnd.Expired);
            bool needsSeparation = ExperimentalDodging && ExperimentalDuelGap(t) > Dist(CenterX, CenterY, t.CenterX, t.CenterY);
            if (d.active && (resumed || now >= d.nextAim || NearCurTarget() || needsSeparation && !d.separating))
            {
                var why = DuelAim(d, t, agro, ZDuel.LookPx);
                if (why == DuelEnd.Blocked && now - d.start < ZDuel.CommitMin)
                    why = DuelAim(d, t, agro, ZDuel.ShortLookPx);                            // inside its first second: creep on (a shorter look) rather than flick
                if (why != DuelEnd.Expired) EndDuel(d, why);                                 // (Expired = aimed fine)
            }
            if (!d.active)
            {
                bool chained = now - d.endedAt <= 0.02;                                      // the last manoeuvre ended this tick: go straight on
                if (!chained && Dist(CenterX, CenterY, t.CenterX, t.CenterY) > RangeTo(t) - ZDuel.EntryBand) return ZDuel.Approach;
                if (now < d.retryAt) return ZDuel.Stand;
                if (!DuelChoose(d, t, agro)) { d.retryAt = now + 0.5; d.Stands++; return ZDuel.Stand; }
            }
            if (!ProcessMove(dt, true, out _, out _))
            {                                                                                // terrain (the sweep missed a corner): stop, choose anew
                EndDuel(d, DuelEnd.Blocked); StopMove(); d.retryAt = now + 0.1;
                return ZDuel.Manoeuvre;
            }
            if (Math.Abs(PosX - d.movedX) + Math.Abs(PosY - d.movedY) >= ZDuel.HeldPx) { d.movedX = PosX; d.movedY = PosY; d.movedAt = now; }
            else if (now - d.movedAt > ZDuel.HeldWindow)
            {
                if (DodgeRadar) NoteRadarStop(cur.x - CenterX, cur.y - CenterY, terrain: false);
                EndDuel(d, DuelEnd.Held); d.sign = -d.sign; d.sameSign = 0;
            }
            return ZDuel.Manoeuvre;
        }

        /// <summary>The waypoint's target left attack range: a running manoeuvre ends; an ATTACK waypoint re-plans its chase from
        /// here (Zod's own re-plan, cur cleared), an AGRO one chases in a straight line anyway.</summary>
        internal void DuelLeftRange(bool replan)
        {
            if (duel == null || !duel.active) return;
            // A moving target crossing a prop's sight edge can change visible/not visible each tick.
            // Give the approach a quarter second to settle before starting another arc.
            if (ScoutSteer && World.Time - duel.start < .25) duel.retryAt = World.Time + .25;
            EndDuel(duel, DuelEnd.Range);
            if (replan) { if (!BehaviorCombatFlow) StopMove(); ClearCur(); }
        }

        bool NearCurTarget() => Math.Abs(CenterX - cur.x) + Math.Abs(CenterY - cur.y) <= 3;

        void EndDuel(ZDuelState d, DuelEnd why)
        {
            if (!d.active) return;
            double commit = World.Time - d.start;
            d.SumCommit += commit;
            switch (why)
            {
                case DuelEnd.Expired: d.Expired++; d.MinExpired = Math.Min(d.MinExpired, commit); d.MaxExpired = Math.Max(d.MaxExpired, commit); break;
                case DuelEnd.Blocked: d.AbortBlocked++; break;
                case DuelEnd.Held: d.AbortHeld++; break;
                case DuelEnd.Range: d.AbortRange++; break;
                case DuelEnd.Target: d.AbortTarget++; break;
                default: d.AbortOther++; break;
            }
            if (why != DuelEnd.Expired && commit < ZDuel.CommitMin - 1e-9) d.ShortAborts++;
            d.active = false; d.lastKind = d.kind; d.endedAt = World.Time;
        }

        /// <summary>Pick the next manoeuvre (deterministic: sim state + ZWorld.DuelRng) and start it if a heading is valid.</summary>
        bool DuelChoose(ZDuelState d, ZObject t, bool agro)
        {
            var rng = World.DuelRandom;
            double now = World.Time, dist = Dist(CenterX, CenterY, t.CenterX, t.CenterY), v = Math.Max(1.0, RealMoveSpeed);
            int R = RangeTo(t);
            double P = R - ZDuel.Margin(Type) - (ScoutSteer ? ScoutInward : 0), dMin = P - ZDuel.ReverseBand, dMax = R - ZDuel.CloseBand;
            int r1 = rng.Next(2), r2 = rng.Next(100), r3 = rng.Next(100), r4 = rng.Next(101);   // fixed draw count per choice
            if (d.sign == 0) d.sign = r1 == 0 ? 1 : -1;
            int s0 = d.sign;
            if (d.sameSign >= ZDuel.FlipAfter && r2 < ZDuel.FlipPct) s0 = -s0;
            if (ExperimentalDodging) d.curveVariation = r4 / 100.0;
            if (ScoutSteer)
            {
                // Carry a successful side through chained arcs. A wall, traffic or lack
                // of room may still make the opposite side the first legal option.
                s0 = d.sign;
                double side = Dx * (t.CenterY - CenterY) - Dy * (t.CenterX - CenterX);
                if (Math.Abs(side) > .18 * dist * v) s0 = Math.Sign(side);
                else if (d.targetId != t.Id)
                {
                    // Prefer the side with a full approach through clear ground. Looking
                    // a few seconds ahead avoids wheeling round at the first road edge.
                    Radial(t, out double rx, out double ry);
                    double k = Math.Max(.56, Math.Min(.82, (dist - P + 6) / 34));
                    double stride = Math.Sqrt(1 - k * k);
                    int look = (int)Math.Min(92, Math.Max(74, 5.25 * v));
                    if (!DuelHeadingOk(t, -rx * k - ry * stride * s0, -ry * k + rx * stride * s0, look, agro, out _, out _) &&
                         DuelHeadingOk(t, -rx * k + ry * stride * s0, -ry * k - rx * stride * s0, look, agro, out _, out _)) s0 = -s0;
                }
            }
            double dur = ZDuel.CommitMin + (ZDuel.CommitMax - ZDuel.CommitMin) * r4 / 100.0;
            bool roomBack = (dMax - dist) / (ZDuel.ReverseRoom * v) >= ZDuel.CommitMin;   // room to back up 1 s even if the target backs away too
            var list = new (ZDuelKind k, int s)[5];
            int n = 0;
            if (dist > dMax) { list[n++] = (ZDuelKind.Close, s0); list[n++] = (ZDuelKind.Close, -s0); list[n++] = (ZDuelKind.Arc, s0); list[n++] = (ZDuelKind.Arc, -s0); }
            else if (dist < dMin) { if (roomBack) list[n++] = (ZDuelKind.Reverse, s0); list[n++] = (ZDuelKind.Arc, s0); list[n++] = (ZDuelKind.Arc, -s0); list[n++] = (ZDuelKind.Flank, s0); }
            else
            {
                var w = ZDuel.Weights(Type);
                var k = r3 < w.arc ? ZDuelKind.Arc : r3 < w.arc + w.flank ? ZDuelKind.Flank : ZDuelKind.Reverse;
                if (k == ZDuelKind.Reverse && (d.lastKind == ZDuelKind.Reverse || dist > P + 6 || !roomBack)) k = ZDuelKind.Arc;
                list[n++] = (k, s0);
                if (k != ZDuelKind.Arc) list[n++] = (ZDuelKind.Arc, s0);
                list[n++] = (ZDuelKind.Arc, -s0); list[n++] = (ZDuelKind.Flank, -s0);
            }
            for (int i = 0; i < n; i++)
            {
                var (k, s) = list[i];
                d.kind = k; d.sign = s;
                if (!ScoutSteer && k == ZDuelKind.Flank)
                {                                                                            // chord: the tangent turned FlankInDeg toward the target
                    Radial(t, out double rx, out double ry);
                    double tx = -ry * s, ty = rx * s, a = ZDuel.FlankInDeg * Math.PI / 180;
                    d.fx = tx * Math.Cos(a) - rx * Math.Sin(a); d.fy = ty * Math.Cos(a) - ry * Math.Sin(a);
                }
                if (DuelAim(d, t, agro, Math.Max(ZDuel.LookPx, (int)Math.Min(v * ZDuel.CommitMin, 64))) != DuelEnd.Expired) continue;
                double len = k == ZDuelKind.Reverse ? Math.Max(ZDuel.CommitMin, Math.Min(dur, (dMax - dist) / (ZDuel.ReverseRoom * v))) : dur;
                if (d.lastSign != 0 && s != d.lastSign) { d.SignFlips++; d.sameSign = 1; } else d.sameSign++;
                d.lastSign = s;
                d.active = true; d.targetId = t.Id; d.start = now; d.until = now + len; d.seq++; d.Manoeuvres++; d.ByKind[(int)k]++;
                d.movedX = PosX; d.movedY = PosY; d.movedAt = now;
                cur.pfPoints = null; cur.pathFindingId = 0; cur.gotPfResponse = true;       // the approach path is spent: a later chase re-plans from here
                DuelAim(d, t, agro, ZDuel.LookPx);                                           // steer at the normal look distance
                return true;
            }
            d.kind = ZDuelKind.None;
            return false;
        }

        void Radial(ZObject t, out double rx, out double ry)
        {
            rx = CenterX - t.CenterX; ry = CenterY - t.CenterY;
            double l = Math.Sqrt(rx * rx + ry * ry);
            if (l < 1e-6) { rx = 1; ry = 0; } else { rx /= l; ry /= l; }
        }

        /// <summary>Steer the current manoeuvre: heading from its kind, the first valid of 0 / +-15 ... +-60 deg, then SetTarget +
        /// SetVelocity (Zod's movement does the rest). Returns Expired when steering is fine, else why the manoeuvre must end.</summary>
        DuelEnd DuelAim(ZDuelState d, ZObject t, bool agro, int look)
        {
            double dist = Dist(CenterX, CenterY, t.CenterX, t.CenterY);
            int R = RangeTo(t);
            double P = R - ZDuel.Margin(Type), dMax = R - ZDuel.CloseBand;
            double gap = ExperimentalDodging ? ExperimentalDuelGap(t) : 0;
            bool separating = gap > 0 && dist < gap + (d.separating ? 6 : 0);
            d.experimentalGear = 0;
            if (ExperimentalDodging && !separating && TryExperimentalFeint(d, t, agro)) return DuelEnd.Expired;
            if (separating) d.feintEnd = World.Time;
            if (!separating && d.kind == ZDuelKind.Reverse)
            {                                                                                // backs up to the edge of the band, never out of range
                if (dist >= dMax - 2) return DuelEnd.Range;
                look = Math.Max(6, Math.Min(look, (int)(dMax - dist)));
            }
            Radial(t, out double rx, out double ry);
            double tx = -ry * d.sign, ty = rx * d.sign, hx, hy;
            if (ScoutSteer)
            {
                var profile = VehicleArc;
                int bendLength = profile.Length > 0 ? profile.Length : 34;
                double inward = Math.Max(-.58, Math.Min(.88, (dist - P + 6) / bendLength));
                if (d.kind == ZDuelKind.Flank) inward = Math.Max(inward, Math.Min(.33, (dist - P + 16) / 37));
                if (d.kind == ZDuelKind.Reverse) inward = Math.Min(inward, -.43);
                if (d.seq <= 1 && World.Time - d.start < .35 && dist > ZPathing.MinSpacing(this, t) + 22)
                    inward = Math.Max(inward, .18);
                double lateral = Math.Sqrt(1 - inward * inward);
                hx = tx * lateral - rx * inward; hy = ty * lateral - ry * inward;
            }
            else switch (d.kind)
            {
                case ZDuelKind.Reverse: hx = rx; hy = ry; break;
                case ZDuelKind.Flank: hx = d.fx; hy = d.fy; break;
                case ZDuelKind.Close when dist > P: hx = tx * 0.55 - rx * 0.85; hy = ty * 0.55 - ry * 0.85; break;
                default:
                {
                    double k = Math.Max(-0.7, Math.Min(0.7, -(dist - P) / 24.0));          // spiral toward the preferred range
                    hx = tx + rx * k; hy = ty + ry * k; break;
                }
            }
            if (separating)
            {
                hx = rx + tx * .35; hy = ry + ty * .35;
            }
            else if (ExperimentalDodging && Behavior[ZBehaviorKey.ExperimentalCurveVariance] > 0 && d.kind != ZDuelKind.Reverse)
            {
                double variety = Behavior[ZBehaviorKey.ExperimentalCurveVariance] / 100;
                double phase = (World.Time - d.start) * (3.6 + d.curveVariation * 2.2) + (Id % 7) * .31;
                double bend = variety * (.22 + .66 * d.curveVariation) * ExperimentalCurvePulse(phase);
                if (dist > dMax) bend = Math.Min(0, bend);
                hx += rx * bend; hy += ry * bend;
            }
            else if (BehaviorCombatFlow && d.kind != ZDuelKind.Reverse)
            {
                // Alternate short inward/outward feints within the larger committed arc.
                // Bias back inside the ring near the edge. The normal route checks still apply.
                double phase = ((World.Time - d.start) + (Id % 7) * .09) % 1.4;
                double feint = phase < .7 ? .32 : -.32;
                if (phase < .16 || phase >= .7 && phase < .86) feint *= 2;
                if (dist > dMax) feint = Math.Min(0, feint);
                hx += rx * feint; hy += ry * feint;
            }
            double hl = Math.Sqrt(hx * hx + hy * hy); hx /= hl; hy /= hl;
            if (DodgeRadar) return RadarDuelAim(d, t, agro, hx, hy, look, separating);
            double speed = ScoutSteer ? Math.Sqrt((double)Dx * Dx + (double)Dy * Dy) : 0;
            int aimX = 0, aimY = 0;
            double best = double.NegativeInfinity;
            double continuity = VehicleArc.Length > 0 ? VehicleArc.Ease : .80;
            foreach (double deg in ScoutSteer && dist > P - 6 ? ScoutTurn : RotTry)
            {
                double a = deg * Math.PI / 180 * d.sign, c = Math.Cos(a), s = Math.Sin(a);
                double ux = hx * c - hy * s, uy = hx * s + hy * c;
                double score = speed > .001 ? c + continuity * (ux * Dx + uy * Dy) / speed : c;
                if (score <= best) continue;
                if (!DuelHeadingOk(t, ux, uy, look, agro, out int ex, out int ey)) continue;
                if (look > ZDuel.LookPx)
                {                                                                            // (choice test: steer at the normal distance)
                    double cx = PosX + (WidthPix >> 1), cy = PosY + (HeightPix >> 1);
                    ex = (int)Math.Round(cx + ux * ZDuel.LookPx); ey = (int)Math.Round(cy + uy * ZDuel.LookPx);
                }
                best = score; aimX = ex; aimY = ey;
                if (speed <= .001 || score > .96 + continuity) break;
            }
            if (!double.IsNegativeInfinity(best))
            {
                if (separating && !d.separating) ExperimentalSeparations++;
                d.separating = separating;
                SetTarget(aimX, aimY); SetVelocity();
                d.nextAim = World.Time + (BehaviorCombatFlow ? .16 : ZDuel.AimInterval);
                return DuelEnd.Expired;
            }
            return DuelEnd.Blocked;
        }

        /// <summary>Headings tried around the manoeuvre's own (deg, x the arc sign): a wall or a unit bends the manoeuvre
        /// (it slides along) before it ends it.</summary>
        static readonly double[] RotTry = { 0, 15, -15, 30, -30, 45, -45, 60, -60 };

        /// <summary>A heading is valid when the unit's box swept `look` px along it stays on free vehicle tiles (water, cliffs,
        /// rocks, buildings and the map edge are walls) and out of bridge / lane keep-clear areas, and the end point keeps the
        /// target in range with a clear line of fire, does not close on another unit and (AGRO) stays in Zod's agro leash.</summary>
        bool DuelHeadingOk(ZObject t, double ux, double uy, int look, bool agro, out int ex, out int ey, int gear = 0)
        {
            double cx = PosX + (WidthPix >> 1), cy = PosY + (HeightPix >> 1);
            ex = (int)Math.Round(cx + ux * look); ey = (int)Math.Round(cy + uy * look);
            var lanes = World.Pathing != null && World.Pathing.Enabled ? World.Pathing : null;
            if (DodgeRadar && (gear != 0 && RadarRunway(ux, uy, look, gear) < look * .55)) return false;
            for (int s = 4; !DodgeRadar; s += 4)
            {
                if (s > look) s = look;
                double px = cx + ux * s, py = cy + uy * s;
                if (!DuelBoxFree((int)Math.Floor(px) - (WidthPix >> 1), (int)Math.Floor(py) - (HeightPix >> 1))) return false;
                if (lanes != null && lanes.DuelLaneAt((int)px, (int)py)) return false;
                if (s >= look) break;
            }
            double de = Dist(ex, ey, t.CenterX, t.CenterY);
            if (de > RangeTo(t) - ZDuel.EndSlack) return false;
            double hardGap = ZPathing.MinSpacing(this, t) + 8;
            double desiredGap = ExperimentalDodging ? ExperimentalDuelGap(t) : 0;
            if (desiredGap > 0)
            {
                double startGap = Dist(CenterX, CenterY, t.CenterX, t.CenterY);
                if (de < Math.Max(hardGap, desiredGap) && de <= startGap) return false;
                double closest = Math.Clamp((t.CenterX - cx) * ux + (t.CenterY - cy) * uy, 0, look);
                double ax = cx + ux * closest - t.CenterX, ay = cy + uy * closest - t.CenterY;
                double floor = Math.Max(0, Math.Min(startGap, desiredGap) - 1);
                if (ax * ax + ay * ay < floor * floor) return false;
            }
            else if (de < hardGap) return false;
            if (!t.IsDestroyableImpass && !t.ShuttleAirborne && World.EngageBarrierBetween(ex, ey, t.CenterX, t.CenterY)) return false;   // DV118: not for the flying shuttle
            if (LosActive && !World.Sight.ClearFrom(ex, ey, 0, t)) return false;          // DV23: the end point keeps a clear line
            if (agro)
            {
                double lim = World.S.agro_distance + ZDuel.AgroLeash, dn = Dist(CenterX, CenterY, cur.agroX, cur.agroY), dl = Dist(ex, ey, cur.agroX, cur.agroY);
                if (dl > lim && dl > dn) return false;
            }
            if (DodgeRadar) return true; // The curved forecast already sweeps the moving units and terrain.
            foreach (var o in World.Objects)
            {
                if (o == this || o == t || !o.IsUnit || o.Destroyed || o.KillAt >= 0) continue;
                if (Math.Abs(o.CenterX - ex) > 64 || Math.Abs(o.CenterY - ey) > 64) continue;
                double need = ZPathing.MinSpacing(this, o) + 4, dnow = Dist(CenterX, CenterY, o.CenterX, o.CenterY), dend = Dist(ex, ey, o.CenterX, o.CenterY);
                if (dend < need && dend < dnow) return false;
            }
            return true;
        }

        /// <summary>ZReach.BoxFree on the vehicle grid with rocks (box shrunk by 1 px like Zod's WithinImpassable, on the map).</summary>
        bool DuelBoxFree(int x, int y, int margin = 0)
        {
            var pf = World.Path;
            int w = WidthPix - 2 + 2 * margin, h = HeightPix - 2 + 2 * margin;
            x += 1 - margin; y += 1 - margin;
            if (x < 0 || y < 0 || x + w >= pf.WidthPix || y + h >= pf.HeightPix) return false;
            for (int j = y >> 4; j <= (y + h - 1) >> 4; j++)
                for (int i = x >> 4; i <= (x + w - 1) >> 4; i++)
                    if (!pf.TilePassableGrid(i, j, false, false)) return false;
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>OpenZ deviation DV9 (vehicle duel manoeuvres, ZObject.Duel.cs). OFF = Zod exact (the attacker stops and fires).
        /// Static like SnipeDeviation / FortGunDeviation; ZGame sets it at every start (PlayerPrefs oz_duel_sim, oz_zod_exact).</summary>
        public static bool DuelDeviation = true;
        /// <summary>The duel layer's own seeded stream (ZWorld.Create: from the world seed), so Zod's rand() stream (Rng) is never
        /// drawn by it.</summary>
        public ZRng DuelRng;
        internal ZRng DuelRandom => DuelRng ??= new ZRng(104729);
    }

    public sealed partial class ZPathing
    {
        /// <summary>DV9: the point lies in a bridge / one-lane passage keep-clear area (no duel manoeuvres there).</summary>
        internal bool DuelLaneAt(int x, int y) => Lanes.Count > 0 && KeepClearAt(x, y) != null;
        internal bool CrossesDuelLane(int x, int y, int ex, int ey)
        {
            if (Lanes.Count == 0) return false;
            int dx = ex - x, dy = ey - y;
            int n = (Math.Max(Math.Abs(dx), Math.Abs(dy)) + 3) / 4;
            for (int i = 0; i <= n; i++)
            {
                double u = (double)i / Math.Max(1, n);
                double px = x + dx * u, py = y + dy * u;
                foreach (var lane in LanesNear(px, py))
                    if (px >= lane.KX0 - 3 && px < lane.KX1 + 3 &&
                        py >= lane.KY0 - 3 && py < lane.KY1 + 3) return true;
            }
            return false;
        }
    }
}

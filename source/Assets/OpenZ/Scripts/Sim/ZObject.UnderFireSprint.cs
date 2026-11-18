// OpenZ (GPL-3.0)
//
// THE RULE (switch ZWorld.UnderFireSprint, default on; off = the rules bit for bit as before this kit):
//   WHO   robots of the types grunt, laser and sniper (the fast robots, move_speed 14, that walk and fire: DV57 grunt / laser; the sniper
//         named by the owner). Never a vehicle, a gun, a crew inside a vehicle, a fort defender, EvilZod. Out: tough, pyro, electrobot
//         (move_speed 12, they stand to fire) and the psycho (walks and fires, but move_speed 12: the slow class; borderline, left out).
//   WHEN  the robot (for a squad: any robot of the squad) took a hit from an enemy (ZObject.LastEnemyHit, the rules' own record of an
//         enemy's damage: shell, blast, rifle, zap, run-over) within the last UnderFireWindowTicks (100 ticks = 1.0 s), AND it moves on an
//         order (its first waypoint Move / ForceMove (attack-move included), Attack, Agro, Enter, EnterFort or PickupGrenades, and its
//         velocity is not zero), AND its pool has stamina. A standing robot gets nothing; Zod's step aside (Dodge) gets nothing.
//   WHAT  its walk speed x UnderFireSprintPct / 100 (125 = x 1.25) while boosted, put into RealMoveSpeed where Zod puts its run
//         (ProcessMoveCore), so the velocity, the drawn walk and the footsteps follow it. Zod's own run (x 1.8: a flag run, an enter run,
//         the fort door, the step aside for a vehicle) and the crocodile hurry are faster and win (the larger factor, never both); the
//         first-person sprint mark (DV178, x 1.5) wins too. Nothing else changes: no order, path, target, facing or random draw; the step
//         aside (DodgeMissile) is planned with the plain speed (UnderFirePlanSpeed). Firing while walking is DV57's, unchanged.
//   POOL  per squad (its leader; a lone robot is its own leader), whole numbers in sixths of a tick: full = UnderFirePoolMax (1200 = 200
//         ticks = 2.0 s of boost); -6 per boosted tick; +1 per tick NOT boosted (1 s of boost per 6 s, empty to full in 12 s). A boost runs
//         on while the conditions hold and the pool lasts; a new one needs UnderFireRestart (900 = 1.5 s of boost; 9 s of rest from empty) in the pool (lead, 7 Dec: no
//         pulsing). So a squad under steady fire hurries about 2 s, then walks; while the fire goes on, a 1.5 s hurry about every 10.5 s.
//   SQUADS the members follow their leader's state (Zod's own run works the same way, RunSpeed: Leader.IsRunning), so a squad hurries
//         together and keeps its V (no member runs ahead of its slot and waits).
// Deterministic: the rules' tick clock (ZWorld.TickIndex), whole numbers for the window and the pool, the factor 1.25 is exact in binary,
// object order, no random draw, no Unity, nothing from the view. Both teams, every level and difficulty, the computer players and the
// Unit editor alike. View: nothing new (UnitView already plays the walk clip at the drawn body's real speed and AudioDirector steps by
// distance walked); test player: -ozunderfire 0|1 (View/OzUnderFireArgs.cs); ZGame: off in 'Zod exact'.
using System;

namespace OpenZ.Sim
{
    public partial class ZObject
    {
        /// <summary>N97: the squad's pool (sixths of a tick; only the leader's is used), the boost on this tick, the plain speed while the
        /// factor is in RealMoveSpeed, the last tick a hit of an enemy was seen on the squad, the last LastEnemyHit this robot saw.</summary>
        int ufPool = ZWorld.UnderFirePoolMax; bool ufOn, ufInSpeed; double ufPlain; long ufHitTick = -1000000; double ufSeenHit = -100;

        /// <summary>N97, for the checks (no rule reads them): the squad's pool now (sixths of a tick), the boost this tick.</summary>
        public int UnderFirePool => (Leader ?? this).ufPool;
        public bool UnderFireBoosted => UnderFireNow;

        /// <summary>N97: the types the rule is for (the fast robots that walk and fire; the owner's sniper).</summary>
        public static bool UnderFireType(string type) => type == "grunt" || type == "laser" || type == "sniper";

        /// <summary>N97: a robot of the rule's types that can take it at all (switch on, a team's own, not a fort defender, not EvilZod).</summary>
        bool UnderFireUnit => ZWorld.UnderFireSprint && Kind == ZKind.Robot && UnderFireType(Type) && Owner != Team.Neutral && !IsFortDefender && !IsEvilZod;

        /// <summary>N97: the boost is on for this robot this tick (the squad leader's state; a lone robot is its own leader).</summary>
        bool UnderFireNow => UnderFireUnit && (Leader != null ? Leader.ufOn : ufOn) && !SprintNow;

        /// <summary>N97: the squad leader moves on an order now (a plain walk, an attack-move, an attack, a chase, an enter, the fort door,
        /// a grenade pickup); never a standing robot, never Zod's step aside.</summary>
        bool UnderFireMoving()
        {
            if (Waypoints.Count == 0 || !IsMoving || KillAt >= 0 || Stunned) return false;
            switch (Waypoints[0].mode)
            {
                case WpMode.Move: case WpMode.ForceMove: case WpMode.Attack: case WpMode.Agro:
                case WpMode.Enter: case WpMode.EnterFort: case WpMode.PickupGrenades: return true;
                default: return false;
            }
        }

        /// <summary>ProcessServer, every tick right after Zod's own stamina step: a new enemy hit on this robot is noted on its squad; the
        /// squad leader then decides the boost of this tick and runs the pool. Switch off: returns at once (only its own off flag is
        /// written; no field another rule or the fingerprint reads).</summary>
        void UnderFireStep()
        {
            if (!UnderFireUnit) { ufOn = false; return; }
            var head = Leader ?? this;
            long now = World.TickIndex;
            if (LastEnemyHit != ufSeenHit) { ufSeenHit = LastEnemyHit; head.ufHitTick = now; World.UnderFireHitsSeen++; }
            if (Leader != null) return;                                                         // a member: its leader's pool and state
            bool want = !Destroyed && now - ufHitTick <= ZWorld.UnderFireWindowTicks && UnderFireMoving();
            bool start = !ufOn && want && ufPool >= ZWorld.UnderFireRestart;
            ufOn = (ufOn && want && ufPool > 0) || start;
            if (start) World.UnderFireStarts++;
            if (ufOn) { ufPool -= ZWorld.UnderFireDrain; if (ufPool < 0) ufPool = 0; World.UnderFireTicks++; }
            else if (ufPool < ZWorld.UnderFirePoolMax) ufPool++;
        }

        /// <summary>ProcessMoveCore's speed: Zod's (plain x run); while the boost is on, plain x the larger of Zod's factor and 1.25.
        /// Switch off / no boost: exactly Zod's product (the same multiplications in the same order).</summary>
        double UnderFireSpeed(double plain, double run)
        {
            double zod = plain * run;
            if (!UnderFireNow || run >= ZWorld.UnderFireSprintPct / 100.0) { ufInSpeed = false; return zod; }
            ufInSpeed = true; ufPlain = zod;
            World.UnderFireSteps++;
            return plain * (ZWorld.UnderFireSprintPct / 100.0);
        }

        /// <summary>DodgeMissile: the step aside is planned with the plain speed (the boost never lengthens it).</summary>
        double UnderFirePlanSpeed(double v) => ufInSpeed && v == RealMoveSpeed ? ufPlain : v;
    }

    public sealed partial class ZWorld
    {
        /// <summary>1.6 kit rules16_underfire_sprint (N97) switch: fast robots hurry for a moment under fire. Default on (View/ZGame.cs: off in
        /// 'Zod exact'; test player -ozunderfire 0|1). False = the rules exactly as before the kit.</summary>
        public static bool UnderFireSprint = true;
        /// <summary>N97 numbers: the hurry in percent of the walk; the hit window (ticks); the pool in sixths of a tick (full = 2.0 s of boost),
        /// its drain per boosted tick (6: one tick of boost) and the pool a new boost needs (1.5 s). Refill: 1 per tick not boosted.</summary>
        public const int UnderFireSprintPct = 125, UnderFireWindowTicks = 100, UnderFirePoolMax = 1200, UnderFireDrain = 6, UnderFireRestart = 900;
        /// <summary>N97 statistics (checks; no rule reads them): boosts started, squad-ticks boosted, move steps with the factor, hits seen.</summary>
        public int UnderFireStarts, UnderFireTicks, UnderFireSteps, UnderFireHitsSeen;

        /// <summary>N97 held off (older counted checks and Zod parity rows that want the rules without it).</summary>
        public static IDisposable UnderFireSprintOff() => new UnderFireSprintHold();
        sealed class UnderFireSprintHold : IDisposable
        {
            readonly bool was = UnderFireSprint;
            public UnderFireSprintHold() { UnderFireSprint = false; }
            public void Dispose() { UnderFireSprint = was; }
        }
    }
}

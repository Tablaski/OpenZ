using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                    
                                                                                                                                   
                                                                                                                                    
                                                                                                                              
                                                                                                                              
                      
                            
                                                                                                                                        
                                                                                                                                     
                                                                                                                                       
                                                                                                                                   
                                                                                                                                             
                                                                                                                               
                                                                                                                     
                                                                                                                                               
                                                                                                                                         
                                                                                                         
                                                                                                                                         
                                                                                                                                   
                                                                          
                                                                                                                                        
                                                                                                                                            
                                                                                                                                            
                                                                                                                                          
                                                                                                                                           
                                                                                                                                        
                                                                                                                                         
                                                                                                                                   
                           
               
                                                                                                                                      
                                                                                                                                   
                                                                                                                                    
                                 
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV168 the run into the enemy fort from near its gate (off in the rule file; View/ZGame.cs turns it on at every start
        /// unless 'Zod exact').</summary>
        public static bool FortAutoRushDeviation = false;
        /// <summary>DV168: px from the gate's exit point within which an idle robot of a human team runs in (4 tiles).</summary>
        public const int FortAutoRushPx = 64;
        /// <summary>DV168: px from the gate's exit point within which a living enemy robot, vehicle or ground gun keeps the robots out (6 tiles).</summary>
        public const int FortAutoRushClearPx = 96;
        /// <summary>DV168: the check runs every this many ticks (0.1 s).</summary>
        public const int FortAutoRushEveryTicks = 10;
        /// <summary>DV168: ticks a robot it sent (or tried to send) is left alone (3 s).</summary>
        public const int FortAutoRushRetryTicks = 300;

        /// <summary>DV168 statistics (checks, Play log): ENTER_FORT orders the rule gave, per team (index = (int)Team).</summary>
        public readonly int[] FortAutoRushOrdersOf = new int[4];
        /// <summary>DV168 statistics: every order the rule gave.</summary>
        public int FortAutoRushOrders { get; private set; }
        /// <summary>DV168 statistics: robots in reach of a gate whose way in was closed, per check.</summary>
        public int FortAutoRushBlocked { get; private set; }
        /// <summary>DV168 statistics: robots in reach of a gate that was defended (an enemy within FortAutoRushClearPx of it), per check.</summary>
        public int FortAutoRushDefended { get; private set; }
        /// <summary>DV168 statistics: orders the world refused (none expected: every condition of SEND_WAYPOINTS is checked first).</summary>
        public int FortAutoRushRefused { get; private set; }
        /// <summary>DV168 statistics: the tick of the last order the rule gave (-1 = none).</summary>
        public long FortAutoRushLastTick { get; private set; } = -1;

        /// <summary>DV168, for the view's log only (no rule reads it): a robot was sent (world, the robot, the fort, its distance to the
        /// gate's exit point in px).</summary>
        public static event Action<ZWorld, ZObject, ZObject, int> FortAutoRushSent;

        readonly List<ZObject> fortAutoRushForts = new List<ZObject>();
        readonly List<(ZObject u, ZObject f, int d)> fortAutoRushSend = new List<(ZObject, ZObject, int)>();

        /// <summary>DV168, at the start of every tick (after DV165's last defense, before the objects run).</summary>
        void FortAutoRushTick()
        {
            if (!FortAutoRushDeviation || GameOver || TickIndex % FortAutoRushEveryTicks != 0) return;
            if (!IsHumanTeam(Team.Red) && !IsHumanTeam(Team.Blue)) return;                          // a computer match: nothing to do
            fortAutoRushForts.Clear();
            for (int i = 0; i < Objects.Count; i++) { var f = Objects[i]; if (f.IsFort && !f.Destroyed && f.Owner != Team.Neutral) fortAutoRushForts.Add(f); }
            if (fortAutoRushForts.Count == 0) return;
            fortAutoRushSend.Clear();
            for (int i = 0; i < Objects.Count; i++)
            {
                var u = Objects[i];
                if (!FortAutoRushIdle(u)) continue;
                var f = FortAutoRushNearest(u, out int d2);
                if (f == null) continue;
                if (!FortAutoRushWayIn(u, f)) { FortAutoRushBlocked++; continue; }
                if (FortAutoRushDefender(u.Owner, f) != null) { FortAutoRushDefended++; continue; }
                fortAutoRushSend.Add((u, f, ISqrt(d2)));
            }
            foreach (var (u, f, d) in fortAutoRushSend)
            {
                u.FortAutoRushRetry = TickIndex + FortAutoRushRetryTicks;
                f.GetCreationMovePoint(out int ex, out int ey);
                var wp = new ZWaypoint { mode = WpMode.EnterFort, refId = f.Id, x = ex, y = ey, attackTo = false };   // the player's gate click (View/PlayerInput.cs BuildWaypoint)
                bool ok = SendWaypoints(u.Owner, u, new[] { wp }) && u.Waypoints.Count > 0 && u.Waypoints[0].mode == WpMode.EnterFort && u.Waypoints[0].refId == f.Id;
                if (!ok) { FortAutoRushRefused++; continue; }
                FortAutoRushOrders++; FortAutoRushOrdersOf[(int)u.Owner & 3]++; FortAutoRushLastTick = TickIndex;
                FortAutoRushSent?.Invoke(this, u, f, d);
            }
        }

        /// <summary>DV168: a squad leader of a human team, standing without an order of the player.</summary>
        bool FortAutoRushIdle(ZObject u)
        {
            if (u.Kind != ZKind.Robot || u.IsMinion || u.Destroyed || u.KillAt >= 0 || u.Owner == Team.Neutral) return false;
            if (!u.CanMove || u.Stunned || u.IsFortDefender || u.EvilGuarding || u.Patrolling || u.HoldPosition || u.ExitWalking(Time)) return false;
            if (u.FortAutoRushRetry > TickIndex || !IsHumanTeam(u.Owner)) return false;
            foreach (var w in u.Waypoints) if (w.playerGiven || w.mode == WpMode.EnterFort) return false;   // the player's order always wins
            return true;
        }

        /// <summary>DV168: the nearest living fort u may enter whose gate exit point is within FortAutoRushPx of u's centre (object order on a tie).</summary>
        ZObject FortAutoRushNearest(ZObject u, out int d2)
        {
            ZObject best = null; long bd = (long)FortAutoRushPx * FortAutoRushPx + 1;
            foreach (var f in fortAutoRushForts)
            {
                if (!f.CanEnterFort(u.Owner) || !f.GetCreationMovePoint(out int ex, out int ey)) continue;
                long dx = u.CenterX - ex, dy = u.CenterY - ey, dd = dx * dx + dy * dy;
                if (dd < bd) { bd = dd; best = f; }
            }
            d2 = best == null ? 0 : (int)bd;
            return best;
        }

        /// <summary>DV168: Zod's straight robot walk (rocks closed) is free from u's centre to the gate's exit point and from there through the
        /// gate to the creation point inside.</summary>
        bool FortAutoRushWayIn(ZObject u, ZObject f)
        {
            if (!f.GetCreationMovePoint(out int ex, out int ey) || !f.GetCreationPoint(out int cx, out int cy)) return false;
            return Path.DirectPathPossible(u.CenterX, u.CenterY, ex, ey, true, false) && Path.DirectPathPossible(ex, ey, cx, cy, true, false);
        }

        /// <summary>DV168: the first living enemy (of `team`) robot, vehicle or ground gun within FortAutoRushClearPx of fort f's gate exit point, in
        /// object order (null = the gate is clear). Not counted: a roof defender, a gun on a fort's tower spot, a unit inside a building, a crane at work.</summary>
        public ZObject FortAutoRushDefender(Team team, ZObject f)
        {
            if (f == null || !f.GetCreationMovePoint(out int ex, out int ey)) return null;
            const long r2 = (long)FortAutoRushClearPx * FortAutoRushClearPx;
            for (int i = 0; i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (!o.IsUnit || o.Owner == team || o.Owner == Team.Neutral || o.Destroyed || o.KillAt >= 0) continue;
                long dx = o.CenterX - ex, dy = o.CenterY - ey;
                if (dx * dx + dy * dy > r2) continue;
                if (o.IsFortDefender || o.IsTowerGun) continue;                                       // the fort's own defences on its roof and towers
                if (o.Type == "crane" && o.Waypoints.Count > 0 && o.Waypoints[0].mode == WpMode.CraneRepair) continue;   // a crane at work
                if (FortAutoRushInBuilding(o)) continue;
                return o;
            }
            return null;
        }

                                                                                                                                                          
                                                                                               
        bool FortAutoRushInBuilding(ZObject o)
        {
            for (int i = 0; i < Objects.Count; i++)
            {
                var b = Objects[i];
                if (b.Kind != ZKind.Building || b.Destroyed || b.IsBridge) continue;
                int h = b.IsFort ? 9 * 16 : b.HeightPix;
                if (o.CenterX >= b.LocX && o.CenterX < b.LocX + b.WidthPix && o.CenterY >= b.LocY && o.CenterY < b.LocY + h) return true;
            }
            return false;
        }

        /// <summary>DV168: the point (x, y) is within FortAutoRushPx of fort f's gate exit point (the checks, the view's gate zone).</summary>
        public static bool FortAutoRushInReach(ZObject f, int x, int y)
        {
            if (f == null || !f.GetCreationMovePoint(out int ex, out int ey)) return false;
            long dx = x - ex, dy = y - ey;
            return dx * dx + dy * dy <= (long)FortAutoRushPx * FortAutoRushPx;
        }

        static int ISqrt(int v) { int r = 0; while ((long)(r + 1) * (r + 1) <= v) r++; return r; }

                                                                                                                                         
        public static IDisposable FortAutoRushOff() => new FortAutoRushHold();
        sealed class FortAutoRushHold : IDisposable
        {
            readonly bool was = FortAutoRushDeviation;
            public FortAutoRushHold() { FortAutoRushDeviation = false; }
            public void Dispose() { FortAutoRushDeviation = was; }
        }
    }

    public partial class ZObject
    {
        /// <summary>DV168: the tick before which the fort run from near the gate leaves this robot alone (Sim/ZWorld.FortAutoRush.cs).</summary>
        internal long FortAutoRushRetry;
    }
}

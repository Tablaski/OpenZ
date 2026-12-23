using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                       
                                                                                                                           
                                                                                                                                               
                                                                                                                                           
                                                                                                                                         
                                                                                                                   
                                                                                                                    
                                                                                                                                           
                                                                                                                                           
                                                                                                                     
                                                                                                                                             
                                                                                                                                            
                                                                                                                                                
                                                                                                 
                  
    public sealed partial class ZBot
    {
        ZBot26 brain26;
                                                                                                                                  
        public ZBot26 Brain26 => brain26;

        // ---- DV214 statistics (the counted check and the bot match reports)
        public int B26Orders { get; private set; }
        public int B26Rejected { get; private set; }
        public int B26Stops { get; private set; }
        public int B26Builds { get; private set; }
        public int B26Cancels { get; private set; }
        public int B26Placed { get; private set; }
        public int B26Ejects { get; private set; }
        /// <summary>Orders by waypoint mode: index (int)mode + 1 (None = 0, Move = 1, ... PickupGrenades = 10).</summary>
        public readonly int[] B26ByMode = new int[12];

                                                                                                                
        void Tick2026()
        {
            if (ClientView) ObserveRelays();                  // as the classic tick: the known waypoints the reused plans read
            if (sgBuilt.Count > 0) sgBuilt.Clear();           // the strike groups never run here: their list of built units must not grow
            CpuShuttleTick();                                 // DV138, as it is
            CpuRepairTick();                                  // DV137, as it is
            if (W.Time + TIME_EPS >= nextAiTime) { nextAiTime = W.Time + AI_INTERVAL; Purge(); }   // once a second, as the classic tick
            if (Ignored || W.GameOver) return;
            if (brain26 == null) brain26 = new ZBot26(W, this, Team, rng.Next(1 << 30));
            brain26.Tick();
        }

        // ------------------------------------------------------------------ the brain's commands (the player's command layer)
                                                                                                                                                       
        internal bool Send26(ZObject u, ZWaypoint wp)
        {
            if (u == null) return false;
            if (!W.SendWaypoints(Team, u, new[] { wp })) { B26Rejected++; return false; }
            if (ClientView) Relay(u);
            bool kept = false;
            for (int i = 0; i < u.Waypoints.Count; i++)
            {
                var x = u.Waypoints[i];
                if (x.mode == wp.mode && x.refId == wp.refId && x.x == wp.x && x.y == wp.y) { kept = true; break; }
            }
            if (!kept) { B26Rejected++; return false; }
            B26Orders++;
            int mi = (int)wp.mode + 1; if (mi >= 0 && mi < B26ByMode.Length) B26ByMode[mi]++;
            if (Verbose) Log.Add($"{W.Time:F0}s {Team} 2026 {u.Type}#{u.Id} -> {wp.mode} #{wp.refId} ({wp.x / 16},{wp.y / 16})");
            return true;
        }

        /// <summary>Two waypoints in one order (a move, then an attack): the driver crossfire.</summary>
        internal bool Send26(ZObject u, ZWaypoint first, ZWaypoint second)
        {
            if (u == null) return false;
            if (!W.SendWaypoints(Team, u, new[] { first, second })) { B26Rejected++; return false; }
            if (ClientView) Relay(u);
            if (u.Waypoints.Count == 0) { B26Rejected++; return false; }
            B26Orders++;
            int mi = (int)first.mode + 1; if (mi >= 0 && mi < B26ByMode.Length) B26ByMode[mi]++;
            return true;
        }

        /// <summary>STOP (an empty waypoint list).</summary>
        internal bool Stop26(ZObject u)
        {
            if (u == null || !W.SendStop(Team, u)) return false;
            if (ClientView) Relay(u);
            B26Stops++;
            return true;
        }

        /// <summary>EXIT: an APC's passengers get out (the server's own rules).</summary>
        internal bool Eject26(ZObject v)
        {
            if (v == null || !W.Eject(Team, v)) return false;
            B26Ejects++;
            return true;
        }

                                                                                                
        internal bool Build26(ZObject b, string unit)
        {
            if (b == null || unit == null || b.CurUnit == unit) return false;
            if (b.Destroyed && ZWorld.RuinNoBuildDeviation) return false;                     // DV155: no orders for a ruin
            W.StopBuilding(Team, b);
            bool ok = W.StartBuilding(Team, b, unit);
            B26Builds++;
            Log.Add($"{W.Time:F0}s {Team} 2026 {b.Type}({b.LocX / 16},{b.LocY / 16}) L{b.Level} -> build {unit}{(ok ? "" : " (refused)")}");
            return ok;
        }

                                                                                                                  
        internal bool CancelLast26(ZObject b)
        {
            if (b == null || b.Queue.Count == 0) return false;
            int i = b.Queue.Count - 1;
            if (!W.CancelBuildingQueue(Team, b, i, b.Queue[i])) return false;
            B26Cancels++;
            return true;
        }

                                                                                                             
        internal bool StopBuild26(ZObject b)
        {
            if (b == null || !b.Building) return false;
            if (!W.StopBuilding(Team, b)) return false;
            B26Cancels++;
            return true;
        }

                                                                                              
        internal bool Place26(ZObject b, int tx, int ty)
        {
            if (b == null || b.StoredCannons.Count == 0) return false;
            var c = W.PlaceCannon(Team, b, tx, ty, 0);
            if (c == null) return false;
            B26Placed++;
            Log.Add($"{W.Time:F0}s {Team} 2026 placed {c.Type}#{c.Id} at ({tx},{ty}){(c.Ejectable ? "" : " (tower)")}");
            return true;
        }

        // ------------------------------------------------------------------ reused classic knowledge, read only
                                                                                                                           
        internal bool CraneJob26(ZObject t) => t != null && CraneJob(t);

        /// <summary>DV46: the Electrobot claim's round (once per production pass) and its pick for a producer.</summary>
        internal void ElectrobotRound26() => ElectrobotRound();
        internal string ElectrobotPick26(ZObject b, string pick) => ElectrobotPick(b, pick);

        /// <summary>A spot unit u can stand on lies within `tiles` of (x, y), on the unit's own grid as it is now (bridges as they stand, the
        /// Bizon's amphibious grid, the computer's heavy-ice grid), as DV199's BigTankReaches; a unit off the graph: the bot's regions. A heavy
        /// tank or Mammoth is never sent where only an ice crossing reaches (DV213).</summary>
        internal bool Reaches26(ZObject u, int x, int y, int tiles)
        {
            if (u == null) return false;
            bool robot = u.Kind == ZKind.Robot;
            if (!robot && !IceLandReach(u, x, y, tiles)) return false;
            bool zod = InSameRegion(u.LocX + 8, u.LocY + 8, x, y, robot);
            var reach = W.Pathing?.Reach;
            if (reach == null) return zod;
            int k = robot ? ZPathFinder.GridZod : W.IceReachKind(u);   // 1.6 kit l10_polish_ice: the open grid when the team may get a ford permit now (Sim/ZWorld.Ice.cs)
            using (W.Path.Kind(k))
            {
                int c = reach.UnitComp(u, false);
                if (c < 0) return zod;
                                                                                                                                                     
                // the same one the classic computer asks in BigTankReaches): one vehicle per claim window, never several in one tick; the
                // brain's other vehicles (and the up to 2 of its group, ZBot26.Group asks Reach for each) get false and pick another target.
                // Robots, every other unit and every other level: true (the answer as before).
                return reach.Nearest(x, y, robot, false, c, out _, out _, Math.Max(1, tiles)) && W.IceFordAfterReach(u, x, y, Math.Max(1, tiles));
            }
        }
    }
}

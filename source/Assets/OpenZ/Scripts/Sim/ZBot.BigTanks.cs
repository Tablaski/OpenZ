using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                 
                                                                                                                             
                                                                                                                                             
                                                                                                                                               
                                                                                                                                 
                                                                                                                                                
                                                                                                                                             
                                                                                                                                        
                                                                                                                                               
                                                                                                                                           
                                                                                                                                            
                                                                                                                                        
                                                                                                                           
                                                                                                                                         
                                                                                                                                                  
                                                                                                                                                  
                                                                                                                                         
                                                                                                                                              
                                                                                                                                             
                                                                                                      
                                                                                                                                              
                                                                                                                                               
                                                                                                                              
                                                
                                                                                                                                               
                                                                                                                                             
                                                                                                                                              
                                                                                                     
                  
    public sealed partial class ZBot
    {
        /// <summary>DV199: a target's point counts as reached from this many tiles (flags, boxes, repair entrances).</summary>
        public const int BigTankReachTiles = 2;
        /// <summary>DV199: this unit is a big tank the row applies to.</summary>
        public static bool BotBigTank(ZObject u) => ZWorld.BotBigTanksDeviation && u != null && u.Kind == ZKind.Vehicle && ZBigTanks.Is(u.Type);

        /// <summary>DV199 statistics (checks): pairs the live test refused that Zod's regions allowed, and pairs it allowed that they refused.</summary>
        public int BigTankPairsDropped { get; private set; }
        public int BigTankPairsAdded { get; private set; }

        /// <summary>DV199, ZBot.MatchTargets_3 / FinishGame: the region test of unit u and target t at point (tx, ty).</summary>
        bool BotPairRegion(ZObject u, ZObject t, int ux, int uy, int tx, int ty)
        {
            bool zod = InSameRegion(ux, uy, tx, ty, u.Kind == ZKind.Robot);
            // Hovercraft use their own connected water and land grid for capture,
            // combat and repair. Keep the land fleet and its counters separate.
            bool hover = u.IsHovercraft;
            if (!hover && !BotBigTank(u)) return zod || !W.IceCpuGated(u) ? zod : IceFordPair(u, t, tx, ty);   // 1.6 kit l10_polish_ice (skeptic): the classic computer's other vehicles may take ONE target over a ford (Sim/ZWorld.Ice.cs); no ice / switch off: Zod's answer as before
            int tiles = BigTankReachTiles;
            if (t != null)
            {
                if (t.Kind == ZKind.Building) tiles = t.IsFort ? Math.Max(t.WidthPix, t.HeightPix) / 32 + 2 : Math.Max(t.WidthPix, t.HeightPix) / 32 + 1;
                else if (t.Kind != ZKind.MapItem) tiles = Math.Max(BigTankReachTiles, u.AttackRadius / 16);
            }
            bool live = BigTankReaches(u, tx, ty, tiles, zod);
            if (hover) return live;
            if (live != zod) { if (live) BigTankPairsAdded++; else BigTankPairsDropped++; }
            return live;
        }

                                                                                                                                            
                                                                                                                                                  
                                                                                                                                                      
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                        
                                                                                                                                            
                                                                                                                                 
                                                                                                                                                   
        public int IceFordPairs { get; private set; }

        bool IceFordPair(ZObject u, ZObject t, int tx, int ty)
        {
            if (!W.IceCpuPermitFree(u.Owner)) return false;
            int tiles = BigTankReachTiles;
            if (t != null)
            {
                if (t.Kind == ZKind.Building) tiles = t.IsFort ? Math.Max(t.WidthPix, t.HeightPix) / 32 + 2 : Math.Max(t.WidthPix, t.HeightPix) / 32 + 1;
                else if (t.Kind != ZKind.MapItem) tiles = Math.Max(BigTankReachTiles, u.AttackRadius / 16);
            }
            if (!BigTankReaches(u, tx, ty, tiles, false)) return false;                                      
            IceFordPairs++;
            return true;
        }

        /// <summary>DV199, ZBot.CrStation: the repair entrance (ex, ey) for unit u.</summary>
        bool BotPairPoint(ZObject u, int ex, int ey)
        {
            bool zod = InSameRegion(u.LocX + 8, u.LocY + 8, ex, ey, false);
            if (u.IsHovercraft) return BigTankReaches(u, ex, ey, BigTankReachTiles, zod);
            if (!BotBigTank(u)) return zod;
            bool live = BigTankReaches(u, ex, ey, BigTankReachTiles, zod);
            if (live != zod) { if (live) BigTankPairsAdded++; else BigTankPairsDropped++; }
            return live;
        }

                                                                                                                                                     
                                                                                                                                                
                                                                        
        public const double BigTankTripStallSec = 12.0;
        public const int BigTankTripStallPx = 8;
        /// <summary>DV199 statistics (checks): repair trips of a big tank given up that way.</summary>
        public int BigTankTripsGivenUp { get; private set; }
        int bbStallUnit = -1, bbStallX, bbStallY; double bbStallAt;

        /// <summary>DV199, ZBot.CrFollow while the trip's repair waypoint is still ahead (measured case: a crane healed in the bay stood on its
        /// doorstep, the Mammoth waited at its queue spot for the rest of the match and DV137's own limit, 420 s, held it out of every order
        /// round). Given up: the computer's own command sends it back to where it was sent from (the trip's MOVE back, through the command
        /// layer as every order of the computer), the station is the trip's last choice for a period (as DV137 does when an approach gives up
        /// before the bay), and the hold ends, so the next order round has it again.</summary>
        void BigTankTripStall(ZObject u, int stationId)
        {
            if (!BotBigTank(u) || u.IsShuttle) return;
            bool busy = u.OnRepairPad(stationId) || u.InRepairBay(stationId) || u.LeavingRepairPad(stationId) || u.Stunned || u.AttackObject != null
                        || (u.PathWait != ZPathWait.None && u.PathWait != ZPathWait.Arrived);
            int dx = u.CenterX - bbStallX, dy = u.CenterY - bbStallY;
            if (busy || bbStallUnit != u.Id || dx * dx + dy * dy > BigTankTripStallPx * BigTankTripStallPx)
            { bbStallUnit = u.Id; bbStallX = u.CenterX; bbStallY = u.CenterY; bbStallAt = W.Time; return; }
            if (W.Time + TIME_EPS < bbStallAt + BigTankTripStallSec) return;
            bbStallUnit = -1;
            var back = new ZWaypoint { mode = WpMode.Move, refId = -1, x = crTrip.fromX, y = crTrip.fromY, attackTo = false, playerGiven = true };
            if (W.SendWaypoints(Team, u, new[] { back }) && ClientView) Relay(u);
            var st = W.Get(stationId);
            if (st != null && st.CanRepairUnit(Team)) { crNoBayId = st.Id; crNoBayUntil = W.Time + ZWorld.CpuRepairEverySec * EasySlowScale; }
            BigTankTripsGivenUp++;
            Log.Add($"{W.Time:F0}s {Team} DV199 repair trip given up: {u.Type}#{u.Id} stood {BigTankTripStallSec:0} s at ({u.CenterX / 16},{u.CenterY / 16}) on its way to repair#{stationId}");
            CrEnd(u, CpuRepairEnd.NoRepair);
        }

        /// <summary>A spot the big tank can stand on in its own reachability component (its own grid kind, the grids as they are now) lies within
        /// `tiles` of (x, y). No pathing layer, or the tank stands off the graph: Zod's answer.</summary>
        bool BigTankReaches(ZObject u, int x, int y, int tiles, bool zod)
        {
            if (!IceLandReach(u, x, y, tiles)) return false;   // 1.6 DV213 (kit l10_ice): never where only an ice crossing reaches (Sim/ZWorld.Ice.cs)
            var reach = W.Pathing?.Reach;
            if (reach == null) return zod;
            using (W.Path.Kind(W.IceReachKind(u)))   // 1.6 kit l10_polish_ice: the open grid when the team may get a ford permit now (Sim/ZWorld.Ice.cs)
            {
                int c = reach.UnitComp(u, false);
                if (c < 0) return zod;
                return reach.Nearest(x, y, false, false, c, out _, out _, tiles) && W.IceFordAfterReach(u, x, y, tiles);                                                                                                                                                                            
            }
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV199 switch (off = Zod's computer: a big tank's targets by Zod's regions of the map file).</summary>
        public static bool BotBigTanksDeviation = false;

        /// <summary>The checks and the parity report: DV199 held off until disposed.</summary>
        public static IDisposable BotBigTanksOff() => new BotBigTanksOffHold();
        sealed class BotBigTanksOffHold : IDisposable
        {
            readonly bool was = BotBigTanksDeviation, drive = BigTankDriveDeviation;   // 1.5 DV202 (kit l18_cpu_bigtank_r2) is held with it
            public BotBigTanksOffHold() { BotBigTanksDeviation = false; BigTankDriveDeviation = false; }
            public void Dispose() { BotBigTanksDeviation = was; BigTankDriveDeviation = drive; }
        }
    }
}

using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                          
                                                                                                                                          
                                                                                                                                         
                                                                                                                                           
                                                                                                                                             
                                                                                                                                             
                                                                                                                                           
                                                                                                                                           
                                                                                                                                         
                                                                                                                                        
                                                                                    
                  
    public partial class ZObject
    {
        // ---- station side
        /// <summary>DV62: the vehicle on (or driving off) the pad, -1 = the bay is free.</summary>
        public int RepairOccupantId = -1;
        /// <summary>DV62: the vehicle's health when it reached the pad (the heal step = (max - this) / 5 s x 0.25 s).</summary>
        public int RepairFromHealth;
        double repairNextTick, repairDoorstepUntil = -1;
        // ---- vehicle side
        int repairRetX, repairRetY; bool repairReturn, repairNoReturn;
                                                                             
        public static int PadArrivals, PadTicks, PadHealed, PadReleased, PadReturns, PadCalledOff;

        /// <summary>DV62: this vehicle stands on the pad of station `stationId` being repaired.</summary>
        public bool OnRepairPad(int stationId) => (Waypoints.Count > 0 && Waypoints[0].mode == WpMode.UnitRepair && Waypoints[0].refId == stationId && cur.stage == Stage.Repairing)
                                                  || (IsShuttle && ShuttleOnRepairPad && ShuttleRepairTarget == stationId);   // item 271 (Sim/ZWorld.ShuttleRepair.cs)
        /// <summary>DV62: this vehicle is driving off the pad of station `stationId` (healed or called off).</summary>
        public bool LeavingRepairPad(int stationId) => Waypoints.Count > 0 && Waypoints[0].mode == WpMode.UnitRepair && Waypoints[0].refId == stationId && cur.stage == Stage.RepairLeave;
        /// <summary>DV62: this vehicle holds the bay of station `stationId`: driving in, on the pad, driving off, or backing out.</summary>
        public bool InRepairBay(int stationId) => Waypoints.Count > 0 && Waypoints[0].mode == WpMode.UnitRepair && Waypoints[0].refId == stationId
            && (cur.stage == Stage.EnterBuilding || cur.stage == Stage.Repairing || cur.stage == Stage.RepairLeave || cur.stage == Stage.ExitBuilding)
            || (IsShuttle && ShuttleOnRepairPad && ShuttleRepairTarget == stationId);                     // item 271
        /// <summary>DV62: on any repair pad (view: no idle sway, no re-order by R).</summary>
        public bool OnAnyRepairPad => Waypoints.Count > 0 && Waypoints[0].mode == WpMode.UnitRepair && (cur.stage == Stage.Repairing || cur.stage == Stage.RepairLeave);
        /// <summary>DV62: the bay holds another vehicle (on the pad or still driving off it).</summary>
        public bool BayTakenFor(ZObject u) => ZWorld.RepairInPlaceDeviation && RepairOccupantId >= 0 && (u == null || RepairOccupantId != u.Id);
        /// <summary>DV62 view: the share of the repair done (0..1) for the vehicle on the pad, -1 = none.</summary>
        public float RepairPadProgress
        {
            get
            {
                if (!RepairingUnit || RepairOccupantId < 0 || World == null) return -1f;
                var u = World.Get(RepairOccupantId); if (u == null || u.MaxHealth <= 0) return -1f;
                int need = u.MaxHealth - RepairFromHealth; if (need <= 0) return 1f;
                return Math.Max(0f, Math.Min(1f, (float)((u.Health - RepairFromHealth) / (float)need)));
            }
        }

        /// <summary>DV62: where a vehicle waits for the bay: 40 px out from the entrance (the one driving off the pad stops at the entrance
        /// itself), or the entrance when that spot is blocked.</summary>
        static void RepairQueueSpot(ZObject t, ZObject u, out int x, out int y)
        {
            t.GetRepairEntrance(out x, out y);
            u.repairLane = ServiceLane(u, x, y);
            if (u.repairLane != 0) { x += u.repairLane; y += 40; return; }
            int qy = y + 40;
            if (!u.World.Path.WithinImpassable(x - (u.WidthPix >> 1) + 1, qy - (u.HeightPix >> 1) + 1, u.WidthPix - 2, u.HeightPix - 2, out _, out _, false)) y = qy;
            RepairSpotClear(u, ref x, ref y);                                                          // 1.2 item 67: a cannon keeps the vehicle off that spot: the nearest free one (ZObject.RepairSpot.cs)
        }

        void RepairTripStart()
        {
            if (repairTripLive && Waypoints.Count > 0 && Waypoints[0].Equals(repairTripWp)) return;   // 1.2 item 67: the same trip taken up again (a re-path, a dodge): its way back stays (ZObject.RepairSpot.cs)
            repairTripLive = Waypoints.Count > 0; if (repairTripLive) repairTripWp = Waypoints[0];
            repairRetX = CenterX; repairRetY = CenterY; repairNoReturn = false;
            repairReturn = ZWorld.RepairInPlaceDeviation && World != null && World.IsHumanTeam(Owner);
        }

                                                                                                                                                    
        void RepairBayArrive(ZObject t)
        {
            int ex, ey;
            if (!t.CanRepairUnit(Owner) || !CanBeRepaired() || t.RepairingUnit || t.BayTakenFor(this))
            {
                if (!t.GetRepairEntrance(out ex, out ey)) { KillWP(); return; }
                if (repairLane != 0) { ex += repairLane; ey += 40; }
                SetTarget(ex, ey); cur.stage = Stage.ExitBuilding; SetVelocity();
                return;
            }
            StopMove();
            cur.stage = Stage.Repairing;
            t.RepairOccupantId = Id; t.RepairingUnit = true; t.RepairFromHealth = Health; t.RepairType = Type;
            t.repairNextTick = World.Time + ZWorld.RepairPadTick;
            t.RepairTime = World.Time + ZWorld.RepairPadSeconds;                                      // the countdown ring (BridgeRepairBadges)
            PadArrivals++;
            World.Emit(ZEventType.RepairIn, this, t);
        }

        /// <summary>The pad and drive-off stages of the UNIT_REPAIR waypoint; true = handled this tick.</summary>
        bool RepairBayStep(double dt, ZObject t)
        {
            if (cur.stage != Stage.Repairing && cur.stage != Stage.RepairLeave) return false;
            if (Owner == Team.Neutral) { KillWP(); return true; }                                        // driver sniped on the pad
            if (cur.stage == Stage.Repairing)
            {
                if (t.RepairOccupantId != Id || !t.CanRepairUnit(Owner) || !t.RepairingUnit) RepairBayLeave(t);   // healed, or the station lost / captured
                else if (IsMoving) StopMove();
                return true;
            }
            if (!ProcessMoveOrKillWP(dt, false)) return true;
            if (!ReachedTarget()) return true;
            bool back = repairReturn && !repairNoReturn && Waypoints.Count == 1 && (repairRetX != CenterX || repairRetY != CenterY);
            KillWP();
            if (back) { Waypoints.Add(ZWaypoint.Move(repairRetX, repairRetY, false)); UpdatedWaypoints = true; PadReturns++; }
            return true;
        }

        void RepairBayLeave(ZObject t)
        {
            if (!t.GetRepairEntrance(out int ex, out int ey)) { KillWP(); return; }
            if (repairLane != 0) { ex += repairLane; ey += 40; }
            cur.stage = Stage.RepairLeave; SetTarget(ex, ey); SetVelocity();
        }

        /// <summary>ZWorld.SendWaypoints, before the waypoints are replaced: a human player's order calls the vehicle off the pad (it
        /// drives out first: the kept UNIT_REPAIR waypoint, now leaving, then the new orders; no automatic return). The CPU's orders
        /// queue behind the repair (Zod: the vehicle is gone while it is repaired).</summary>
        internal void RepairBayOnOrder(bool human)
        {
            repairTripLive = false;                                                                      // 1.2 item 67: a new order: the next repair waypoint starts a new trip (ZObject.RepairSpot.cs)
            if (Waypoints.Count == 0 || Waypoints[0].mode != WpMode.UnitRepair) return;
            if (cur.stage == Stage.RepairLeave) { repairNoReturn = true; return; }
            if (cur.stage != Stage.Repairing || !human) return;
            var t = World.Get(Waypoints[0].refId);
            if (t == null) return;
            repairNoReturn = true; PadCalledOff++;
            RepairBayLeave(t);
        }

                                                                                                                                                        
        void RepairBayTick(double time)
        {
            if (RepairOccupantId < 0) { RepairingUnit = false; return; }
            var u = World.Get(RepairOccupantId);
            bool onPad = u != null && !u.Destroyed && u.KillAt < 0 && u.Owner == Owner && CanRepairUnit(u.Owner) && u.OnRepairPad(Id);
            bool inBay = u != null && !u.Destroyed && u.KillAt < 0 && u.InRepairBay(Id);                 // claimed at the entrance, held until it is out again
            if (!onPad)
            {
                if (RepairingUnit) { RepairingUnit = false; PadReleased++; }
                if (inBay) { repairDoorstepUntil = -1; return; }
                // the vehicle just came out: the bay stays taken while it is still on the doorstep (max 3 s), so the next one
                // never drives in through it
                bool alive = u != null && !u.Destroyed && u.KillAt < 0;
                if (alive && repairDoorstepUntil < 0) repairDoorstepUntil = time + 3.0;
                bool doorstep = alive && time < repairDoorstepUntil && GetRepairEntrance(out int ex, out int ey) && Within(u.CenterX, u.CenterY, ex, ey, 36);
                if (!doorstep && time >= ShuttleWreckUntil) { RepairOccupantId = -1; repairDoorstepUntil = -1; }   // K256e: a shot down shuttle's wreck on the deck holds the bay for ZWorld.ShuttleDeckWreckSec
                return;
            }
            if (!RepairingUnit || time + 1e-9 < repairNextTick) return;
            repairNextTick = time + ZWorld.RepairPadTick;
            int step = Math.Max(1, (int)Math.Ceiling((u.MaxHealth - RepairFromHealth) * ZWorld.RepairPadTick / ZWorld.RepairPadSeconds));
            u.SetHealth(u.Health + step); PadTicks++;
            RepairTime = time + Math.Max(0, Math.Ceiling((u.MaxHealth - u.Health) / (double)step) * ZWorld.RepairPadTick);
            if (u.Health < u.MaxHealth) return;
            RepairingUnit = false; PadHealed++;
            u.ResetDamageInfo();                                                                          // Zod's fresh copy: APC weapon from its crew
            World.Emit(ZEventType.RepairOut, u, this);
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>bundle_exe2_repair_station DV62: vehicles are repaired on the station's pad, visible and able to fire (ZObject.RepairBay.cs).
        /// OFF = Zod's 5 s swap. PlayerPrefs oz_repair_pad, oz_zod_exact.</summary>
        public static bool RepairInPlaceDeviation = true;
        /// <summary>DV62: game seconds from the arrival health to full (Zod's flat repair time) and the heal tick.</summary>
        public const double RepairPadSeconds = 5.0, RepairPadTick = 0.25;
        /// <summary>DV77: a vehicle fires out of its repair bay on its whole way in and out, not only while it stands on the pad or
        /// drives off it: the sight line leaves the station's own walls out from the moment the vehicle drives in. The repair and its
        /// time are untouched. OFF = DV62 alone. Needs DV62 and DV23; off in 'Zod exact'.</summary>
        public static bool RepairBayFireDeviation = false;
    }
}

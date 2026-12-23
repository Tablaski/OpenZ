using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                          
                                                                                                                                          
                                 
                                                                                                                                      
                                                                                                                                   
                                                                                                                                     
                                                                                                             
                                                                                               
                            
                                                                                                                             
                                                                                                                                    
                                                                                                                                      
                                                                                                                                       
                                                                                                                               
                                                                                                                                     
                                                                                                           
                                                                                                                                    
                                 
                                                                                                                                    
                                                                                                                                    
                                                                                                                                     
                                                        
                                                                                                                                       
                                                                                                                                   
                                                                                                                                  
                                        
                                                                                                                                       
                                                                                                                                   
                                                                                                               
               
                                                                                                                                        
                                                                                                                                     
                                                                                                                                 
                                                                                                                                  
                                                                                                     
                  
    public partial class ZObject
    {
        double csSpotAt = -1; bool csSpot;

        /// <summary>DV141: this crane's driver is up in the cab hatch (DV31), the crane does not work, and it can be sniped.</summary>
        public bool CraneDriverExposed => ZWorld.CraneSnipeDeviation && ZWorld.SnipeDeviation && Kind == ZKind.Vehicle && Type == "crane" &&
                                          Drivers.Count > 0 && CraneGunUp && !CraneWorking;

        /// <summary>DV141: this crane works: the job of the crane order it is on has begun (ProcessCraneRepairWP sent its CraneAnim on and
        /// is in stage EnterBuilding or ExitBuilding: driving into a ruin and back out, or mending a damaged building at its entrance)
        /// and has not ended (its CraneAnim off and the order's end, or the order dropped; a new order waits for the job's end,
        /// ZObject.CanOverwriteWP). Sim state only.</summary>
        public bool CraneWorking => Kind == ZKind.Vehicle && Type == "crane" && Waypoints.Count > 0 && Waypoints[0].mode == WpMode.CraneRepair &&
                                    Waypoints[0].Equals(lastWp) && (cur.stage == Stage.EnterBuilding || cur.stage == Stage.ExitBuilding);

                                                                                                                                           
                                                                                                                                    
                                                                                                                                        
                                                            
        bool CraneHatchHeld(double time)
        {
            if (!ZWorld.CraneSnipeDeviation || !ZWorld.SnipeDeviation || World == null) return false;
            if (cgTarget == null && cgUpSince < 0 && time < cgNextScan) return false;                 // nothing to look at this tick
            if (time >= csSpotAt) { csSpotAt = time + ZWorld.HatchSpotSeconds; csSpot = World.SnipeSafeSpot(this) || CraneInRuin(); }
            bool work = CraneWorking;
            if (!work && !csSpot) return false;
            if (cgTarget != null || cgUpSince >= 0)
            {
                if (work) { if (ZWorld.CraneWorkHolds < int.MaxValue) ZWorld.CraneWorkHolds++; }
                else if (ZWorld.CraneHatchesHeld < int.MaxValue) ZWorld.CraneHatchesHeld++;
            }
            cgTarget = null; cgUpSince = -1; cgLastShot = -100;                                       // down at once, as a tank's lid shuts there
            return true;
        }

                                                                                                                                            
                                                                                                                           
                                                                                                                                     
                                                                                           
        bool CraneInRuin()
        {
            int x0 = LocX, y0 = LocY, x1 = LocX + WidthPix, y1 = LocY + HeightPix, reach = ZWorld.SnipeSafeBridgeReach;
            foreach (var b in World.Objects)
            {
                if (b.Kind != ZKind.Building || !b.Destroyed || !b.GetCraneCenter(out _, out _)) continue;
                int ax = b.Type == "bridge_horz" ? reach : 0, ay = b.Type == "bridge_vert" ? reach : 0;   // along a bridge's axis only
                if (x0 < b.LocX + b.WidthPix + ax && b.LocX - ax < x1 && y0 < b.LocY + b.HeightPix + ay && b.LocY - ay < y1) return true;
            }
            return false;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV141: the crane's driver can be sniped while he is up in the cab hatch, and stays inside while the crane works
        /// (Sim/ZObject.CraneSnipe.cs). The game turns it on at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool CraneSnipeDeviation = false;
        /// <summary>DV141: the HP one driver hit on the crane removes at least (DC2's jeep floor: a 3-grunt squad needs about 19 driver
        /// hits; a sniper's hit is x SniperDriverFactor = 210, 6 hits). Set on counted fights (Editor/OzV12CraneSnipeCount.cs).</summary>
        public const int CraneDriverHitFloor = 57;
        /// <summary>DV141 statistics (checks, all worlds): times the driver, with a target or up, was sent back in or kept inside because
        /// the crane works; the same on a DV82 spot or in a ruin.</summary>
        public static int CraneWorkHolds, CraneHatchesHeld;

        /// <summary>DV141, ZWorld.DriverHitDamage after the floor of the target type: a driver hit on the crane removes at least
        /// CraneDriverHitFloor HP (before the sniper factor). Every other target: d as it is.</summary>
        internal static int CraneDriverHit(ZObject target, int d) =>
            CraneSnipeDeviation && target != null && target.Kind == ZKind.Vehicle && target.Type == "crane" && d < CraneDriverHitFloor ? CraneDriverHitFloor : d;

        /// <summary>DV141: holds the rule off (the parity report's Deviations block, counted checks), puts it back on Dispose.</summary>
        public sealed class CraneSnipeHold : IDisposable
        {
            readonly bool was;
            internal CraneSnipeHold(bool on) { was = CraneSnipeDeviation; CraneSnipeDeviation = on; }
            public void Dispose() { CraneSnipeDeviation = was; }
        }
        public static CraneSnipeHold CraneSnipeOff() => new CraneSnipeHold(false);
        public static CraneSnipeHold CraneSnipeOn() => new CraneSnipeHold(true);
    }
}

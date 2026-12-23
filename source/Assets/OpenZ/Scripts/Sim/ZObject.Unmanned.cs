namespace OpenZ.Sim
{
                 
                                                                                                       
                                                                                                                                 
                                                                                                              
                                                                                                                              
                                                                                                                   
                                                                                                                                      
                                                                                                                                     
                                                                                                                      
                                                                                                                                  
                                                                                                                                   
                                                                                                                                             
                                                                                                                                     
                                                                                                                              
                                                                                                                     
                                                                                                                              
                                                                                                                                                                                              
                                                                                         
                  
    public partial class ZObject
    {
        /// <summary>DV79: a vehicle with nobody inside (nobody's), held still by the rule. The view reads it too.</summary>
        public bool UnmannedHeld => ZWorld.UnmannedStopDeviation && Kind == ZKind.Vehicle && Owner == Team.Neutral && !Destroyed;

        /// <summary>DV79: stop dead where it stands and forget everything it was doing. The position and its sub-pixel carry are
        /// kept. caught = a leftover found by the hold (statistics only). keepTarget = the call from the hit's own step: the target
        /// stays until the server pass of this tick (ZWorld.Tick, side effects). That pass books what THIS vehicle hit earlier in
        /// the same tick only while its target is still set (UpdateObjectHealth: the death of a unit it destroyed;
        /// UpdateObjectDriverHealth: the vehicle it sniped), and drops the target itself (v.Disengage, as in Zod); when no pass
        /// comes for it the hold drops it. It cannot fire meanwhile: the hold ends its tick before the fire step.</summary>
        internal void UnmannedStop(bool caught, bool keepTarget = false)
        {
            if (!UnmannedHeld) return;
            Waypoints.Clear(); lastWp = ZWaypoint.Cleared; cur = default;                 // no order, no path, no pending path answer
            StopMove(); IsRunning = false;                                                // speed zero
            if (!keepTarget) Disengage();                                                 // no target (an open lid closes on its own timer)
            ClearOrderModes();                                                            // DV68: a patrol / hold ends with the driver
            PS.ClearPending();                                                            // pathing layer: no queued give-up, back-off or re-path
            hpSecondAt = -1;                                                              // DV30: the loaded second barrel is not fired by the next crew
            cgTarget = null; cgUpSince = -1; cabAim=null;                                              // DV31: the crane driver's rifle ends with him (CraneGunStep cleared it each tick; the hold ends the tick before that step)
            if (caught) ZWorld.UnmannedCaught++; else ZWorld.UnmannedStops++;
        }

        /// <summary>DV79, ProcessServer after the stun, lid and pathing steps and before the patrol, waypoint and fire steps:
        /// true = nobody inside, the tick ends here.</summary>
        bool UnmannedHold(double time)
        {
            if (!UnmannedHeld) return false;
            if (Waypoints.Count > 0 || IsMoving || patrolOn || HoldPosition || hpSecondAt >= 0 || cgTarget != null) UnmannedStop(true);
            else if (AttackObject != null) Disengage();                                   // the target the hit's step left for the server pass: this vehicle runs after its shooter in that tick, or no pass came for it
            if (time >= nextPassiveCheck) nextPassiveCheck = time + 0.5;                  // the passive check keeps its 0.5 s beat (it ends at once for a neutral unit)
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV79 unmanned stop (see ZObject.Unmanned.cs). The game turns it on at every start; headless default off.</summary>
        public static bool UnmannedStopDeviation = false;
                                                                                                                                  
                                                                                                                                   
        public static int UnmannedStops, UnmannedCaught;
    }
}

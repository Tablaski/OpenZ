using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                        
                                                                                                                                               
                                                                                
                                                                                                                                             
                                                                                                                                             
                                                                                                                        
                                                                                                                                           
                                                                                                                                            
                                                                                                                                         
                                                                                                                                             
                                                                                                                                             
                                                                                                                                           
                                                                                                                                            
                                                                                                                                          
                                                                                   
                                                                                                                                             
                                                                                                                                           
                                                                                   
                  
    public partial class ZObject
    {
        /// <summary>DV179: a hull destroyed this many sim ticks after the EXIT's click or later no longer throws him (his take-off: the lid
        /// kicked open and his crouch end 0.42 s after the click, ZObject.DriverOutHoldTicks' timeline).</summary>
        public const long DriverThrownWindowTicks = 42;
        /// <summary>DV179: how long a thrown driver is held (sim ticks, from the tick his hold sees the hull gone): the flight off the hull
        /// (about 1.0-1.2 s from the hatch rim), the fall (0.45 s), the time on the ground and the scramble up (the view stretches the time on
        /// the ground so he stands at this moment).</summary>
        public const long DriverThrownTicks = 260;
        /// <summary>DV179: the vehicle whose blast threw him (-1: none) and the sim time his thrown hold ends (-1: none). A record, kept after
        /// the hold ends (the view reads it: View/BoardingView.HatchThrow.cs).</summary>
        public int DriverThrownFromId = -1; public double DriverThrownAt = -1;
        /// <summary>DV179: held now by the thrown hold (his DV132 out moment is the one DriverThrownOut gave him). A pure read.</summary>
        public bool DriverThrownHeld => DriverThrownAt >= 0 && ExitOutAt >= 0 && Math.Abs(ExitOutAt - DriverThrownAt) <= 1e-9;
        /// <summary>DV179 statistics (checks, all worlds): drivers thrown by their hull's blast.</summary>
        public static int DriversThrown;

        /// <summary>DV179, ExitWalkHold (Sim/ZObject.ExitWalk.cs, one line) when DriverOutHullGone has just ended this rule's hold of a driver
        /// let out of vehicle `fromId`: the new end of his hold. The switch off, or the hull destroyed at or after the window: `time` (out now,
        /// as before). Destroyed before his take-off: thrown, held DriverThrownTicks from `time`. A read of the object list by id (GetAny: the
        /// hull may already be in the graveyard) and the sim's own times: deterministic.</summary>
        internal double DriverThrownOut(int fromId, double time)
        {
            if (!ZWorld.DriverThrownDeviation || !ZWorld.VehicleExitDeviation || World == null || fromId < 0 || Kind != ZKind.Robot) return time;
            var v = World.GetAny(fromId);
            if (v == null || v.Kind != ZKind.Vehicle || !v.IsHatchVehicle) return time;
            double died = v.KillAt >= 0 ? v.KillAt : time;                                   // RelayObjectDeath sets KillAt = the death's time (a vehicle CanBeDestroyed)
            double click = DriverOutAt - DriverOutHoldTicks(v.Type) * ZConst.TICK;           // ExitDriver: DriverOutAt = the click's time + his vehicle's hold
            if (died >= click + DriverThrownWindowTicks * ZConst.TICK - 1e-9) return time;   // after his take-off: free at once (1.4)
            DriverThrownFromId = fromId;
            DriverThrownAt = time + DriverThrownTicks * ZConst.TICK;
            DriversThrown++;
            return DriverThrownAt;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV179 switch (code switch; View/ZGame.cs: on at every start, off in 'Zod exact'; headless default off, as DV171 / DV176;
        /// OzV11Kit.GameSwitches and the parity's Zod rows hold it off). Off = as before: a hull destroyed while its driver gets out frees
        /// him at once.</summary>
        public static bool DriverThrownDeviation = false;
    }
}

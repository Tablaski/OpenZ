using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                
                                                                                                                       
                                                                                                                  
                                                                                                                                 
                                                                                              
                                                                                                                            
                                                                                                                                
                                                                                                                              
                                                                                          
                                                                                                                                   
                                                                                                                             
                                                                                                                                
                                                                                                                               
                                                                                                                                
                                                                                                                              
                                              
                                                                                                                                     
                                                                                                                                    
                                                                                                                                
                                                                                                                                      
                                                                            
                                                                                                                                    
                                                                
                  
    public sealed partial class ZPathing
    {
        /// <summary>Vehicles first (the game sets it at every start; false = the spacing gate alone, for A/B checks).</summary>
        public static bool VehicleFirst = true;
        /// <summary>The strip ahead of the vehicle that is cleared (px beyond its radius, at most its remaining path) and the longest
        /// time (s) a step-aside counts as one made for a vehicle (running speed, spacing exemption).</summary>
        public const double YieldAheadPx = 72, YieldSeconds = 4;
        /// <summary>Statistics (checks): step-aside moves given to robots for a vehicle of their team.</summary>
        public static int YieldsAsked;
        readonly List<ZObject> yieldAhead = new List<ZObject>();

        /// <summary>The robot is on a step-aside move made for a vehicle of its team (it runs; no spacing against moving vehicles of its team).</summary>
        internal static bool Yielding(ZObject r) =>
            VehicleFirst && r.World != null && r.World.Time < r.PS.vehicleYieldUntil && r.Waypoints.Count > 0 && r.Waypoints[0].refId == RefStepAside;

        /// <summary>A crewed vehicle on an order and a robot of its own team: the vehicle is never blocked, pushed or unstacked by it.</summary>
        internal static bool PassesOwn(ZObject v, ZObject r) =>
            VehicleFirst && v.Kind == ZKind.Vehicle && r.Kind == ZKind.Robot && r.Owner == v.Owner && v.Owner != Team.Neutral && v.Waypoints.Count > 0 && !Static(v);

        /// <summary>A crewed vehicle and a robot of its own team, whatever either is doing.</summary>
        internal static bool OwnHull(ZObject v, ZObject r) =>
            VehicleFirst && v.Kind == ZKind.Vehicle && r.Kind == ZKind.Robot && r.Owner == v.Owner && v.Owner != Team.Neutral && !Static(v);

        /// <summary>PairExempt: a moving vehicle and a robot of its team that is stepping aside for a vehicle.</summary>
        static bool YieldPair(ZObject v, ZObject r) =>
            v.Kind == ZKind.Vehicle && r.Kind == ZKind.Robot && r.Owner == v.Owner && Moving(v) && Yielding(r);

        /// <summary>GateCore, vehicles only: the robots of its team in the strip ahead (heading (hx, hy)) step aside.</summary>
        void YieldAhead(ZObject a, double hx, double hy)
        {
            if (a.Owner == Team.Neutral || InNarrowArea(a)) return;                          // bridges, gaps: nobody is sent walking there
            double cx = CX(a), cy = CY(a), speed = Math.Sqrt((double)a.Dx * a.Dx + (double)a.Dy * a.Dy);
            double len = Math.Min(YieldAheadPx, a.PathRemaining()) + Radius(a) + RobotRadius;   // (never past its own goal)
            Near((int)(cx + hx * len * 0.5), (int)(cy + hy * len * 0.5), (int)(len * 0.5) + MaxQuery, yieldAhead);
            for (int i = 0; i < yieldAhead.Count; i++)
            {
                var r = yieldAhead[i];
                if (r == a || r.Kind != ZKind.Robot || r.Owner != a.Owner || !Separable(r) || Static(r) || !r.CanMove) continue;
                if (r.PathInBuildingStage || r.FortRushOn || r.FortRunOn || r.PathMode == WpMode.ForceMove || r.PathMode == WpMode.Dodge || r.PathMode == WpMode.Enter) continue;
                double rx = CX(r) - cx, ry = CY(r) - cy, along = rx * hx + ry * hy, off = Math.Abs(rx * hy - ry * hx);
                if (along <= 0 || along > len || off >= GateSpacing(a, r) + 2) continue;      // not in the strip ahead
                if (Walking(r) && r.Dx * hx + r.Dy * hy >= speed) continue;                   // walks ahead at least as fast: never caught up
                if (InNarrowArea(r)) continue;
                if (r.Waypoints.Count > 0 && r.Waypoints[0].refId == RefStepAside) { r.PS.vehicleYieldUntil = W.Time + YieldSeconds; continue; }   // stepping aside anyway: it runs
                if (W.Time < r.PS.nextShove || CalmYieldRest(a, r)) continue;                                                                                                          
                int before = r.PS.Shoves;
                if (r.Waypoints.Count == 0) TryShove(a, r, hx, hy); else MakeWay(a, r, hx, hy);
                if (r.PS.Shoves == before) continue;                                           // no free spot: the vehicle drives through (PassesOwn)
                r.PS.vehicleYieldUntil = W.Time + YieldSeconds; YieldsAsked++;
            }
        }
    }

    public partial class ZObject
    {
        /// <summary>Vehicles first (ZYield.cs): this robot runs a step-aside made for a vehicle of its team (the view's run cycle and footsteps).</summary>
        public bool YieldRunOn => ZPathing.Yielding(this);
    }
}

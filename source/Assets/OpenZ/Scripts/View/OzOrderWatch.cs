using System.Collections.Generic;
using System.Text;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                   
                                                                                                                                     
                                                                                                                                       
                                                                      
                                                                                                                                                                                                                                                 
                  
    public static class OzOrderWatch
    {
        public const double WaitSec = 1.0;
        const int MaxOrders = 16, MaxNamed = 8;

        sealed class Unit
        {
            public ZObject o;
            public ZObject.OrderSnap snap;
            public bool moved;
            public Route route;
        }
        // Diagnostic samples only for recorded moves. Never log at tick rate or
        // keep an old match alive between levels. Use battle time for video sync.
        const int RoutesPerMatch = 1200, UnitsPerRoute = 3;
        static readonly System.WeakReference<ZWorld> routeWorld = new System.WeakReference<ZWorld>(null);
        static int routes;
        sealed class Route
        {
            public ZWaypoint order;
            public int legX, legY, endX, endY, hull = -1;
            public bool ready, replaced;
        }

        static void RememberRoute(Order ord)
        {
            if (!OzGameRecorder.Recording) return;
            if (!routeWorld.TryGetTarget(out var world) || world != ord.w)
            {
                routeWorld.SetTarget(ord.w);
                routes = 0;
            }
            int named = 0;
            foreach (var u in ord.units)
            {
                // A second click, even at the same goal, must not look like the
                // first order sent the unit off in a new direction.
                foreach (var prev in orders)
                    if (prev.w == ord.w)
                        foreach (var prior in prev.units)
                            if (prior.o == u.o && prior.route != null) prior.route.replaced = true;
                var wp = u.o.Waypoints;
                if (named >= UnitsPerRoute || routes >= RoutesPerMatch || wp.Count == 0 || wp[0].mode != WpMode.Move) continue;
                u.route = new Route { order = wp[0] };
                named++;
            }
            if (named > 0) routes++;
        }
        static void SampleLeg(Unit u)
        {
            var r = u.route; var o = u.o;
            if (r == null || r.ready || r.replaced || o.Destroyed || o.PathPending ||
                o.PathMode != WpMode.Move || o.Waypoints.Count == 0 || !o.Waypoints[0].Equals(r.order) ||
                !o.IsMoving) return;
            r.legX = o.PathTargetX; r.legY = o.PathTargetY;
            (r.endX, r.endY) = o.PathFinalPoint;
            var hulls = o.PS.throughHulls;
            if (hulls != null && hulls.Count != 0) r.hull = hulls[0].id;
            r.ready = true;
        }
        static void ReportRoutes(Order ord)
        {
            StringBuilder sb = null;
            foreach (var u in ord.units)
            {
                var r = u.route;
                if (r == null) continue;
                var o = u.o;
                (sb ??= new StringBuilder(240)).Append(' ').Append(o.Type).Append('#').Append(o.Id)
                    .Append(" from=").Append(u.snap.x).Append(',').Append(u.snap.y)
                    .Append(" goal=").Append(r.order.x).Append(',').Append(r.order.y).Append('/').Append(r.order.refId);
                if (r.ready) sb.Append(" leg=").Append(r.legX).Append(',').Append(r.legY)
                    .Append(" end=").Append(r.endX).Append(',').Append(r.endY);
                if (r.hull >= 0) sb.Append(" squeeze=#").Append(r.hull);
                if (r.replaced) sb.Append(" superseded");
                else if (o.Destroyed) sb.Append(" destroyed");
                else
                {
                    sb.Append(" now=").Append(o.CenterX).Append(',').Append(o.CenterY).Append('/').Append(o.PathMode);
                    if (o.PathWait != ZPathWait.None) sb.Append(" wait=").Append(o.PathWait).Append('#').Append(o.PS.heldBy?.Id ?? -1);
                }
            }
            if (sb != null) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null,
                "[OpenZ Route] order at {0:F2}s group={1}{2}", ord.at, ord.units.Count, sb);
        }
        sealed class Order { public ZWorld w; public double at; public readonly List<Unit> units = new List<Unit>(); }
        static readonly List<Order> orders = new List<Order>();

                                                                                                                                               
        public static int Watched, Logged, SilentUnits;

        /// <summary>PlayerInput.Flush: the units the order was sent to (shuttles fly by their own plan: not watched).</summary>
        public static void Watch(ZWorld w, List<ZObject> units)
        {
            if (w == null || units == null || units.Count == 0) return;
            var ord = new Order { w = w, at = w.Time };
            foreach (var o in units) if (o != null && !o.Destroyed && !o.IsShuttle) ord.units.Add(new Unit { o = o, snap = o.OrderSnapshot() });
            if (ord.units.Count == 0) return;
            RememberRoute(ord);
            if (orders.Count >= MaxOrders) orders.RemoveAt(0);
            orders.Add(ord); Watched++;
        }

        /// <summary>PlayerInput.Update, every frame: notes who moved; an order WaitSec old is looked at once and dropped.</summary>
        public static void Tick(ZWorld w)
        {
            for (int i = orders.Count - 1; i >= 0; i--)
            {
                var ord = orders[i];
                if (ord.w != w) { orders.RemoveAt(i); continue; }                                     // a new level / world
                foreach (var u in ord.units)
                {
                    if (!u.moved && u.o.OrderMovedFrom(u.snap)) u.moved = true;
                    if (u.route != null && w.Time > ord.at) SampleLeg(u);
                }
                if (w.Time - ord.at < WaitSec) continue;
                orders.RemoveAt(i);
                ReportRoutes(ord);
                Report(ord);
            }
        }

        static void Report(Order ord)
        {
            int standing = 0, silent = 0; StringBuilder sb = null;
            foreach (var u in ord.units)
            {
                if (u.moved) continue;
                string why = u.o.OrderStandWhy(u.snap, out bool s, out bool working);
                if (working) continue;
                standing++; if (s) silent++;
                if (standing > MaxNamed) continue;
                (sb ??= new StringBuilder()).Append(standing > 1 ? "; " : "").Append(u.o.Type).Append('#').Append(u.o.Id).Append(s ? " SILENT: " : ": ").Append(why);
            }
            if (standing == 0) return;
            Logged++; SilentUnits += silent;
            Debug.Log($"[OpenZ Orders] order at {ord.at:F1} s: {standing} of {ord.units.Count} unit(s) not under way after {WaitSec:0.0} s{(silent > 0 ? $" ({silent} SILENT)" : "")}: {sb}{(standing > MaxNamed ? $"; and {standing - MaxNamed} more" : "")}");
        }
    }
}

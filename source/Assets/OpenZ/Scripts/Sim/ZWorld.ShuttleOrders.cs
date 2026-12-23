using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                        
                                                                                                                   
                                                                                                                                        
                                                                                                                                  
                                                                                                                                         
                                                                                                                                             
                                                                                                                    
                                                                                                                          
                                                                                                                                           
                                                                                                                                              
                                                                                                                                         
                                                                                                                                           
                                                                                                                                    
                                                                                                                                       
                                                                                                                                       
                                                         
                  
    public sealed partial class ZWorld
    {
        /// <summary>Check counters (every ship): shuttle orders taken out of a click, and the reason of the last one.</summary>
        public static int ShuttleOrdersNoLand;
        public static string ShuttleOrdersNoLandWhy = "";
        /// <summary>The landing spot rule with the units left out (ShuttleNeverLands only; ZWorld.ShuttleGround.cs reads it).</summary>
        bool shuttleSpotNoUnits;

                                                                                                                                                  
                                                                                                                                               
                                                                                                                                          
                                                                                                                                             
                                                                                                                                             
                                                                         
        public static readonly int[] ShuttleNeverLattices = { 0, 5, 10 };

                                                                                                                                               
                                                                                                                                              
                                                                                                                                     
        public bool ShuttleNeverLands(int x, int y, ZObject s, out string why)
        {
            for (int i = 0; ; i++)
            {
                int r = ShuttleNeverLandsPart(x, y, s, i, out why);
                if (r != 1) return r == 2;
            }
        }

        /// <summary>ShuttleNeverLands in parts, so the view's cursor can spread it over frames (one lattice a frame; the click asks it whole).
        /// Part 0: the map's edge band (never), an own repair station (it can land), the middle's own tile closed (water, rocks, a closed tile)
        /// or a building / map item over the middle (never at every heading: the outline holds the whole middle tile at every heading), then
        /// the landing spot rule on the lattice ShuttleNeverLattices[0]; part i (1, 2): the lattice ShuttleNeverLattices[i]. Returns 0 = it can
        /// land there, 2 = never, 1 = no heading of the lattices up to part i fits: ask part i + 1.</summary>
        public int ShuttleNeverLandsPart(int x, int y, ZObject s, int part, out string why)
        {
            why = "";
            if (Map == null || s == null || !s.IsShuttle) return 0;
            if (x < 0 || y < 0 || (x >> 4) >= Map.width || (y >> 4) >= Map.height) { why = "map edge"; return 2; }
            var (cx, cy) = ShuttleClamp(x, y);
            if (cx >> 4 != x >> 4 || cy >> 4 != y >> 4) { why = "map edge"; return 2; }                 // the edge band: its middle may never stand there
            if (ShuttleStationAt(x, y, s) != null) return 0;                                              // an own repair station: its deck's own rule (item 271)
            if (part == 0 && ShuttleRepairStation(s) == null && ShuttleMiddleClosed(cx, cy, s, out why)) return 2;   // (on a repair trip the deck rule may apply: the full rule)
            int k = part < 0 ? 0 : part >= ShuttleNeverLattices.Length ? ShuttleNeverLattices.Length - 1 : part;
            bool was = shuttleSpotNoUnits; shuttleSpotNoUnits = true;
            try { if (ShuttleLandSpot(cx, cy, s, ShuttleNeverLattices[k], out _, out why)) { why = ""; return 0; } }
            finally { shuttleSpotNoUnits = was; }
            return k + 1 < ShuttleNeverLattices.Length ? 1 : 2;
        }

                                                                                                                                                
                                                                                                                                               
                                                                                                  
        bool ShuttleMiddleClosed(int cx, int cy, ZObject s, out string why)
        {
            why = "";
            int tx = cx >> 4, ty = cy >> 4;
            var c = Map.ClassAt(tx, ty);
            if (c == ZClass.Water || c == ZClass.DeepWater) { why = "water"; return true; }
            if (c == ZClass.Impassable) { why = "rocks"; return true; }
            if (!Path.TilePassable(tx, ty, false)) { why = "blocked"; return true; }
            foreach (var o in Objects)
            {
                if (o == s || o.Destroyed || o.KillAt >= 0 || (o.Kind != ZKind.Building && o.Kind != ZKind.MapItem) || !o.Contains(cx, cy)) continue;
                why = o.Kind == ZKind.Building ? "building" : o.Type == "flag" ? "flag" : o.IsBridge ? "bridge" : "item";
                return true;
            }
            return false;
        }

                                                                                                                                                
                                                                                                                                          
                                                                                                                                         
                                                                                                                                               
                                                                                        
        public int ShuttleOrdersFilter(Team team, IDictionary<ZObject, List<ZWaypoint>> pending, bool landableOnly, List<ZObject> refused = null)
        {
            if (!landableOnly || pending == null || pending.Count == 0 || !IsHumanTeam(team)) return 0;
            List<ZObject> drop = null;
            foreach (var kv in pending)
            {
                var o = kv.Key;
                if (o == null || !o.IsShuttle || o.Destroyed || o.Owner != team || kv.Value == null) continue;
                var land = ShuttleLandingMove(kv.Value);                                                       // DV125: a route's LAST move (its landing); one point: the first move, as before (Sim/ZWorld.ShuttleQueue.cs)
                if (land.HasValue && ShuttleNeverLands(land.Value.x, land.Value.y, o, out string why))
                {
                    if (ShuttleNearestRedirect(o, kv.Value, land.Value, why)) continue;                        // 1.5 DV190 (kit shuttle_nearest_landing): the nearest place where it can land instead (Sim/ZWorld.ShuttleNearestLanding.cs)
                    (drop ??= new List<ZObject>()).Add(o);
                    o.ShuttleNoLandOrders++; ShuttleOrdersNoLand++; ShuttleOrdersNoLandWhy = why;
                }
            }
            if (drop == null) return 0;
            foreach (var o in drop) { pending.Remove(o); refused?.Add(o); }
            return drop.Count;
        }
    }

    public partial class ZObject
    {
        /// <summary>K256g: this shuttle's move orders taken out of a click because it could never land there (the view's red mark reads it).</summary>
        public int ShuttleNoLandOrders;
    }
}

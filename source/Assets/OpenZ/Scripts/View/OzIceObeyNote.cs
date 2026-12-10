using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// Kit l10_ice_orders (N36, Sim/ZWorld.IceObey.cs): the order input's mark on a player's own right-click order (map and minimap), and the
    /// feature's one log line per match: printed at the first such order on a map with ice crossings. View only: no rule reads anything here.
    /// </summary>
    public static class OzIceObeyNote
    {
        /// <summary>The world the line was printed for, held weakly: a finished match's world is not kept alive by this note.</summary>
        static readonly System.WeakReference<ZWorld> noted = new System.WeakReference<ZWorld>(null);

        /// <summary>The order input: mark the waypoint as the player's own order (the rules keep the mark only for a human team's MOVE /
        /// ATTACK, ZWorld.IceObeyMark) and print the line once per world.</summary>
        public static void Mark(ZWorld w, ref ZWaypoint wp)
        {
            wp.humanOrder = true;
            if (w == null || (noted.TryGetTarget(out var was) && ReferenceEquals(w, was)) || !w.IceLive) return;
            noted.SetTarget(w);
            Debug.Log($"[OpenZ ice orders] N36 player orders over cracked fords: switch IceObeyOrders={ZWorld.IceObeyOrders}, order grids {(w.Path.IceObeyLive ? "live" : "off")}, slabs {w.IceSlabs.Count}");
        }
    }
}

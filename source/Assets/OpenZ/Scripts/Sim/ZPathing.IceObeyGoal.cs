namespace OpenZ.Sim
{


    /// <summary>
    /// <para>
    /// there. A broken slab is open water: closed on every vehicle grid (by design, also on the player-order grids). The order's goal tile is
    /// then not a place the tank can stand, and the pathing layer (PrepareStartPath) replaced it by Reach.Nearest: the reachable point nearest
    /// to the CLICK by straight distance, whatever side of the hole it lies on. On ford F7 that point was on the far bank, so a tank ordered
    /// from the south drove round the whole lake to the north side of the hole (harness: a 14-corner way over 90 s and more; the same with
    /// the order kit switched off: it is the layer's rule, not the order grid).</para>
    /// <para>The rule: for a human player's own MOVE order (the input's mark kept by SendWaypoints, Sim/ZWorld.IceObey.cs) whose goal lies on
    /// a ford slab tile that cannot be stood on (a broken slab), the replacement goal is the first point the unit can stand on when walking
    /// back from the click towards the unit along the straight line: the edge of the hole on the unit's own side (on the next slab or the
    /// bank). The tank stops at the hole; it does not drive round to the far bank. Only when that line finds no such point (none in the
    /// unit's component on the line) the layer's own Reach.Nearest stays.</para>
    /// <para>Who: only a vehicle on its player's marked order (IceObeyNow: a human team, the switch on, an ice map). The computer player, every
    /// automatic move and every waypoint the rules put in front of the order carry no mark: unchanged bit for bit. Switch
    /// <see cref="ZWorld.IceObeyOrders"/> off: the mark is never kept, so this never runs (today's behaviour). Whole numbers only, a fixed
    /// step order, no clock, no random draw, no dictionary.</para>
    /// </summary>
    public sealed partial class ZPathing
    {
        /// <summary>Counter (checks only, never read by the rules): goals moved to the near edge of a broken ford by this rule.</summary>
        public int IceObeyGoalMoves;

        /// <summary>PrepareStartPath, the goal (tx, ty) cannot be reached: the near-side point of a broken ford for a player's own marked MOVE
        /// (true, rx / ry set), or false (the layer's Reach.Nearest as before).</summary>
        bool IceObeyGoal(ZObject o, int tx, int ty, bool robot, bool nr, int c, out int rx, out int ry)
        {
            rx = tx; ry = ty;
            if (!ZWorld.IceObeyOrders || robot || o == null || o.Kind != ZKind.Vehicle || o.Waypoints.Count == 0) return false;
            var wp = o.Waypoints[0];
            if (!wp.humanOrder || wp.mode != WpMode.Move || o.PathMode != WpMode.Move) return false;
            if (wp.x != tx || wp.y != ty) return false;                                   // the order's own point only (not a layer's intermediate goal)
            int si = W.IceSlabIndex(tx >> 4, ty >> 4);
            if (si < 0 || !(W.IceSlabs[si].Broken || W.IceHoleShunned(si)) || !W.IceObeyNow(o)) return false;   /* 1.6 kit rules16_ford_hole_and_burn (N98): a slab closed beside an open hole too */     // a BROKEN slab only (open water); a whole or cracked one the
                                                                                         // player-order grid reaches (or the layer's rule as before)
            int ox = o.CenterX, oy = o.CenterY, dx = ox - tx, dy = oy - ty;
            int adx = dx < 0 ? -dx : dx, ady = dy < 0 ? -dy : dy;
            int n = (adx > ady ? adx : ady) / 4 + 1;                                         // 4 px steps from the click back to the unit
            int fx = 0, fy = 0; bool any = false;                                            // round 2: the first standable point (it may lie on the next slab)
            for (int i = 1; i <= n; i++)
            {
                int px = tx + dx * i / n, py = ty + dy * i / n;
                if (!Reach.PointOk(px, py, robot, nr, c)) continue;
                if (!any) { any = true; fx = px; fy = py; }
                if (IceObeyOnIce(px, py)) continue;                                          // round 2 (proof exe 13, 6 Dec): never park on ice, see IceObeyOnIce
                // round 3 (proof exe 14, 6 Dec): a unit that already stands on land within two tiles of that point stays where it is. A goal a
                // few pixels from its own centre made a heavy tank stall, and the stuck guard then sent it to the far bank (round the lake).
                int ex = px - ox, ey = py - oy; if (ex < 0) ex = -ex; if (ey < 0) ey = -ey;
                if (ex <= 32 && ey <= 32 && !IceObeyOnIce(ox, oy) && Reach.PointOk(ox, oy, robot, nr, c)) { px = ox; py = oy; }
                rx = px; ry = py; IceObeyGoalMoves++;
                return true;
            }
            // round 3: no land point on the line (the line runs over ice all the way) but the unit itself stands on land: it stays where it is
            // (harness: from tile 38,48 round 2 fell back to the hole's edge on the next slab and the tank sank there)
            if (!IceObeyOnIce(ox, oy)) { rx = ox; ry = oy; IceObeyGoalMoves++; return true; }
            if (any) { rx = fx; ry = fy; IceObeyGoalMoves++; return true; }                  // the unit stands on the ice itself: the hole's edge, as round 1
            return false;
        }

        /// <summary>Round 2 (seen in proof exe 13, 6 Dec 2026): the near-edge point of round 1 lay on the NEXT slab of the ford; a heavy tank
        /// parked there wore that slab down with its own weight, the slab broke about 15 s later and the tank (and a medium sent the same way)
        /// sank. So the stop point is taken on LAND: the first standable point on the line whose box touches no ford slab (the point's tile and
        /// its eight neighbours). Only a unit that already stands on the ice keeps round 1's point. Whole numbers only.</summary>
        bool IceObeyOnIce(int px, int py)
        {
            for (int a = -16; a <= 16; a += 16)
                for (int b = -16; b <= 16; b += 16)
                    if (W.IceSlabIndex((px + a) >> 4, (py + b) >> 4) >= 0) return true;
            return false;
        }
    }
}

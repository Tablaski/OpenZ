using System;

namespace OpenZ.Sim
{
    /// <summary>
    /// Exact A* reachability for the pathing layer. Zod decides "reachable" with 4-connected single-tile regions built from
    /// the terrain at map load (zpath_finding.cpp:159-285), so a target behind buildings, rock walls, a destroyed bridge or a
    /// gap too narrow for a 2x2 vehicle still looks reachable and the unit drives straight into the obstacle and stops
    /// (Find_Path returns the bare end point, zpath_finding_astar.cpp). Here the components are the connected sets of the A*
    /// graph itself: nodes = footprint tiles TileOk accepts (1 tile for robots, 2x2 for vehicles), edges = the 8 A* moves with
    /// Zod's own corner rules (<see cref="ZPathFinder.StepOk"/>), on the current grids (with / without destroyable rocks),
    /// rebuilt lazily whenever the pathfinder's passability changes (rock destroyed, bridge destroyed or repaired).
    /// </summary>
    public sealed class ZReach
    {
        readonly ZWorld W;
        readonly int[][] comp = new int[12][];   // 1.6 kit l10_polish_ice: + GridZodIce   // 1.6 DV213 (kit l10_ice): + GridHeavyIce   // 1.5 DV192 / DV193 (kit sim_notes11): + the heavy tanks' and the Bizon's grids
        readonly int[] builtVersion = { int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue };   // 1.6 kit l10_polish_ice: + GridZodIce   // 1.6 DV213 (kit l10_ice): + GridHeavyIce   // 1.5 DV192 / DV193 (kit sim_notes11)
        int[] queue;
        bool[] scanTiles;
        public int Rebuilds { get; private set; }

        public ZReach(ZWorld w) { W = w; }

        int G(bool robot, bool noRocks) => (robot ? 0 : 2 + 2 * W.Path.GridKind) + (noRocks ? 1 : 0);   // 1.5 DV192 / DV193 (kit sim_notes11): one component set per grid kind

        /// <summary>Component id of footprint tile (tx, ty), -1 when the footprint does not fit there.</summary>
        public int Comp(int tx, int ty, bool robot, bool noRocks)
        {
            var pf = W.Path;
            if (tx < 0 || ty < 0 || tx >= pf.W || ty >= pf.H) return -1;
            int g = G(robot, noRocks);
            if (comp[g] == null || builtVersion[g] != pf.Version) Flood(g, robot, noRocks);
            return comp[g][ty * pf.W + tx];
        }

        void Flood(int g, bool robot, bool noRocks)
        {
            var pf = W.Path; int w = pf.W, h = pf.H, n = w * h;
            if (comp[g] == null || comp[g].Length != n) comp[g] = new int[n];
            if (queue == null || queue.Length != n) queue = new int[n];
            var c = comp[g];
            var tiles = pf.ScanFootprints(robot, noRocks, ref scanTiles);
            // Same stationary footprints as TileOk. -2 means valid and unlabelled.
            for (int i = 0; i < n; i++) c[i] = tiles[i] ? -2 : -1;
            int next = 0;
            for (int s = 0; s < n; s++)
            {
                if (c[s] != -2) continue;
                int head = 0, tail = 0; queue[tail++] = s; c[s] = next;
                while (head < tail)
                {
                    // TileOk permits a diagonal only when both orthogonal footprints
                    // fit, for 1x1 and 2x2 alike. Cardinal edges therefore give the same
                    // components. The pass above already checked each footprint.
                    int cur = queue[head++], cx = cur % w;
                    if (cx > 0 && c[cur - 1] == -2) { c[cur - 1] = next; queue[tail++] = cur - 1; }
                    if (cx + 1 < w && c[cur + 1] == -2) { c[cur + 1] = next; queue[tail++] = cur + 1; }
                    if (cur >= w && c[cur - w] == -2) { c[cur - w] = next; queue[tail++] = cur - w; }
                    if (cur + w < n && c[cur + w] == -2) { c[cur + w] = next; queue[tail++] = cur + w; }
                }
                next++;
            }
            builtVersion[g] = pf.Version;
            Rebuilds++;
        }

        /// <summary>Footprint tile of a unit, like Find_Path's start (loc + 8, zobject.cpp:2719).</summary>
        public static (int tx, int ty) FootTile(int locX, int locY) => ((locX + 8) >> 4, (locY + 8) >> 4);
        /// <summary>Footprint tile a unit would occupy with its centre on (x, y).</summary>
        public static (int tx, int ty) FootTileAt(int x, int y, bool robot) => robot ? (x >> 4, y >> 4) : ((x - 8) >> 4, (y - 8) >> 4);
        /// <summary>Centre point of a footprint tile (robots: tile centre; vehicles: the corner shared by the 2x2 = Zod's A* points).</summary>
        public static (int x, int y) FootCentre(int tx, int ty, bool robot) => robot ? (tx * 16 + 8, ty * 16 + 8) : (tx * 16 + 16, ty * 16 + 16);

        /// <summary>The unit's component; a unit standing off the graph (inside a building exit, clipped into a wall) takes the
        /// nearest valid footprint within 2 tiles, else -1.</summary>
        public int UnitComp(ZObject o, bool noRocks)
        {
            bool robot = o.IsRobot;
            var (tx, ty) = FootTile(o.LocX, o.LocY);
            int c = Comp(tx, ty, robot, noRocks);
            if (c >= 0) return c;
            long best = long.MaxValue; int bc = -1;
            for (int r = 1; r <= 2; r++)
                for (int y = ty - r; y <= ty + r; y++)
                    for (int x = tx - r; x <= tx + r; x++)
                    {
                        if (Math.Max(Math.Abs(x - tx), Math.Abs(y - ty)) != r) continue;
                        int k = Comp(x, y, robot, noRocks); if (k < 0) continue;
                        var (px, py) = FootCentre(x, y, robot);
                        long d = (long)(px - o.CenterX) * (px - o.CenterX) + (long)(py - o.CenterY) * (py - o.CenterY);
                        if (d < best) { best = d; bc = k; }
                    }
            return bc;
        }

        /// <summary>A unit of this kind can stand with its centre on (x, y) (box shrunk by 1 px like WithinImpassable) and
        /// that spot is in component c.</summary>
        public bool PointOk(int x, int y, bool robot, bool noRocks, int c)
        {
            var (tx, ty) = FootTileAt(x, y, robot);
            if (Comp(tx, ty, robot, noRocks) != c) return false;
            int half = robot ? 8 : 16;
            return BoxFree(x - half, y - half, half * 2, half * 2, robot, noRocks);
        }

        /// <summary>Box (top-left x, y, size w x h) shrunk by 1 px touches no blocked tile of the grid and stays on the map.</summary>
        public bool BoxFree(int x, int y, int w, int h, bool robot, bool noRocks)
        {
            var pf = W.Path;
            x += 1; y += 1; w -= 2; h -= 2;
            if (x < 0 || y < 0 || x + w >= pf.WidthPix || y + h >= pf.HeightPix) return false;
            int tx0 = x >> 4, ty0 = y >> 4, tx1 = (x + w - 1) >> 4, ty1 = (y + h - 1) >> 4;
            for (int j = ty0; j <= ty1; j++)
                for (int i = tx0; i <= tx1; i++)
                    if (!pf.TilePassableGrid(i, j, robot, noRocks)) return false;
            return true;
        }

        /// <summary>Nearest point to (x, y) where the unit fits and that lies in component c (ring search, deterministic
        /// scan order, up to <paramref name="maxTiles"/> tiles away).</summary>
        public bool Nearest(int x, int y, bool robot, bool noRocks, int c, out int rx, out int ry, int maxTiles = 64) =>
            Nearest(x, y, robot, noRocks, c, null, out rx, out ry, maxTiles);

        /// <summary>Nearest as above, skipping points <paramref name="skip"/> rejects (null = none).</summary>
        public bool Nearest(int x, int y, bool robot, bool noRocks, int c, Func<int, int, bool> skip, out int rx, out int ry, int maxTiles = 64)
        {   // 1.5 DV192 amended N12b (kit sim_notes11): a Bizon's goal off the lava unless the point asked for is in it (Sim/ZBigTanks.Ground.cs BizonDrySkip)
            var dry = robot ? null : W.BizonDrySkip(x, y, skip);
            if (dry != null && NearestCore(x, y, robot, noRocks, c, dry, out rx, out ry, maxTiles)) return true;
            return NearestCore(x, y, robot, noRocks, c, skip, out rx, out ry, maxTiles);
        }

        bool NearestCore(int x, int y, bool robot, bool noRocks, int c, Func<int, int, bool> skip, out int rx, out int ry, int maxTiles)
        {
            rx = x; ry = y;
            if (c < 0) return false;
            var (cx, cy) = FootTileAt(x, y, robot);
            long best = long.MaxValue;
            for (int r = 0; r <= maxTiles; r++)
            {
                if (best != long.MaxValue)
                {
                    long lim = (long)(r * 16 - 24); if (lim > 0 && lim * lim > best) break;   // no later ring can be closer
                }
                for (int ty = cy - r; ty <= cy + r; ty++)
                    for (int tx = cx - r; tx <= cx + r; tx++)
                    {
                        if (Math.Max(Math.Abs(tx - cx), Math.Abs(ty - cy)) != r) continue;
                        if (Comp(tx, ty, robot, noRocks) != c) continue;
                        var (px, py) = FootCentre(tx, ty, robot);
                        if (skip != null && skip(px, py)) continue;
                        long d = (long)(px - x) * (px - x) + (long)(py - y) * (py - y);
                        if (d < best) { best = d; rx = px; ry = py; }
                    }
            }
            return best != long.MaxValue;
        }
    }
}

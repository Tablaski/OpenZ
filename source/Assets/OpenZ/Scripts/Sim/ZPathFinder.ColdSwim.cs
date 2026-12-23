namespace OpenZ.Sim
{
    /// <summary>
    /// Kit l10_robot_freeze (N41, Sim/ZWorld.ColdSwim.cs): the robots' grids on a cold map with the rule on. An open-water tile weighs
    /// x mul in the robot grid and the robot grid without rocks (whole numbers). A robot's straight line (DirectPathPossible, Zod's
    /// shortcut past the A*) is refused when its centre line crosses <see cref="ColdLineTiles"/> or more open-water tiles, so the A* weighs
    /// the swim (review fix 3 Dec: before, any open-water tile within the body's margin of the line refused it, which sent most shore
    /// routes of level 10 to the A*: path searches 2-3 x and the path queue's longest wait 0.03 s -> 0.23 s in the headless matches).
    /// Vehicle grids, the Bizon's and the heavy tanks' grids: untouched. No call (rule off, any other map): coldT stays null, the line
    /// test returns at once, every weight is Zod's.
    /// A tile whose weights are set again later (a wreck, a prop or a tree tile cleared) gets Zod's water weight back; its line mark stays.
    /// Level 10 has none of those on open water.
    /// </summary>
    public sealed partial class ZPathFinder
    {
        bool[,] coldT;

        /// <summary>A robot's straight line that crosses this many open-water tiles (centre line, distinct tiles) or more is no straight line.</summary>
        public const int ColdLineTiles = 2;

        /// <summary>No cold tile (each world's InitPathfinding starts here).</summary>
        internal void ColdClear() { coldT = null; }

        /// <summary>Tile (x, y) is open water on a cold map: its robot weights x mul, it counts for the robot line test.</summary>
        internal void ColdOpenWater(int x, int y, int mul)
        {
            ForgetRoutes();
            if (!TileOnMap(x, y)) return;
            if (coldT == null || coldT.GetLength(0) != W || coldT.GetLength(1) != H) coldT = new bool[W, H];
            if (coldT[x, y]) return;
            coldT[x, y] = true;
            robot[x, y].side *= mul; robot[x, y].diag *= mul;
            robotNoRocks[x, y].side *= mul; robotNoRocks[x, y].diag *= mul;
        }

        /// <summary>DirectPathPossible hook (robots): the centre line from (sx, sy) to (ex, ey) crosses ColdLineTiles or more distinct open-water
        /// tiles. Whole numbers only: 4 px steps, each point start + delta * i / n (long maths, fixed order). False at once while the rule is off.</summary>
        bool ColdCrosses(int sx, int sy, int ex, int ey)
        {
            if (coldT == null) return false;
            long dx = ex - sx, dy = ey - sy;
            long adx = dx < 0 ? -dx : dx, ady = dy < 0 ? -dy : dy;
            long n = (adx > ady ? adx : ady) / 4 + 1;
            int count = 0, lastX = int.MinValue, lastY = int.MinValue;
            for (long i = 0; i <= n; i++)
            {
                int x = (int)(sx + dx * i / n), y = (int)(sy + dy * i / n);
                int tx = x >> 4, ty = y >> 4;
                if (tx == lastX && ty == lastY) continue;
                lastX = tx; lastY = ty;
                if (tx < 0 || ty < 0 || tx >= W || ty >= H || !coldT[tx, ty]) continue;
                if (++count >= ColdLineTiles) return true;
            }
            return false;
        }

        /// <summary>Checks: tile (x, y) is marked cold open water.</summary>
        public bool ColdTile(int x, int y) => coldT != null && TileOnMap(x, y) && coldT[x, y];
    }
}

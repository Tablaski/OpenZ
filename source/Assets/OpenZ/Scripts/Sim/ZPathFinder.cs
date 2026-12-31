using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public enum PfTile { Normal, Impassable, Water, Road }

    /// <summary>
    /// Port of zpath_finding.cpp + zpath_finding_astar.cpp: four tile grids (robot / vehicle, with and without destroyable
    /// barriers), integer side/diagonal weights (road 1/(1.689+0.5), water 1/0.7, vehicles summed over their 2x2),
    /// 4-connected regions, the straight-line "direct path" test and the 8-direction A* with Zod's quirks (Manhattan
    /// heuristic in tiles against weights of ~100, first-lowest open-list scan with swap-remove, the closed-list update
    /// bug, collinear-point removal, tile-centre output + the exact end point). Runs synchronously; the world delivers the
    /// result one tick later like Zod's path thread.
    /// </summary>
    public sealed partial class ZPathFinder
    {
        public struct Info { public int side, diag; public bool passable; }

        public int W, H, WidthPix, HeightPix;
        Info[,] robot, vehicle, robotNoRocks, vehicleNoRocks;
        int[,] robotRegion, vehicleRegion;
        int nextThreadId;
        internal bool[] JungleRavineFloor { get; set; }

        internal bool IsJungleRavineFloor(int x, int y) => JungleRavineFloor != null && TileOnMap(x, y) && JungleRavineFloor[y * W + x];
        /// <summary>OpenZ pathing layer: bumped on every passability change (ZReach components and lanes are cached by it).</summary>
        public int Version { get; private set; }
        void ForgetRoutes() { Version++; movementEdges.Clear(); }
        // Only local passability edits are eligible for cross-revision preview reuse.
        // Missing history, terrain replacement and resets are always cache misses.
        readonly (int version, int x, int y)[] edits = new (int, int, int)[128];
        internal bool UnchangedSince(int version, int left, int top, int right, int bottom)
        {
            if (version < 0 || version > Version || Version - version > edits.Length) return false;
            for (int i = Version; i > version; i--)
            {
                var edit = edits[i % edits.Length];
                if (edit.version != i || edit.x >= left && edit.x <= right &&
                    edit.y >= top && edit.y <= bottom) return false;
            }
            return true;
        }
        /// <summary>OpenZ pathing layer: the next FindPath skips the straight-line shortcut and runs the A* (set when the unit's
        /// real box would clip a wall on that line: the test below starts at loc + 8, a vehicle's centre is loc + 16).</summary>
        public bool ForceSearch;
        /// <summary>DV44 (ZCommit.cs): Zod A* searches run so far, and their work (open-list scans + closed-list walks; the path budget
        /// counts work per tick). Counters only: the search itself is Zod's.</summary>
        public int AStarRuns; public long Work;
        /// <summary>Level 16 (ZWorld.Crocodiles.cs): the factor on a water tile's weight in the ROBOT grids (1 = Zod; vehicles never enter water).</summary>
        public float WaterCost = 1f;

        public void Reset(int w, int h)
        {
            movementEdges.Clear();
            Version++;
            W = w; H = h; WidthPix = w * 16; HeightPix = h * 16;
            JungleRavineFloor = null;
            robot = new Info[w, h]; vehicle = new Info[w, h]; robotNoRocks = new Info[w, h]; vehicleNoRocks = new Info[w, h];
            robotRegion = new int[w, h]; vehicleRegion = new int[w, h];
            KindReset(w, h);   // 1.5 DV192 / DV193 (kit sim_notes11): the Bizon's and the heavy tanks' grids (Sim/ZBigTanks.Ground.cs)
        }

        /// <summary>zpath_finding.cpp:417-471 (C float tile_speed, int weights = truncation)</summary>
        public void SetTileInfo(int x, int y, PfTile t)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            if (IsJungleRavineFloor(x, y)) t = PfTile.Impassable;
            Version++;
            float speed = 1.0f; bool r = true, v = true;
            switch (t)
            {
                case PfTile.Normal: speed = 1.0f; break;
                case PfTile.Impassable: speed = 1.0f; r = v = false; break;
                case PfTile.Water: speed = (float)(1.0 / ZConst.WATER_SPEED); v = false; break;
                case PfTile.Road: speed = (float)(1.0 / (ZConst.ROAD_SPEED + 0.5)); break;
            }
            int side = (int)(float)(100 * speed);                 // int * float -> float, truncated to int
            int diag = (int)((1.414 * 100) * speed);       // double * float -> double, truncated
            robot[x, y] = new Info { side = side, diag = diag, passable = r };
            vehicle[x, y] = new Info { side = side, diag = diag, passable = v };
            robotNoRocks[x, y] = robot[x, y];
            vehicleNoRocks[x, y] = vehicle[x, y];
            if (t == PfTile.Water && WaterCost != 1f) { robot[x, y].side = robotNoRocks[x, y].side = (int)(float)(100 * (float)(speed * WaterCost)); robot[x, y].diag = robotNoRocks[x, y].diag = (int)((1.414 * 100) * (float)(speed * WaterCost)); }   // level 16: the swamp weighs double for robots
            KindTileInfo(x, y, t);   // 1.5 DV192 / DV193 (kit sim_notes11)
        }

        /// <summary>zpath_finding.cpp:473-546: a vehicle tile weighs the sum of its 2x2 footprint.</summary>
        public void SetTileWideWeights()
        {
            var ws = new int[W, H]; var wd = new int[W, H];
            for (int i = 0; i < W; i++)
                for (int j = 0; j < H; j++)
                {
                    int s = vehicle[i, j].side, d = vehicle[i, j].diag;
                    if (i + 1 < W) { s += vehicle[i + 1, j].side; d += vehicle[i + 1, j].diag; }
                    if (j + 1 < H) { s += vehicle[i, j + 1].side; d += vehicle[i, j + 1].diag; }
                    if (i + 1 < W && j + 1 < H) { s += vehicle[i + 1, j + 1].side; d += vehicle[i + 1, j + 1].diag; }
                    ws[i, j] = s; wd[i, j] = d;
                }
            for (int i = 0; i < W; i++)
                for (int j = 0; j < H; j++)
                {
                    vehicle[i, j].side = vehicleNoRocks[i, j].side = ws[i, j];
                    vehicle[i, j].diag = vehicleNoRocks[i, j].diag = wd[i, j];
                }
        }

        /// <summary>zpath_finding.cpp:608-627</summary>
        public void SetImpassable(int x, int y, bool impassable = true, bool destroyable = false)
        {
            if (!TileOnMap(x, y) || IsJungleRavineFloor(x, y)) return;
            Version++;
            edits[Version % edits.Length] = (Version, x, y);
            robot[x, y].passable = !impassable;
            vehicle[x, y].passable = !impassable;
            robotNoRocks[x, y].passable = !impassable || destroyable;
            vehicleNoRocks[x, y].passable = !impassable || destroyable;
            KindImpass(x, y, impassable, destroyable);   // 1.5 DV192 / DV193 (kit sim_notes11)
        }

        public bool TileOnMap(int tx, int ty) => tx >= 0 && ty >= 0 && tx < W && ty < H;
        public void RestoreTerrainPassability(int x, int y, bool robots, bool vehicles)
        {
            if (!TileOnMap(x, y) || IsJungleRavineFloor(x, y)) return;
            Version++;
            edits[Version % edits.Length] = (Version, x, y);
            robot[x, y].passable = robotNoRocks[x, y].passable = robots;
            vehicle[x, y].passable = vehicleNoRocks[x, y].passable = vehicles;
        }
        public bool TilePassable(int tx, int ty, bool isRobot) =>
            TileOnMap(tx, ty) && Passable(isRobot ? robot : VG, tx, ty);   // 1.5 DV192 / DV193 (kit sim_notes11): VG = the vehicle grid of the grid kind now
        /// <summary>OpenZ pathing layer: passability on one of the four grids (with / without destroyable rocks).</summary>
        public bool TilePassableGrid(int tx, int ty, bool isRobot, bool noRocks) => TileOnMap(tx, ty) && Passable(Grid(isRobot, noRocks), tx, ty);

        // Refill caller-owned scratch on every scan, including temporary fog and repair views.
        internal bool[] ScanPassability(bool isRobot, bool noRocks, ref bool[] scanTiles)
        {
            var grid = Grid(isRobot, noRocks);
            if (scanTiles == null || scanTiles.Length != W * H) scanTiles = new bool[W * H];
            var tiles = scanTiles;
            if (HasKnownRockMask || HasRepairedBridgePreview)
            {
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++) tiles[y * W + x] = Passable(grid, x, y);
            }
            else
            {
                // The rectangular source grid stores each column contiguously.
                for (int x = 0; x < W; x++)
                    for (int y = 0; y < H; y++) tiles[y * W + x] = grid[x, y].passable;
            }
            return tiles;
        }
        internal bool[] ScanFootprints(bool isRobot, bool noRocks, ref bool[] scanTiles)
        {
            var tiles = ScanPassability(isRobot, noRocks, ref scanTiles);
            if (isRobot) return tiles;
            // Replace vehicle tiles with valid footprint anchors in forward order.
            // Every other tile in the 2x2 square is still unmodified when read.
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int k = y * W + x;
                    tiles[k] = x + 1 < W && y + 1 < H && tiles[k] && tiles[k + 1] &&
                        tiles[k + W] && tiles[k + W + 1];
                }
            return tiles;
        }
        /// <summary>OpenZ pathing layer: the exact A* move rule (TileOk below); ex, ey == sx, sy tests the footprint alone.</summary>
        public bool StepOk(int sx, int sy, int ex, int ey, bool isRobot, bool noRocks) => TileOk(sx, sy, ex, ey, isRobot, Grid(isRobot, noRocks));
        HashSet<(int X, int Y)> knownRockTiles;
        internal bool HasKnownRockMask => knownRockTiles != null;
        ZObject previewRepairedBridge;
        internal bool HasRepairedBridgePreview => previewRepairedBridge != null;

        internal readonly struct RepairedBridgeScope : IDisposable
        {
            readonly ZPathFinder path;
            readonly ZObject previous;

            internal RepairedBridgeScope(ZPathFinder path, ZObject bridge)
            {
                this.path = path;
                previous = path.previewRepairedBridge;
                path.previewRepairedBridge = bridge;
            }

            public void Dispose() => path.previewRepairedBridge = previous;
        }

        internal RepairedBridgeScope PreviewRepairedBridge(ZObject bridge) => new(this, bridge);

        internal readonly struct KnownRockScope : IDisposable
        {
            readonly ZPathFinder path;
            readonly HashSet<(int X, int Y)> previous;
            internal KnownRockScope(ZPathFinder path, HashSet<(int X, int Y)> tiles)
            {
                this.path = path;
                previous = path.knownRockTiles;
                path.knownRockTiles = tiles;
            }
            public void Dispose() => path.knownRockTiles = previous;
        }

        internal KnownRockScope UseKnownRocks(HashSet<(int X, int Y)> tiles) => new KnownRockScope(this, tiles);

        bool Passable(Info[,] grid, int x, int y) => (grid[x, y].passable ||
            previewRepairedBridge != null && !IsJungleRavineFloor(x, y) &&
            ZWorld.BridgeCentreTile(previewRepairedBridge, x, y)) &&
            (knownRockTiles == null || grid == robotNoRocks || grid == VGN || !knownRockTiles.Contains((x, y)));

        Info[,] Grid(bool isRobot, bool noRocks) => isRobot ? (noRocks ? robotNoRocks : robot) : (noRocks ? VGN : VG);   // 1.5 DV192 / DV193 (kit sim_notes11)

        // ------------------------------------------------------------------ regions (zpath_finding.cpp:159-285)
        public void RebuildRegions() { BuildRegions(robot, robotRegion); BuildRegions(vehicle, vehicleRegion); KindRegions(); }   // 1.5 DV192 / DV193 (kit sim_notes11)

        void BuildRegions(Info[,] info, int[,] region)
        {
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) region[x, y] = info[x, y].passable ? -1 : -2;
            int cur = 0; var q = new List<(int, int)>(W * H);
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                    if (region[x, y] == -1)
                    {
                        q.Clear(); region[x, y] = cur; q.Add((x, y));
                        for (int i = 0; i < q.Count; i++)
                        {
                            var (nx, ny) = q[i];
                            Fill(region, q, nx - 1, ny, cur); Fill(region, q, nx + 1, ny, cur);
                            Fill(region, q, nx, ny - 1, cur); Fill(region, q, nx, ny + 1, cur);
                        }
                        cur++;
                    }
        }

        void Fill(int[,] region, List<(int, int)> q, int x, int y, int cur)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || region[x, y] != -1) return;
            region[x, y] = cur; q.Add((x, y));
        }

        public bool InSameRegion(int sx, int sy, int ex, int ey, bool isRobot)
        {
            sx >>= 4; sy >>= 4; ex >>= 4; ey >>= 4;
            if (sx < 0 || sy < 0 || ex < 0 || ey < 0 || sx >= W || sy >= H || ex >= W || ey >= H) return true;
            return isRobot ? robotRegion[sx, sy] == robotRegion[ex, ey] : VR[sx, sy] == VR[ex, ey];   // 1.5 DV192 / DV193 (kit sim_notes11)
        }

        // ------------------------------------------------------------------ movement blocking (zpath_finding.cpp:629-698)
        public bool WithinImpassable(int x, int y, int w, int h, out int stopX, out int stopY, bool isRobot)
        {
            stopX = stopY = 0;
            if (x < 0 || y < 0 || x + w >= WidthPix || y + h >= HeightPix) return true;
            var tc = isRobot ? robot : VG;   // 1.5 DV192 / DV193 (kit sim_notes11)
            int tx = x >> 4, ty = y >> 4, tw = w >> 4, th = h >> 4;
            if (w % 16 != 0) tw += 1;
            if (h % 16 != 0) th += 1;
            int tex = Math.Min(tx + tw, (WidthPix >> 4) - 1), tey = Math.Min(ty + th, (HeightPix >> 4) - 1);
            for (int i = tx, ip = tx << 4; i <= tex; i++, ip += 16)
                for (int j = ty, jp = ty << 4; j <= tey; j++, jp += 16)
                    if (!tc[i, j].passable)
                    {
                        if (x >= ip + 16 || y >= jp + 16 || x + w <= ip || y + h <= jp) continue;
                        stopX = i << 4; stopY = j << 4;
                        return true;
                    }
            return false;
        }

        /// <summary>zpath_finding.cpp:568-595</summary>
        public bool ShouldBeAbleToMoveTo(int sx, int sy, int ex, int ey, bool isRobot)
        {
            if (!InSameRegion(sx, sy, ex, ey, isRobot)) return false;
            int tx = ex >> 4, ty = ey >> 4;
            if (isRobot) return TilePassable(tx, ty, true);
            return TilePassable(tx, ty, false) && TilePassable(tx + 1, ty, false) && TilePassable(tx, ty + 1, false) && TilePassable(tx + 1, ty + 1, false);
        }

        /// <summary>zpath_finding.cpp:700-712: impassable for the normal grid but passable for the no-rocks grid.</summary>
        public bool HasDestroyableBarrier(int x, int y) =>
            TileOnMap(x, y) && robotNoRocks[x, y].passable && !robot[x, y].passable;

        /// <summary>ZPath_Finding_Bresenham (zpath_finding.cpp:13-92): tiles after the start up to and including the end.</summary>
        public static IEnumerable<(int x, int y)> Bresenham(int stx, int sty, int etx, int ety, int w, int h)
        {
            foreach (var tile in WalkTiles(stx, sty, etx, ety, w, h)) yield return tile;
        }

        internal static TileLine WalkTiles(int stx, int sty, int etx, int ety, int w, int h) => new(stx, sty, etx, ety, w, h);

        internal struct TileLine
        {
            readonly int endX, endY, dx, dy, stepX, stepY;
            readonly bool valid;
            int x, y, fraction;

            internal TileLine(int stx, int sty, int etx, int ety, int w, int h)
            {
                valid = stx >= 0 && sty >= 0 && stx < w && sty < h && etx >= 0 && ety >= 0 && etx < w && ety < h;
                x = stx; y = sty; endX = etx; endY = ety;
                int spanX = valid ? etx - stx : 0, spanY = valid ? ety - sty : 0;
                stepX = spanX < 0 ? -1 : 1; stepY = spanY < 0 ? -1 : 1;
                dx = Math.Abs(spanX * 2); dy = Math.Abs(spanY * 2);
                fraction = dy > dx ? dx * 2 - dy : dy * 2 - dx;
            }

            public TileLine GetEnumerator() => this;
            public (int x, int y) Current => (x, y);

            public bool MoveNext()
            {
                if (!valid) return false;
                if (dy > dx)
                {
                    if (y == endY) return false;
                    if (fraction >= 0) { x += stepX; fraction -= dy; }
                    y += stepY; fraction += dx;
                }
                else
                {
                    if (x == endX) return false;
                    if (fraction >= 0) { y += stepY; fraction -= dx; }
                    x += stepX; fraction += dy;
                }
                return true;
            }
        }

        // ------------------------------------------------------------------ Find_Path (zpath_finding.cpp:810-900)
        /// <summary>Returns 0 when no search is needed (direct line possible, or start/end in different regions: the unit
        /// then heads straight for the target like Zod). Otherwise a non-zero id and the path in <paramref name="points"/>.</summary>
        public int FindPath(int sx, int sy, int ex, int ey, bool isRobot, bool hasExplosives, out List<(int x, int y)> points) { int rp = ZRuleProf.Enter(ZRuleProf.Path); int r = FindPathCore(sx, sy, ex, ey, isRobot, hasExplosives, out points); ZRuleProf.Exit(rp); return r; }   // b109: rule tick timer per part, log only (Sim/ZRuleProf.cs)
        // A mask contains only TileOk answers. Traffic, costs and temporary views are request-specific.
        readonly Dictionary<Info[,], ushort[]> movementEdges = new();
        int edgeVersion = -1;

        void RefreshMovementEdges()
        {
            if (edgeVersion >= 0 && Version > edgeVersion && Version - edgeVersion <= edits.Length)
            {
                for (int i = Version; i > edgeVersion; i--)
                {
                    var edit = edits[i % edits.Length];
                    if (edit.version != i) break;
                    // A step from (sx, sy) reads at most [sx-1, sx+2] x [sy-1, sy+2],
                    // including both corners of a diagonal move with a 2x2 footprint.
                    int left = Math.Max(0, edit.x - 2), right = Math.Min(W - 1, edit.x + 1);
                    int top = Math.Max(0, edit.y - 2), bottom = Math.Min(H - 1, edit.y + 1);
                    foreach (var mask in movementEdges.Values)
                        for (int y = top; y <= bottom; y++)
                            Array.Clear(mask, y * W + left, right - left + 1);
                    if (i == edgeVersion + 1) return;
                }
            }
            // A grid reset, incomplete edit history or untracked change requires a full refresh.
            foreach (var mask in movementEdges.Values) Array.Clear(mask, 0, mask.Length);
        }

        internal ushort[] MovementEdges(bool isRobot, bool noRocks)
        {
            if (HasKnownRockMask || HasRepairedBridgePreview) return null;
            if (edgeVersion != Version)
            {
                RefreshMovementEdges();
                edgeVersion = Version;
            }
            var grid = Grid(isRobot, noRocks);
            if (!movementEdges.TryGetValue(grid, out var edges))
                movementEdges[grid] = edges = new ushort[W * H];
            return edges;
        }

        int FindPathCore(int sx, int sy, int ex, int ey, bool isRobot, bool hasExplosives, out List<(int x, int y)> points)
        {
            points = null;
            bool force = ForceSearch; ForceSearch = false;
            if (!force && DirectPathPossible(sx, sy, ex, ey, isRobot, hasExplosives)) return 0;
            if (!InSameRegion(sx, sy, ex, ey, isRobot)) return 0;
            int requestId = NextRequestId();
            AStarRuns++;                                                                   // DV44 path budget (ZCommit.cs): searches per tick
            points = AStar(sx, sy, ex, ey, isRobot, TilesFor(isRobot, hasExplosives), MovementEdges(isRobot, hasExplosives));
            return requestId;
        }

        internal List<(int X, int Y)> PreviewDetour(int sx, int sy, int ex, int ey, bool isRobot, ushort[] edges = null)
        {
            if (!ZRuleProf.ProfilePathQuery) return PreviewDetourCore(sx, sy, ex, ey, isRobot, edges);
            int profile = ZRuleProf.Enter(ZRuleProf.Path);
            try { return PreviewDetourCore(sx, sy, ex, ey, isRobot, edges); }
            finally { ZRuleProf.Exit(profile); }
        }

        List<(int X, int Y)> PreviewDetourCore(int sx, int sy, int ex, int ey, bool isRobot, ushort[] edges)
        {
            if (!HasRepairedBridgePreview && !InSameRegion(sx, sy, ex, ey, isRobot)) return null;
            // A candidate route has no order or deferred path request.
            // Preview distances use the same units as terrain costs (vehicles sum four tiles).
            return AStar(sx, sy, ex, ey, isRobot, TilesFor(isRobot, hasExplosives: false), edges,
                heuristicWeight: isRobot ? 100 : 400);
        }

        Info[,] TilesFor(bool isRobot, bool hasExplosives) =>
            isRobot ? (hasExplosives ? robotNoRocks : robot) : (hasExplosives ? VGN : VG);

        internal int NextRequestId()
        {
            if (++nextThreadId == 0) nextThreadId++;
            return nextThreadId;
        }

        /// <summary>zpath_finding.cpp:903-1019</summary>
        public bool DirectPathPossible(int sx, int sy, int ex, int ey, bool isRobot, bool hasExplosives)
        {
            if (!ZRuleProf.ProfilePathQuery) return DirectPathPossibleCore(sx, sy, ex, ey, isRobot, hasExplosives);
            int profile = ZRuleProf.Enter(ZRuleProf.Path);
            try { return DirectPathPossibleCore(sx, sy, ex, ey, isRobot, hasExplosives); }
            finally { ZRuleProf.Exit(profile); }
        }

        bool DirectPathPossibleCore(int sx, int sy, int ex, int ey, bool isRobot, bool hasExplosives)
        {
            const int crawl = 4;
            if (sx == ex && sy == ey) return true; if (isRobot && ColdCrosses(sx, sy, ex, ey)) return false;   /* 1.6 kit l10_robot_freeze (N41): a robot's line over 2+ tiles of a snow map's open water is no straight line (Sim/ZPathFinder.ColdSwim.cs); off: false at once */
            double x = sx, y = sy, dx = ex - sx, dy = ey - sy;
            int distLeft = (int)Math.Sqrt(dx * dx + dy * dy);
            double hyp = Math.Abs(dx) > Math.Abs(dy) ? 1 / Math.Cos(Math.Atan2(Math.Abs(dy), Math.Abs(dx)))
                                                     : 1 / Math.Sin(Math.Atan2(Math.Abs(dy), Math.Abs(dx)));
            var tc = isRobot ? (hasExplosives ? robotNoRocks : robot) : (hasExplosives ? VGN : VG); /* 1.5 DV192 / DV193 (kit sim_notes11) */
            double distCheck = (isRobot ? (8 + 8 + 1) : (16 + 8 + 1)) * hyp;
            int bc = isRobot ? 1 : 2;
            int A = -1 * (sy - ey), B = sx - ex, C = -1 * (A * sx + B * sy);
            double under = Math.Sqrt((double)(A * A + B * B));
            dx /= distLeft; dy /= distLeft; dx *= crawl; dy *= crawl;
            distCheck *= under;
            int previousX = int.MinValue, previousY = int.MinValue;
            while (distLeft > 0)
            {
                int ctx = (int)(x / 16), cty = (int)(y / 16);
                if (ctx != previousX || cty != previousY)
                {
                    for (int tx = ctx - bc; tx <= ctx + bc; tx++)
                    {
                        if (tx < 0 || tx >= W) continue;
                        int first = cty - bc, last = cty + bc;
                        // The line and clearance stay fixed. In an overlapping column
                        // only the rows outside the previous sample need testing.
                        if (previousX != int.MinValue && tx >= previousX - bc && tx <= previousX + bc)
                        {
                            if (cty == previousY) continue;
                            if (cty > previousY) first = Math.Max(first, previousY + bc + 1);
                            else last = Math.Min(last, previousY - bc - 1);
                        }
                        for (int ty = first; ty <= last; ty++)
                        {
                            if (ty < 0 || ty >= H) continue;
                            if (Passable(tc, tx, ty) && !LavaLine(tx, ty) && (isRobot || !IceLine(tx, ty))) continue;   // 1.5 DV192 amended N12b (kit sim_notes11): for the Bizon a lava tile is no straight line: the A* weighs it
                            int cx = tx * 16 + 8, cy = ty * 16 + 8;
                            if (distCheck >= Math.Abs(A * cx + B * cy + C)) return false;
                        }
                    }
                    previousX = ctx; previousY = cty;
                }
                x += dx; y += dy; distLeft -= crawl;
            }
            return true;
        }

        // ------------------------------------------------------------------ A* (zpath_finding_astar.cpp)
        struct P { public int x, y, px, py, g, h, f; }

        sealed class PArray
        {
            public P[] list = new P[1000]; public int size;
            public readonly int[] index;
            public readonly int width;
            /// <summary>1.3 item 25 (the open list only, ZWorld.PerfFastRules): a binary min-heap of list places keyed by (f, place), so the
            /// pop takes in O(log n) the very entry Zod's scan takes (the lowest f; among equal f the first in list order). Add and Zod's
            /// swap-remove keep it in step; the list, its order and the index (its stale entries included) are exactly as before.</summary>
            public bool Heaped;
            // A signed score in the high word followed by the nonnegative list position
            // compares exactly like (f, place), without two random list reads per comparison.
            long[] heap = new long[1000];
            int[] hpos = new int[1000];
            int hsize;
            long Key(int i) => ((long)list[i].f << 32) | (uint)i;
            static int Place(long key) => unchecked((int)key);
            public PArray(int w, int h)
            {
                width = w;
                index = new int[w * h];
                Array.Fill(index, -1);
            }
            public void Add(P p)
            {
                if (size >= list.Length) Array.Resize(ref list, list.Length * 2);
                list[size] = p;
                index[p.y * width + p.x] = size++;
                if (Heaped) HeapInsert(size - 1);
            }
            public void RemoveMinimum(int x, int y)
            {
                int tile = y * width + x;
                int i = index[tile]; if (i == -1) return;
                if (Heaped) PopMinimum();
                index[tile] = -1; size--; list[i] = list[size]; index[list[i].y * width + list[i].x] = i;
                if (Heaped && i != size)
                {
                    // The swapped entry keeps its f score and moves to a lower list index.
                    // Its heap key can only decrease, so only the upwards repair is needed.
                    int heapIndex = hpos[size];
                    heap[heapIndex] = Key(i);
                    Up(heapIndex);
                }
            }
            /// <summary>The place of the entry Zod's lowest_f_cost scan returns (Heaped only, size > 0).</summary>
            public int MinPos => Place(heap[0]);
            public void LowerCost(int x, int y, int cost)
            {
                int i = index[y * width + x];
                list[i].f = cost;
                heap[hpos[i]] = Key(i);
                Up(hpos[i]);
            }
            void HeapInsert(int pos)
            {
                if (hsize >= heap.Length) Array.Resize(ref heap, heap.Length * 2);
                if (pos >= hpos.Length) Array.Resize(ref hpos, Math.Max(hpos.Length * 2, pos + 1));
                heap[hsize++] = Key(pos);
                Up(hsize - 1);
            }
            void Up(int k)
            {
                long p = heap[k];
                while (k > 0)
                {
                    int parent = (k - 1) >> 1;
                    long q = heap[parent];
                    if (p >= q) break;
                    heap[k] = q;
                    hpos[Place(q)] = k;
                    k = parent;
                }
                heap[k] = p;
                hpos[Place(p)] = k;
            }
            // Both the distance field and A* always remove MinPos.
            void PopMinimum()
            {
                long p = heap[--hsize];
                if (hsize == 0) return;
                int k = 0;
                while (true)
                {
                    int c = 2 * k + 1;
                    if (c >= hsize) break;
                    if (c + 1 < hsize && heap[c + 1] < heap[c]) c++;
                    long q = heap[c];
                    if (q >= p) break;
                    heap[k] = q;
                    hpos[Place(q)] = k;
                    k = c;
                }
                heap[k] = p;
                hpos[Place(p)] = k;
            }
            /// <summary>Back to an empty list with every index at -1, for the next search. An entry that left the open list is on the
            /// closed list (`moved`), so the two lists name every tile whose index was ever set (Remove leaves the index of the last
            /// entry it takes off set: Zod's swap-remove writes it back).</summary>
            public void Clear(PArray moved)
            {
                // Large detours touch much of the map. A sequential reset avoids two
                // scattered writes per expanded tile. Small searches keep the sparse reset.
                if (size + (moved?.size ?? 0) > index.Length / 8) Array.Fill(index, -1);
                else
                {
                    for (int i = 0; i < size; i++) index[list[i].y * width + list[i].x] = -1;
                    if (moved != null) for (int i = 0; i < moved.size; i++) index[moved.list[i].y * width + moved.list[i].x] = -1;
                }
                size = 0; hsize = 0;
            }
        }
        PArray aOpen, aClosed;                                                          // the two lists of the search, kept between searches (cleared, not built anew)

        // Minimum robot travel cost to every tile on the current grid, including the map's starting blockers.
        internal int[,] RobotTravelCosts(int startPx, int startPy) => RobotTravelCosts(startPx, startPy, null);

        // Optional parent tiles let the map editor draw the actual minimum-cost route.
        internal int[,] RobotTravelCosts(int startPx, int startPy, int[] parents)
        {
            var costs = new int[W, H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    costs[x, y] = int.MaxValue;

            int sx = startPx >> 4, sy = startPy >> 4;
            if (!TilePassable(sx, sy, true)) return costs;
            var open = new PArray(W, H) { Heaped = true };
            costs[sx, sy] = 0;
            open.Add(new P { x = sx, y = sy });
            while (open.size > 0)
            {
                var current = open.list[open.MinPos];
                open.RemoveMinimum(current.x, current.y);
                open.index[current.y * W + current.x] = -1;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int x = current.x + dx, y = current.y + dy;
                        if (!TileOk(current.x, current.y, x, y, true, robot)) continue;
                        int cost = current.f + Gf(current, x, y, robot);
                        if (cost >= costs[x, y]) continue;
                        costs[x, y] = cost;
                        if (parents != null) parents[y * W + x] = current.y * W + current.x;
                        if (open.index[y * W + x] < 0) open.Add(new P { x = x, y = y, f = cost });
                        else open.LowerCost(x, y, cost);
                    }
            }
            return costs;
        }

        List<(int, int)> AStar(int startPx, int startPy, int endPx, int endPy, bool isRobot, Info[,] t, ushort[] edges = null, int heuristicWeight = 1)
        {
            int sx = startPx / 16, sy = startPy / 16, ex = endPx / 16, ey = endPy / 16;
            AmphEnds(ref sx, ref sy, ref ex, ref ey, isRobot, t);   // 1.5 DV192 amended N12b (kit sim_notes11): the Bizon's grid on a lava map: a closed end tile moves to an open one, the A* weighs the lava (Sim/ZBigTanks.Ground.cs)
            var result = new List<(int, int)>();
            if (!TileOk(sx, sy, sx, sy, isRobot, t) || !TileOk(ex, ey, ex, ey, isRobot, t)) { result.Add((endPx, endPy)); return result; }
            if (aOpen == null || aOpen.width != W || aOpen.index.Length != W * H) { aOpen = new PArray(W, H); aClosed = new PArray(W, H); }
            else { aOpen.Clear(aClosed); aClosed.Clear(null); }                           // (what the last search left; a search that threw is cleared here too)
            var open = aOpen; var closed = aClosed;
            open.Heaped = ZWorld.PerfFastRules;                                           // 1.3 item 25: the same pops from a heap (set before the first Add)
            open.Add(new P { x = sx, y = sy });
            P cp = default;
            while (open.size > 0)
            {
                if (open.Heaped) cp = open.list[open.MinPos];                  // 1.3 item 25: the same entry (lowest f, first in list order) from the heap
                else
                {
                    cp = open.list[0];                                         // lowest_f_cost: first strictly lower wins
                    for (int i = 0; i < open.size; i++) if (cp.f > open.list[i].f) cp = open.list[i];
                }
                Work += open.size + 8;                                         // DV44 path budget (ZCommit.cs): counter only
                if (cp.x == ex && cp.y == ey) break;
                open.RemoveMinimum(cp.x, cp.y); closed.Add(cp);
                // Use the travel preview's StepOk mask, preserving Zod's x-major insertion order.
                int mask = edges == null ? 0 : edges[cp.y * W + cp.x];
                if (mask == 0)
                {
                    mask = 1 << 9;
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            if ((dx != 0 || dy != 0) && TileOk(cp.x, cp.y, cp.x + dx, cp.y + dy, isRobot, t))
                            {
                                mask |= 1 << ((dy + 1) * 3 + dx + 1);
                                AddOpen(cp, cp.x + dx, cp.y + dy, open, closed, ex, ey, t, heuristicWeight);
                            }
                    if (edges != null) edges[cp.y * W + cp.x] = (ushort)mask;
                    continue;
                }
                if ((mask & (1 << 0)) != 0) AddOpen(cp, cp.x - 1, cp.y - 1, open, closed, ex, ey, t, heuristicWeight);
                if ((mask & (1 << 3)) != 0) AddOpen(cp, cp.x - 1, cp.y, open, closed, ex, ey, t, heuristicWeight);
                if ((mask & (1 << 6)) != 0) AddOpen(cp, cp.x - 1, cp.y + 1, open, closed, ex, ey, t, heuristicWeight);
                if ((mask & (1 << 1)) != 0) AddOpen(cp, cp.x, cp.y - 1, open, closed, ex, ey, t, heuristicWeight);
                if ((mask & (1 << 7)) != 0) AddOpen(cp, cp.x, cp.y + 1, open, closed, ex, ey, t, heuristicWeight);
                if ((mask & (1 << 2)) != 0) AddOpen(cp, cp.x + 1, cp.y - 1, open, closed, ex, ey, t, heuristicWeight);
                if ((mask & (1 << 5)) != 0) AddOpen(cp, cp.x + 1, cp.y, open, closed, ex, ey, t, heuristicWeight);
                if ((mask & (1 << 8)) != 0) AddOpen(cp, cp.x + 1, cp.y + 1, open, closed, ex, ey, t, heuristicWeight);
            }
            var path = new List<P>();
            if (cp.x == ex && cp.y == ey)
                while (true)
                {
                    if (open.Heaped) path.Add(cp); else path.Insert(0, cp);       // 1.3 item 25: Add, then one Reverse below (the same list)
                    int i = closed.index[cp.py * W + cp.px];
                    if (i < 0) i = closed.size; else cp = closed.list[i];
                    Work += i + 1;                                                 // DV44 path budget (ZCommit.cs): counter only (what that walk cost)
                    if (i >= closed.size) { path.Clear(); break; }
                    if (cp.x == sx && cp.y == sy) break;
                }
            if (open.Heaped) path.Reverse();
            // remove redundant points (same direction in and out)
            for (int i = 0; i < path.Count;)
            {
                if (i != 0 && i + 1 != path.Count && Dir(path[i - 1], path[i]) == Dir(path[i], path[i + 1])) path.RemoveAt(i);
                else i++;
            }
            foreach (var p in path) result.Add(isRobot ? (p.x * 16 + 8, p.y * 16 + 8) : (p.x * 16 + 16, p.y * 16 + 16));
            result.Add((endPx, endPy));
            return result;
        }

        static int Hf(int sx, int sy, int fx, int fy) => Math.Abs(sx - fx) + Math.Abs(sy - fy);
        static int Gf(P c, int nx, int ny, Info[,] t) => c.x == nx || c.y == ny ? t[nx, ny].side : t[nx, ny].diag;

        void AddOpen(P cp, int nx, int ny, PArray open, PArray closed, int ex, int ey, Info[,] t, int heuristicWeight)
        {
            int tile = ny * W + nx;
            if (open.index[tile] != -1) return;
            if (closed.index[tile] != -1)
            {
                // Zod: `if(int i = point_index[..] != -1)` assigns the comparison (1), so it re-parents closed entry #1
                if (closed.size > 1)
                {
                    ref P ip = ref closed.list[1];
                    int g = Gf(cp, nx, ny, t) + cp.g;
                    if (ip.g > g) { ip.g = g; ip.h = heuristicWeight * Hf(nx, ny, ex, ey); ip.f = ip.g + ip.h; ip.px = cp.x; ip.py = cp.y; }
                }
                return;
            }
            var np = new P { x = nx, y = ny, g = Gf(cp, nx, ny, t) + cp.g, h = heuristicWeight * Hf(nx, ny, ex, ey), px = cp.x, py = cp.y };
            np.f = np.g + np.h;
            open.Add(np);
        }

        bool Pass(Info[,] t, int x, int y) => x >= 0 && y >= 0 && x < W && y < H && Passable(t, x, y);

        bool TileOk(int sx, int sy, int ex, int ey, bool isRobot, Info[,] t)
        {
            if (isRobot)
            {
                if (ex < 0 || ey < 0 || ex >= W || ey >= H) return false;
                if (!Passable(t, ex, ey)) return false;
                if (ex == sx || ey == sy) return true;
                if (!Pass(t, sx + (ex - sx), sy)) return false;
                if (!Pass(t, sx, sy + (ey - sy))) return false;
                return true;
            }
            if (ex < 0 || ey < 0 || ex + 1 >= W || ey + 1 >= H) return false;
            if (!Passable(t, ex, ey) || !Passable(t, ex + 1, ey) || !Passable(t, ex, ey + 1) || !Passable(t, ex + 1, ey + 1)) return false;
            if (ex == sx || ey == sy) return true;
            if (ex > sx && ey < sy) return Pass(t, sx, sy - 1) && Pass(t, sx + 2, sy + 1);        // upper right
            if (ex < sx && ey < sy) return Pass(t, sx + 1, sy - 1) && Pass(t, sx - 1, sy + 1);    // upper left
            if (ex > sx && ey > sy) return Pass(t, sx + 2, sy) && Pass(t, sx, sy + 2);            // lower right
            return Pass(t, sx - 1, sy) && Pass(t, sx + 1, sy + 2);                                  // lower left
        }

        static int Dir(P lp, P cp)
        {
            if (cp.x > lp.x) return cp.y == lp.y ? 0 : cp.y < lp.y ? 1 : 7;
            if (cp.x == lp.x) return cp.y > lp.y ? 2 : 6;
            return cp.y < lp.y ? 3 : cp.y > lp.y ? 5 : 4;
        }
    }
}

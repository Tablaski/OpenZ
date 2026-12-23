using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public enum PfTile { Normal, Impassable, Water, Road }

                 
                                                                                                                           
                                                                                                                   
                                                                                                                     
                                                                                                                        
                                                                                                                           
                                                     
                  
    public sealed partial class ZPathFinder
    {
        public struct Info { public int side, diag; public bool passable; }

        public int W, H, WidthPix, HeightPix;
        Info[,] robot, vehicle, robotNoRocks, vehicleNoRocks;
        int[,] robotRegion, vehicleRegion;
        int nextThreadId;
        /// <summary>OpenZ pathing layer: bumped on every passability change (ZReach components and lanes are cached by it).</summary>
        public int Version { get; private set; }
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
            Version++;
            W = w; H = h; WidthPix = w * 16; HeightPix = h * 16;
            robot = new Info[w, h]; vehicle = new Info[w, h]; robotNoRocks = new Info[w, h]; vehicleNoRocks = new Info[w, h];
            robotRegion = new int[w, h]; vehicleRegion = new int[w, h];
            KindReset(w, h);   // 1.5 DV192 / DV193 (kit sim_notes11): the Bizon's and the heavy tanks' grids (Sim/ZBigTanks.Ground.cs)
        }

        /// <summary>zpath_finding.cpp:417-471 (C float tile_speed, int weights = truncation)</summary>
        public void SetTileInfo(int x, int y, PfTile t)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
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
            ForgetRoutes();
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
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            Version++;
            robot[x, y].passable = !impassable;
            vehicle[x, y].passable = !impassable;
            robotNoRocks[x, y].passable = !impassable || destroyable;
            vehicleNoRocks[x, y].passable = !impassable || destroyable;
            KindImpass(x, y, impassable, destroyable);   // 1.5 DV192 / DV193 (kit sim_notes11)
        }

        public bool TileOnMap(int tx, int ty) => tx >= 0 && ty >= 0 && tx < W && ty < H;
        public bool TilePassable(int tx, int ty, bool isRobot) =>
            TileOnMap(tx, ty) && (isRobot ? robot[tx, ty].passable : VG[tx, ty].passable);   // 1.5 DV192 / DV193 (kit sim_notes11): VG = the vehicle grid of the grid kind now
        /// <summary>OpenZ pathing layer: passability on one of the four grids (with / without destroyable rocks).</summary>
        public bool TilePassableGrid(int tx, int ty, bool isRobot, bool noRocks) => TileOnMap(tx, ty) && Grid(isRobot, noRocks)[tx, ty].passable;
        /// <summary>OpenZ pathing layer: the exact A* move rule (TileOk below); ex, ey == sx, sy tests the footprint alone.</summary>
        public bool StepOk(int sx, int sy, int ex, int ey, bool isRobot, bool noRocks) => TileOk(sx, sy, ex, ey, isRobot, Grid(isRobot, noRocks));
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
            // The body covers [x,x+w) by [y,y+h). The bounds check
            // above already keeps the last occupied pixel on the map.
            // Test exactly the old overlapping cells, in x then y order
            // so a blocked move reports the same first obstacle.
            int tex = (x + w - 1) >> 4, tey = (y + h - 1) >> 4;
            for (int i = x >> 4; i <= tex; ++i)
                for (int j = y >> 4; j <= tey; ++j)
                    if (!tc[i, j].passable)
                    {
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
            foreach (var p in new TileLine(stx, sty, etx, ety, w, h)) yield return p;
        }

        // Sight and barrier checks traverse both ways. Keep their walks independent
        // and preserve the original tie rule, omitting only the starting tile.
        internal struct TileLine
        {
            int nx, ny, fraction;
            readonly int etx, ety, dx, dy, stepX, stepY;
            public TileLine(int stx, int sty, int etx, int ety, int w, int h)
            {
                this = default;
                if (stx < 0 || sty < 0 || stx >= w || sty >= h || etx < 0 || ety < 0 || etx >= w || ety >= h) return;
                nx = stx; ny = sty; this.etx = etx; this.ety = ety;
                dx = etx - stx; dy = ety - sty;
                stepX = dx < 0 ? -1 : 1; stepY = dy < 0 ? -1 : 1;
                dx = Math.Abs(dx * 2); dy = Math.Abs(dy * 2);
                fraction = dy > dx ? dx * 2 - dy : dy * 2 - dx;
            }
            public TileLine GetEnumerator() => this;
            public (int x, int y) Current => (nx, ny);
            public bool MoveNext()
            {
                if (dy > dx)
                {
                    if (ny == ety) return false;
                    if (fraction >= 0) { nx += stepX; fraction -= dy; }
                    ny += stepY; fraction += dx;
                }
                else
                {
                    if (nx == etx) return false;
                    if (fraction >= 0) { ny += stepY; fraction -= dx; }
                    nx += stepX; fraction += dy;
                }
                return true;
            }
        }

                                                                                                                   
                                                                                                                          
                                                                                                                                      
        public int FindPath(int sx, int sy, int ex, int ey, bool isRobot, bool hasExplosives, out List<(int x, int y)> points) { int rp = ZRuleProf.Enter(ZRuleProf.Path); int r = FindPathCore(sx, sy, ex, ey, isRobot, hasExplosives, out points); ZRuleProf.Exit(rp); return r; }   // b109: rule tick timer per part, log only (Sim/ZRuleProf.cs)
        int FindPathCore(int sx, int sy, int ex, int ey, bool isRobot, bool hasExplosives, out List<(int x, int y)> points)
        {
            points = null;
            bool force = ForceSearch; ForceSearch = false;
            if (!force && DirectPathPossible(sx, sy, ex, ey, isRobot, hasExplosives)) return 0;
            if (!InSameRegion(sx, sy, ex, ey, isRobot)) return 0;
            if (++nextThreadId == 0) nextThreadId++;
            var tiles = isRobot ? (hasExplosives ? robotNoRocks : robot) : (hasExplosives ? VGN : VG); /* 1.5 DV192 / DV193 (kit sim_notes11) */
            AStarRuns++;                                                                   // DV44 path budget (ZCommit.cs): searches per tick
            points = AStar(sx, sy, ex, ey, isRobot, tiles);
            return nextThreadId;
        }

        /// <summary>zpath_finding.cpp:903-1019</summary>
        public bool DirectPathPossible(int sx, int sy, int ex, int ey, bool isRobot, bool hasExplosives)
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
            // Keep every original 4px step. A tile's distance to the
            // fixed segment and its passability are constant within
            // this call. Scan a new neighbourhood only when it changes.
            int priorX = int.MinValue, priorY = int.MinValue;
            while (distLeft > 0)
            {
                int ctx = (int)(x / 16), cty = (int)(y / 16);
                x += dx; y += dy; distLeft -= crawl;
                if (ctx == priorX && cty == priorY) continue;
                priorX = ctx; priorY = cty;
                for (int tx = ctx - bc; tx <= ctx + bc; tx++)
                    for (int ty = cty - bc; ty <= cty + bc; ty++)
                    {
                        if (tx < 0 || ty < 0 || tx >= W || ty >= H) continue;
                        if (tc[tx, ty].passable && !LavaLine(tx, ty) && (isRobot || !IceLine(tx, ty))) continue;   /* 1.6 DV213 (kit l10_ice): a heavy tank's crossing / a cracked slab is no straight line */   // 1.5 DV192 amended N12b (kit sim_notes11): for the Bizon a lava tile is no straight line: the A* weighs it
                        int cx = tx * 16 + 8, cy = ty * 16 + 8;
                        if (distCheck >= Math.Abs(A * cx + B * cy + C)) return false;
                    }
            }
            return true;
        }

        // ------------------------------------------------------------------ A* (zpath_finding_astar.cpp)
        struct P { public int x, y, px, py, g, h, f; }

        sealed class PArray
        {
            public P[] list = new P[1000]; public int size; public readonly int[] index; public readonly int width;
            /// <summary>1.3 item 25 (the open list only, ZWorld.PerfFastRules): a binary min-heap of list places keyed by (f, place), so the
            /// pop takes in O(log n) the very entry Zod's scan takes (the lowest f; among equal f the first in list order). Add and Zod's
            /// swap-remove keep it in step; the list, its order and the index (its stale entries included) are exactly as before.</summary>
            public bool Heaped;
            int[] heap = new int[1000], hpos = new int[1000]; int hsize;
            public PArray(int w, int h) { width = w; index = new int[w * h]; for (int i = 0; i < index.Length; i++) index[i] = -1; }
            public void Add(P p) { if (size >= list.Length) Array.Resize(ref list, list.Length + 1000); list[size] = p; index[p.y * width + p.x] = size; size++; if (Heaped) HeapInsert(size - 1); }
            public void Remove(int x, int y)
            {
                int i = index[y * width + x]; if (i == -1) return;
                if (Heaped) HeapDelete(hpos[i]);
                index[y * width + x] = -1; size--; list[i] = list[size]; index[list[i].y * width + list[i].x] = i;
                if (Heaped && i != size)
                {
                    // Same score, lower tie index. Update the surviving entry once.
                    int k = hpos[size];
                    heap[k] = i;
                    hpos[i] = k;
                    Up(k);
                }
            }
            /// <summary>The place of the entry Zod's lowest_f_cost scan returns (Heaped only, size > 0).</summary>
            public int MinPos => heap[0];
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            bool Less(int a, int b)
            {
                int fa = list[a].f, fb = list[b].f;
                return fa < fb || (fa == fb && a < b);
            }
            void HeapInsert(int pos)
            {
                if (hsize >= heap.Length) Array.Resize(ref heap, heap.Length * 2);
                if (pos >= hpos.Length) Array.Resize(ref hpos, Math.Max(hpos.Length * 2, pos + 1));
                heap[hsize] = pos; hpos[pos] = hsize; hsize++;
                Up(hsize - 1);
            }
            void HeapDelete(int k)
            {
                int last = heap[--hsize];
                if (k == hsize) return;
                heap[k] = last; hpos[last] = k;
                Down(k); Up(hpos[last]);
            }
            void Up(int k)
            {
                int p = heap[k];
                while (k > 0) { int pk = (k - 1) >> 1, q = heap[pk]; if (!Less(p, q)) break; heap[k] = q; hpos[q] = k; k = pk; }
                heap[k] = p; hpos[p] = k;
            }
            void Down(int k)
            {
                int p = heap[k];
                while (true)
                {
                    int c = 2 * k + 1; if (c >= hsize) break;
                    if (c + 1 < hsize && Less(heap[c + 1], heap[c])) c++;
                    int q = heap[c]; if (!Less(q, p)) break;
                    heap[k] = q; hpos[q] = k; k = c;
                }
                heap[k] = p; hpos[p] = k;
            }
            /// <summary>Back to an empty list with every index at -1, for the next search. An entry that left the open list is on the
            /// closed list (`moved`), so the two lists name every tile whose index was ever set (Remove leaves the index of the last
            /// entry it takes off set: Zod's swap-remove writes it back).</summary>
            public void Clear(PArray moved)
            {
                for (int i = 0; i < size; i++) index[list[i].y * width + list[i].x] = -1;
                if (moved != null) for (int i = 0; i < moved.size; i++) index[moved.list[i].y * width + moved.list[i].x] = -1;
                size = 0; hsize = 0;
            }
        }
        // A per-world cache of the last few A* polylines. Each entry owns its
        // point buffer. Unit path following may remove points from the list it gets.
        // Version covers map, blocker, bridge and ice edits. Explicit invalidation
        // covers additional vehicle, wreck, hover and water cost writes. Future
        // grid writers must advance Version or invalidate here before searching.
        const int RouteCount = 16;
        struct SavedRoute
        {
            public Info[,] grid;
            public int sx, sy, ex, ey;
            public bool robot;
            public long work;
            public List<(int, int)> points;
        }
        SavedRoute[] recentRoutes;
        int routesVersion, routeUsed, nextSlot;
        void ForgetRoutes() { routeUsed = nextSlot = 0; }

        bool ReuseRoute(int sx, int sy, int ex, int ey, bool man, Info[,] grid, List<(int, int)> into)
        {
            if (routesVersion != Version)
            {
                ForgetRoutes();
                routesVersion = Version;
            }
            for (int i = 0; i < routeUsed; i++)
            {
                ref SavedRoute r = ref recentRoutes[i];
                if (r.grid != grid || r.robot != man || r.sx != sx || r.sy != sy || r.ex != ex || r.ey != ey) continue;
                Work += r.work;
                into.AddRange(r.points);
                return true;
            }
            return false;
        }

        void RememberRoute(int sx, int sy, int ex, int ey, bool man, Info[,] grid, List<(int, int)> points, long work)
        {
            if (recentRoutes == null) recentRoutes = new SavedRoute[RouteCount];
            ref SavedRoute r = ref recentRoutes[nextSlot];
            if (routeUsed < RouteCount) routeUsed++;
            nextSlot = (nextSlot + 1) % RouteCount;
            r.grid = grid; r.robot = man; r.sx = sx; r.sy = sy; r.ex = ex; r.ey = ey; r.work = work;
            if (r.points == null) r.points = new List<(int, int)>(points.Count);
            else r.points.Clear();
            r.points.AddRange(points);
        }

        List<P> trace;
        PArray aOpen, aClosed;                                                          // the two lists of the search, kept between searches (cleared, not built anew)

        List<(int, int)> AStar(int startPx, int startPy, int endPx, int endPy, bool isRobot, Info[,] t)
        {
            int sx = startPx / 16, sy = startPy / 16, ex = endPx / 16, ey = endPy / 16;
            AmphEnds(ref sx, ref sy, ref ex, ref ey, isRobot, t);   // 1.5 DV192 amended N12b (kit sim_notes11): the Bizon's grid on a lava map: a closed end tile moves to an open one, the A* weighs the lava (Sim/ZBigTanks.Ground.cs)
            var result = new List<(int, int)>();
            if (!TileOk(sx, sy, sx, sy, isRobot, t) || !TileOk(ex, ey, ex, ey, isRobot, t)) { result.Add((endPx, endPy)); return result; }
            // Amphibious endpoints have already been resolved. Keep the exact
            // last click out of the cached portion, even when it shares a tile.
            long workAtStart = Work;
            if (ZWorld.PerfFastRules && ReuseRoute(sx, sy, ex, ey, isRobot, t, result))
            {
                result.Add((endPx, endPy));
                return result;
            }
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
                open.Remove(cp.x, cp.y); closed.Add(cp);
                AddOpen(cp, cp.x - 1, cp.y - 1, open, closed, ex, ey, isRobot, t); AddOpen(cp, cp.x - 1, cp.y, open, closed, ex, ey, isRobot, t);
                AddOpen(cp, cp.x - 1, cp.y + 1, open, closed, ex, ey, isRobot, t); AddOpen(cp, cp.x, cp.y - 1, open, closed, ex, ey, isRobot, t);
                AddOpen(cp, cp.x, cp.y + 1, open, closed, ex, ey, isRobot, t); AddOpen(cp, cp.x + 1, cp.y - 1, open, closed, ex, ey, isRobot, t);
                AddOpen(cp, cp.x + 1, cp.y, open, closed, ex, ey, isRobot, t); AddOpen(cp, cp.x + 1, cp.y + 1, open, closed, ex, ey, isRobot, t);
            }
            var path = trace ?? (trace = new List<P>(64));
            path.Clear();
            if (cp.x == ex && cp.y == ey)
                while (true)
                {
                    if (open.Heaped) path.Add(cp); else path.Insert(0, cp);       // 1.3 item 25: Add, then one Reverse below (the same list)
                    int i = closed.index[cp.py * W + cp.px];                            // (a tile is on the closed list once: its index is where Zod's walk of the list finds it)
                    if (i < 0) i = closed.size; else cp = closed.list[i];
                    Work += i + 1;                                                 // DV44 path budget (ZCommit.cs): counter only (what that walk cost)
                    if (i >= closed.size) { path.Clear(); break; }
                    if (cp.x == sx && cp.y == sy) break;
                }
            if (open.Heaped) path.Reverse();
            // remove redundant points (same direction in and out)
            // Write a single compacted prefix. For each comparison, use
            // the last RETAINED node, exactly as with the old RemoveAt loop.
            int kept = 0;
            for (int i = 0; i < path.Count; i++)
            {
                if (kept > 0 && i + 1 < path.Count && Dir(path[kept - 1], path[i]) == Dir(path[i], path[i + 1])) continue;
                path[kept++] = path[i];
            }
            if (kept < path.Count) path.RemoveRange(kept, path.Count - kept);
            foreach (var p in path) result.Add(isRobot ? (p.x * 16 + 8, p.y * 16 + 8) : (p.x * 16 + 16, p.y * 16 + 16));
            if (open.Heaped) RememberRoute(sx, sy, ex, ey, isRobot, t, result, Work - workAtStart);
            result.Add((endPx, endPy));
            return result;
        }

        static int Hf(int sx, int sy, int fx, int fy) => Math.Abs(sx - fx) + Math.Abs(sy - fy);
        static int Gf(in P c, int nx, int ny, Info[,] t) => c.x == nx || c.y == ny ? t[nx, ny].side : t[nx, ny].diag;

        void AddOpen(in P cp, int nx, int ny, PArray open, PArray closed, int ex, int ey, bool isRobot, Info[,] t)
        {
            // An already-open node is never rewritten. For closed nodes
            // the legacy rule can update slot 1 only when it improves g.
            // Avoid rechecking footprints and diagonal corners in all other cases.
            if ((uint)nx >= (uint)W || (uint)ny >= (uint)H || open.index[ny * W + nx] != -1) return;
            if (closed.index[ny * W + nx] != -1)
            {
                if (closed.size <= 1) return;
                ref P ip = ref closed.list[1];
                int g = Gf(cp, nx, ny, t) + cp.g;
                if (ip.g > g && TileOk(cp.x, cp.y, nx, ny, isRobot, t))
                { ip.g = g; ip.h = Hf(nx, ny, ex, ey); ip.f = ip.g + ip.h; ip.px = cp.x; ip.py = cp.y; }
                return;
            }
            if (!TileOk(cp.x, cp.y, nx, ny, isRobot, t)) return;
            var np = new P { x = nx, y = ny, g = Gf(cp, nx, ny, t) + cp.g, h = Hf(nx, ny, ex, ey), px = cp.x, py = cp.y };
            np.f = np.g + np.h;
            open.Add(np);
        }

        bool Pass(Info[,] t, int x, int y) => x >= 0 && y >= 0 && x < W && y < H && t[x, y].passable;

        bool TileOk(int sx, int sy, int ex, int ey, bool isRobot, Info[,] t)
        {
            if (isRobot)
            {
                if (ex < 0 || ey < 0 || ex >= W || ey >= H) return false;
                if (!t[ex, ey].passable) return false;
                if (ex == sx || ey == sy) return true;
                if (!Pass(t, sx + (ex - sx), sy)) return false;
                if (!Pass(t, sx, sy + (ey - sy))) return false;
                return true;
            }
            if (ex < 0 || ey < 0 || ex + 1 >= W || ey + 1 >= H) return false;
            if (!t[ex, ey].passable || !t[ex + 1, ey].passable || !t[ex, ey + 1].passable || !t[ex + 1, ey + 1].passable) return false;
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

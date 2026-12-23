                                                                                                                                          
// Level 10's SHUTTLE box ship (kit l10_start_shuttle) must not stand at a ford: the free-spot test of both sides also refuses a ship
// whose tiles come within L10ShuttleFordClearTiles of a ford slab or of a ford lane (the drive-in strip beyond each end of a crossing,
// L10ShuttleFordLaneTiles long, as wide as the crossing). Whole numbers only (tiles), from the rules' own slab map: deterministic.
                                                                                                                                         
// spot is water or at a ford), the tiles within L10ShuttleFortRingTiles of the player's own fort are searched and the ford-clear spot
// nearest the first turned spot is taken (ties: lower row, then lower column). If that fails too, the spot of the rule before this kit
// is used (the ship is never lost).
// The red spot (the intro's rest point, 10 tiles from the nearest slab) is not touched by the guard. Switch: L10ShuttleFordClear.
using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        public static bool L10ShuttleFordClear = true;
        /// <summary>Tiles kept free between the ship's tiles and any ford slab / ford lane tile.</summary>
        public const int L10ShuttleFordClearTiles = 5;
        /// <summary>The ship's half size in tiles round its middle tile (it covers 3 x 3 tiles).</summary>
        public const int L10ShuttleHalfTiles = 1;
        /// <summary>Length of a ford lane beyond each end of a crossing (tiles), along the crossing's long side.</summary>
        public const int L10ShuttleFordLaneTiles = 6;
        /// <summary>A crossing needs this many slab tiles to get lanes (the small broken bits of a crossing are covered by the slab distance).</summary>
        public const int L10ShuttleLaneMinTiles = 6;
        /// <summary>Round 2: the search round the player's own fort when no turned spot is clear of the fords (tiles, Chebyshev).</summary>
        public const int L10ShuttleFortRingTiles = 16;
        /// <summary>True only while level 10's box ship looks for its spot (read by StartShuttleSpotFree).</summary>
        bool L10FordGuard;
        bool[] l10FordZone;
        /// <summary>Checks: spots the guard refused in this world.</summary>
        public int L10FordRefused { get; private set; }

        void L10Make()
        {
            L10FordGuard = L10ShuttleFordClear && iceSlabs.Count > 0;
            if (L10FordGuard) L10BuildFordZone();
            L10MakeTurns();
            if (L10FortShuttle == null && L10FordGuard) L10FortRing();
            if (L10FortShuttle == null && L10FordGuard)
            {
                string w1 = L10ShuttleWhy; L10FordGuard = false;
                L10MakeTurns();
                L10ShuttleWhy += " (no spot clear of the fords: " + w1 + ")";
            }
            L10FordGuard = false;
        }

        /// <summary>Round 2: the ford-clear spot nearest the first turned spot, within L10ShuttleFortRingTiles of the player's own fort.</summary>
        void L10FortRing()
        {
            var red = FortMiddle(Team.Red); var mine = FortMiddle(l10Team);
            if (red.n == 0 || mine.n == 0) return;
            int rx = L10RedShuttleSpot[0], ry = L10RedShuttleSpot[1], rh = L10RedShuttleSpot[2];
            int px, py, ph;
            if (l10Team == Team.Red) { px = rx; py = ry; ph = rh; }
            else { px = mine.tx - (rx - red.tx); py = mine.ty - (ry - red.ty); ph = (rh + 180) % 360; }   // the first turn of l10_start_shuttle (180 deg)
            int R = L10ShuttleFortRingTiles, best = int.MaxValue, bx = 0, by = 0; double bh = 0;
            for (int ty = mine.ty - R; ty <= mine.ty + R; ty++)
                for (int tx = mine.tx - R; tx <= mine.tx + R; tx++)
                {
                    if (tx < ShuttleEdgeTiles || ty < ShuttleEdgeTiles || tx >= Map.width - ShuttleEdgeTiles || ty >= Map.height - ShuttleEdgeTiles) continue;
                    int d2 = (tx - px) * (tx - px) + (ty - py) * (ty - py);
                    if (d2 >= best) continue;
                    int x = tx * 16 + 8, y = ty * 16 + 8;
                    if (!ShuttleLandSpot(x, y, null, ph, out double h2, out _) || !StartShuttleSpotFree(x, y, h2, out _)) continue;
                    best = d2; bx = x; by = y; bh = h2;
                }
            if (best == int.MaxValue) return;
            var s = CreatePlayableShuttle(bx, by, l10Team, (float)ZObject.ShuttleNormDeg(bh));
            SideShuttlesMade++;
            L10FortShuttle = s; L10ShuttlesMade++; PlayableShuttle = s;
            L10ShuttleWhy = $"clear of the fords, the nearest spot to tile {px}, {py} within {R} tiles of the fort, tile {s.CenterX / 16}, {s.CenterY / 16}";
        }

        /// <summary>The ford zone: every slab tile and every lane tile (crossings of L10ShuttleLaneMinTiles or more: their tile box extended
        /// by L10ShuttleFordLaneTiles beyond both ends of its long side; a square box counts as running north-south).</summary>
        void L10BuildFordZone()
        {
            int w = Map.width, h = Map.height;
            var zone = new bool[w * h]; var seen = new bool[w * h]; var stack = new Stack<int>();
            for (int i = 0; i < w * h; i++)
            {
                if (seen[i] || IceSlabIndex(i % w, i / w) < 0) continue;
                int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue, n = 0;
                seen[i] = true; stack.Push(i);
                while (stack.Count > 0)
                {
                    int t = stack.Pop(), tx = t % w, ty = t / w; n++; zone[t] = true;
                    x0 = Math.Min(x0, tx); x1 = Math.Max(x1, tx); y0 = Math.Min(y0, ty); y1 = Math.Max(y1, ty);
                    for (int d = 0; d < 4; d++)
                    {
                        int qx = tx + (d == 0 ? 1 : d == 1 ? -1 : 0), qy = ty + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        if (qx < 0 || qy < 0 || qx >= w || qy >= h) continue;
                        int q = qy * w + qx;
                        if (!seen[q] && IceSlabIndex(qx, qy) >= 0) { seen[q] = true; stack.Push(q); }
                    }
                }
                if (n < L10ShuttleLaneMinTiles) continue;
                bool alongX = x1 - x0 > y1 - y0; int L = L10ShuttleFordLaneTiles;
                int bx0 = alongX ? x0 - L : x0, bx1 = alongX ? x1 + L : x1, by0 = alongX ? y0 : y0 - L, by1 = alongX ? y1 : y1 + L;
                for (int y = Math.Max(0, by0); y <= Math.Min(h - 1, by1); y++)
                    for (int x = Math.Max(0, bx0); x <= Math.Min(w - 1, bx1); x++) zone[y * w + x] = true;
            }
            l10FordZone = zone;
        }

        /// <summary>A ship with its middle at (cx, cy) px has a tile within L10ShuttleFordClearTiles of the ford zone.</summary>
        bool L10NearFord(int cx, int cy)
        {
            if (l10FordZone == null) return false;
            int w = Map.width, h = Map.height, tx = cx / 16, ty = cy / 16, r = L10ShuttleFordClearTiles + L10ShuttleHalfTiles;
            for (int y = Math.Max(0, ty - r); y <= Math.Min(h - 1, ty + r); y++)
                for (int x = Math.Max(0, tx - r); x <= Math.Min(w - 1, tx + r); x++)
                    if (l10FordZone[y * w + x]) { L10FordRefused++; return true; }
            return false;
        }
    }
}

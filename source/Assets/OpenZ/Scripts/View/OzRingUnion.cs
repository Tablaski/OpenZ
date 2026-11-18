// OpenZ (GPL-3.0) - version 1.6, kit ui16_grouped_range: the outline of a group's range rings (OPTIONS > GAME > GROUPED RANGE).
using System;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit ui16_grouped_range: the outline of a set of circles on the ground (the range rings of a selection): for every circle the arcs
    /// that lie OUTSIDE all other circles of the same key, found analytically. A circle that lies inside another one of its key is hidden whole
    /// (two equal circles: the lower index stays); a circle the others cover all round is hidden too; a circle no other one touches is whole.
    /// A dot at angle a (rad, x = cos a, z = sin a, the ring's own convention) on circle i is drawn when Visible(i, a).
    /// Cost: a uniform grid (cell = the largest diameter) so only circles that can touch are compared; per circle the blocking arcs are
    /// one acos + one atan2 each; a 64-bin coverage mask stops a circle as soon as it is covered all round. Worst case (all circles of one key
    /// overlapping in one spot): n * (n - 1) pair tests and as many acos / atan2, plus a sort of up to 2 (n - 1) intervals per circle.
    /// Plain C#, no Unity types (a console test compiles this very file); grows its arrays when the circle count grows, never allocates
    /// otherwise. View only: reads positions and radii it is given, writes nothing anywhere else.
    /// </summary>
    public sealed class OzRingUnion
    {
        public const byte Whole = 0, Part = 1, Hidden = 2;
        const double TwoPi = 2.0 * Math.PI;
        const int MaxGrid = 64;

        /// <summary>Containment tolerance (m): a circle within this of lying inside another one counts as inside.</summary>
        public float Eps = 0.01f;

        // ---- input (Set) and output (Solve)
        public int Count { get; private set; }
        float[] x = new float[0], z = new float[0], r = new float[0];
        int[] key = new int[0];
        byte[] state = new byte[0], inner = new byte[0];                    // inner: lies inside another circle of its key (pass 1)
        int[] arcFirst = new int[0], arcCount = new int[0];
        double[] arcs = new double[0];                                     // visible arcs, pairs (start, end), 0 <= start < end <= 2 PI, sorted
        int arcLen;

        // ---- scratch
        double[] bs = new double[0], be = new double[0];                   // blocked intervals of the circle being solved
        int[] cellStart = new int[0], cellItems = new int[0], cellOf = new int[0];
        int gw, gh; float gx0, gz0, cell;

        /// <summary>Counters of the last Solve (for the measurements): circle pairs compared, pairs that cut arcs (acos + atan2).</summary>
        public int PairTests, ArcPairs;

        /// <summary>Starts a set of n circles (then Set each, then Solve).</summary>
        public void Begin(int n)
        {
            if (x.Length < n)
            {
                int c = Math.Max(16, NextPow2(n));
                x = new float[c]; z = new float[c]; r = new float[c]; key = new int[c]; state = new byte[c]; inner = new byte[c];
                arcFirst = new int[c]; arcCount = new int[c]; cellOf = new int[c]; cellItems = new int[c];
                bs = new double[2 * c + 2]; be = new double[2 * c + 2];
            }
            Count = n;
        }

        public void Set(int i, float cx, float cz, float radius, int k) { x[i] = cx; z[i] = cz; r[i] = radius; key[i] = k; }
        public float X(int i) => x[i];
        public float Z(int i) => z[i];
        public float R(int i) => r[i];
        public int Key(int i) => key[i];
        public byte State(int i) => state[i];
        public int ArcCount(int i) => state[i] == Part ? arcCount[i] : 0;
        public void Arc(int i, int k, out double start, out double end) { int a = 2 * (arcFirst[i] + k); start = arcs[a]; end = arcs[a + 1]; }

        /// <summary>The dot at angle ang (rad, any value) on circle i lies outside every other circle of its key.</summary>
        public bool Visible(int i, double ang)
        {
            if ((uint)i >= (uint)Count) return true;
            byte s = state[i];
            if (s == Whole) return true;
            if (s == Hidden) return false;
            double a = ang % TwoPi; if (a < 0) a += TwoPi;
            int f = arcFirst[i], n = arcCount[i];
            if (n <= 8)
            {
                for (int k = 0; k < n; k++) { int q = 2 * (f + k); if (a < arcs[q]) return false; if (a <= arcs[q + 1]) return true; }
                return false;
            }
            int lo = 0, hi = n - 1;                                         // the last arc starting at or before a
            if (a < arcs[2 * f]) return false;
            while (lo < hi) { int m = (lo + hi + 1) >> 1; if (arcs[2 * (f + m)] <= a) lo = m; else hi = m - 1; }
            return a <= arcs[2 * (f + lo) + 1];
        }

        // ------------------------------------------------------------------ solve
        public void Solve()
        {
            int n = Count; arcLen = 0; PairTests = 0; ArcPairs = 0;
            if (n == 0) return;
            Grid(n);
            // 1) circles inside another circle of their key: hidden whole (they add nothing to the outline)
            for (int i = 0; i < n; i++)
            {
                inner[i] = Inside(i) ? (byte)1 : (byte)0;
                state[i] = inner[i] != 0 ? Hidden : Whole;
            }
            // 2) the rest: the arcs the other circles cut away (every circle not inside another one cuts, also one covered all round:
            //    its middle may still be open)
            for (int i = 0; i < n; i++) if (state[i] != Hidden) Cut(i);
        }

        bool Inside(int i)
        {
            float xi = x[i], zi = z[i], ri = r[i]; int ki = key[i];
            int c = cellOf[i], cx = c % gw, cz = c / gw;
            for (int dz = -1; dz <= 1; dz++)
            {
                int zz = cz + dz; if (zz < 0 || zz >= gh) continue;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int xx = cx + dx; if (xx < 0 || xx >= gw) continue;
                    int cc = zz * gw + xx;
                    for (int t = cellStart[cc], e = cellStart[cc + 1]; t < e; t++)
                    {
                        int j = cellItems[t]; if (j == i || key[j] != ki) continue;
                        PairTests++;
                        float rj = r[j];
                        if (rj + Eps < ri) continue;                                         // smaller: cannot hold i
                        float ddx = x[j] - xi, ddz = z[j] - zi, room = rj + Eps - ri;           // room >= 0 here
                        float dd = ddx * ddx + ddz * ddz;
                        if (dd > room * room) continue;                                      // not inside j (d + ri > rj + Eps)
                        float back = ri + Eps - rj;
                        if (back >= 0f && dd <= back * back) { if (j < i) return true; continue; }   // the same circle (both inside each other): the lower index stays
                        return true;
                    }
                }
            }
            return false;
        }

        void Cut(int i)
        {
            float xi = x[i], zi = z[i], ri = r[i]; int ki = key[i];
            int c = cellOf[i], cx = c % gw, cz = c / gw;
            int k = 0; ulong mask = 0UL; const double Bin = TwoPi / 64.0;
            for (int dz = -1; dz <= 1; dz++)
            {
                int zz = cz + dz; if (zz < 0 || zz >= gh) continue;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int xx = cx + dx; if (xx < 0 || xx >= gw) continue;
                    int cc = zz * gw + xx;
                    for (int t = cellStart[cc], e = cellStart[cc + 1]; t < e; t++)
                    {
                        int j = cellItems[t]; if (j == i || key[j] != ki || inner[j] != 0) continue;   // a circle inside another one cuts nothing that one does not cut
                        PairTests++;
                        double ddx = x[j] - xi, ddz = z[j] - zi, rj = r[j];
                        double dd = ddx * ddx + ddz * ddz, sum = ri + rj;
                        if (dd >= sum * sum) continue;                                        // apart or touching
                        double d = Math.Sqrt(dd); if (d < 1e-6) continue;
                        double cosA = (dd + (double)ri * ri - rj * rj) / (2.0 * d * ri);
                        if (cosA >= 1.0) continue;                                            // touches from outside / inside
                        if (cosA <= -1.0) { state[i] = Hidden; return; }                       // (pass 1 missed it within Eps) all of i inside j
                        ArcPairs++;
                        double half = Math.Acos(cosA), mid = Math.Atan2(ddz, ddx);
                        double s = mid - half; s %= TwoPi; if (s < 0) s += TwoPi;
                        double en = s + 2.0 * half;
                        if (en > TwoPi) { Add(ref k, s, TwoPi, ref mask, Bin); Add(ref k, 0.0, en - TwoPi, ref mask, Bin); }
                        else Add(ref k, s, en, ref mask, Bin);
                        if (mask == ulong.MaxValue) { state[i] = Hidden; return; }             // covered all round
                    }
                }
            }
            if (k == 0) { state[i] = Whole; return; }
            Sort(0, k - 1);
            // merge the blocked intervals and keep the gaps between them (the visible arcs)
            int first = arcLen, cnt = 0;
            double cur = 0.0;                                                                 // the visible part starts here
            for (int q = 0; q < k; q++)
            {
                if (bs[q] > cur) { PushArc(cur, bs[q]); cnt++; }
                if (be[q] > cur) cur = be[q];
            }
            if (cur < TwoPi) { PushArc(cur, TwoPi); cnt++; }
            if (cnt == 0) { state[i] = Hidden; return; }
            state[i] = Part; arcFirst[i] = first; arcCount[i] = cnt;
        }

        void Add(ref int k, double s, double e, ref ulong mask, double bin)
        {
            if (k >= bs.Length) { Array.Resize(ref bs, bs.Length * 2); Array.Resize(ref be, be.Length * 2); }   // never in practice: sized 2 (n + 1)
            bs[k] = s; be[k] = e; k++;
            int b0 = (int)Math.Ceiling(s / bin), b1 = (int)Math.Floor(e / bin) - 1;          // bins wholly inside [s, e]
            if (b1 > 63) b1 = 63;
            for (int b = b0; b <= b1; b++) mask |= 1UL << b;
        }

        void PushArc(double s, double e)
        {
            if (2 * arcLen + 2 > arcs.Length) Array.Resize(ref arcs, Math.Max(64, arcs.Length * 2));
            arcs[2 * arcLen] = s; arcs[2 * arcLen + 1] = e; arcLen++;
        }

        // quicksort of the blocked intervals by start (no allocation; insertion sort below 12)
        void Sort(int lo, int hi)
        {
            while (hi - lo > 11)
            {
                double p = bs[(lo + hi) >> 1]; int a = lo, b = hi;
                while (a <= b)
                {
                    while (bs[a] < p) a++;
                    while (bs[b] > p) b--;
                    if (a <= b) { double t = bs[a]; bs[a] = bs[b]; bs[b] = t; t = be[a]; be[a] = be[b]; be[b] = t; a++; b--; }
                }
                if (b - lo < hi - a) { Sort(lo, b); lo = a; } else { Sort(a, hi); hi = b; }
            }
            for (int q = lo + 1; q <= hi; q++)
            {
                double s = bs[q], e = be[q]; int w = q - 1;
                while (w >= lo && bs[w] > s) { bs[w + 1] = bs[w]; be[w + 1] = be[w]; w--; }
                bs[w + 1] = s; be[w + 1] = e;
            }
        }

        // uniform grid, cell = the largest diameter (+ Eps): circles that touch or hold each other lie in neighbouring cells
        void Grid(int n)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue, rm = 0f;
            for (int i = 0; i < n; i++)
            {
                if (x[i] < x0) x0 = x[i]; if (x[i] > x1) x1 = x[i];
                if (z[i] < z0) z0 = z[i]; if (z[i] > z1) z1 = z[i];
                if (r[i] > rm) rm = r[i];
            }
            cell = Math.Max(2f * rm + Eps, 0.01f);
            cell = Math.Max(cell, Math.Max(x1 - x0, z1 - z0) / (MaxGrid - 1));               // never more than 64 x 64 cells (bigger cells stay correct)
            gx0 = x0; gz0 = z0;
            gw = Math.Min(MaxGrid, (int)((x1 - x0) / cell) + 1); gh = Math.Min(MaxGrid, (int)((z1 - z0) / cell) + 1);
            int cells = gw * gh;
            if (cellStart.Length < cells + 1) cellStart = new int[MaxGrid * MaxGrid + 1];
            Array.Clear(cellStart, 0, cells + 1);
            for (int i = 0; i < n; i++)
            {
                int cx = Math.Min(gw - 1, (int)((x[i] - gx0) / cell)), cz = Math.Min(gh - 1, (int)((z[i] - gz0) / cell));
                int c = cz * gw + cx; cellOf[i] = c; cellStart[c + 1]++;
            }
            for (int c = 0; c < cells; c++) cellStart[c + 1] += cellStart[c];
            // counting sort into cellItems (cellStart[c] advanced while filling, then shifted back)
            for (int i = 0; i < n; i++) { int c = cellOf[i]; cellItems[cellStart[c]++] = i; }
            for (int c = cells; c > 0; c--) cellStart[c] = cellStart[c - 1];
            cellStart[0] = 0;
        }

        static int NextPow2(int v) { int p = 1; while (p < v) p <<= 1; return p; }
    }
}

using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>OpenZ 1.6 kit perf16_viewloops: SolveSeparation's pair loop (UnitView.cs) tests every pair of live views (n squared).
    /// Here the live views are put into square cells wider than the largest touch distance (2 x the largest radius + 0.12 m), so a pair
    /// that can touch always lies in the same or a neighbouring cell. For view i the candidates j &gt; i of its 3 x 3 cells are sorted by
    /// index and run through the SAME pair body as the old loop, followed by the same lamp-post and clearance pushes: every sepCorr is
    /// summed in exactly the old order, so the floats are bit-identical. Pairs left out are only pairs the old loop skipped at its
    /// distance test. A non-finite or huge position falls back to the old loop for that frame. Switch OzViewLoops.SepGrid (from
    /// OzViewLoops.SepGridMin live views).</summary>
    public partial class UnitView
    {
        // Obstacles are registered in a stable order. Lamps, fuel banners and
        // destructible scenery invalidate that order on every insert or removal.
        // Query a single bucket in both separation solvers. Never use visibility
        // to decide whether a soldier can pass an obstacle.
        public sealed class FixtureDiscs : System.Collections.ObjectModel.Collection<Vector3>
        {
            readonly List<Vector3> all;
            readonly Dictionary<long, List<Vector3>> cells = new Dictionary<long, List<Vector3>>();
            readonly List<List<Vector3>> pool = new List<List<Vector3>>();
            long built = -1;
            bool indexed;
            public long Revision { get; private set; }

            internal FixtureDiscs() : base(new List<Vector3>()) => all = (List<Vector3>)Items;
            protected override void InsertItem(int i, Vector3 v) { base.InsertItem(i,v); Revision++; }
            protected override void SetItem(int i, Vector3 v) { base.SetItem(i,v); Revision++; }
            protected override void RemoveItem(int i) { base.RemoveItem(i); Revision++; }
            protected override void ClearItems() { base.ClearItems(); Revision++; }

            const float BodyPad = 2f;
            static int Cell(float p) => Mathf.FloorToInt(p * .125f);
            void Index()
            {
                built = Revision;
                indexed = false;
                cells.Clear();
                int used = 0;
                for (int k = 0; k < all.Count; k++)
                {
                    var p = all[k];
                    if (p.z <= 0f) continue;
                    if (!(p.z < 24f && Mathf.Abs(p.x) < 1e5f && Mathf.Abs(p.y) < 1e5f)) return;
                    float r = p.z + BodyPad + .125f;
                    int x1 = Cell(p.x + r), y1 = Cell(p.y + r);
                    for (int x = Cell(p.x - r); x <= x1; x++)
                    for (int y = Cell(p.y - r); y <= y1; y++)
                    {
                        long key = OzCellKey(x,y);
                        if (!cells.TryGetValue(key, out var list))
                        {
                            if (used == pool.Count) pool.Add(new List<Vector3>(4));
                            list = pool[used++];
                            list.Clear();
                            cells.Add(key,list);
                        }
                        list.Add(p);
                    }
                }
                indexed = true;
            }

            internal void Push(UnitView a, Vector3 pa)
            {
                var candidates = all;
                if (all.Count > 10 && a.radius >= 0f && a.radius * .7f <= BodyPad &&
                    Mathf.Abs(pa.x) < 1e5f && Mathf.Abs(pa.z) < 1e5f)
                {
                    if (built != Revision) Index();
                    if (indexed && !cells.TryGetValue(OzCellKey(Cell(pa.x),Cell(pa.z)),out candidates)) return;
                }
                for (int k = 0; k < candidates.Count; k++)
                {
                    var o = candidates[k]; if (o.z <= 0f) continue;
                    float dx = pa.x - o.x, dz = pa.z - o.y, rr = o.z + a.radius * 0.7f;
                    float sq = dx * dx + dz * dz; if (sq >= rr * rr) continue;
                    float dist = Mathf.Sqrt(sq); var dir = dist > 1e-4f ? new Vector3(dx / dist, 0, dz / dist) : Vector3.right;
                    a.sepCorr += dir * (rr - dist); a.sepTouch = true;
                }
            }
        }

        static readonly Dictionary<long, List<int>> ozCells = new Dictionary<long, List<int>>();
        static readonly List<List<int>> ozCellPool = new List<List<int>>();
        static readonly List<int> ozNear = new List<int>(32);
                                                                               
                                                                              
                                                                              
                                                                              
                                                                                 
        const int BandCount = 128, BandMask = BandCount - 1;
        static uint[] bandX = new uint[BandCount * 8], bandZ = new uint[BandCount * 8];
        static readonly byte[] lowBitIndex = {
            0,1,28,2,29,14,24,3,30,22,20,15,25,17,4,8,
            31,27,13,23,21,19,16,7,26,12,18,6,11,5,10,9
        };

        // Choose the next set bit with the 32-bit de Bruijn lookup. The low
        // word first and its lowest bit first preserve the exact j>i sum order.
        static void BandNeighbours(int i, int words)
        {
            int ax = ozCx[i], az = ozCz[i], first = i >> 5;
            uint mask = 0xfffffffeu << (i & 31);
            for (int w = first; w < words; ++w)
            {
                uint hits = bandX[ax+w] & bandZ[az+w] & mask;
                mask = uint.MaxValue;
                while (hits != 0)
                {
                    uint bit = hits & unchecked(0u - hits);
                    int offset = lowBitIndex[unchecked(bit * 0x077cb531u) >> 27];
                    ozNear.Add((w << 5) + offset);
                    hits &= hits - 1;
                }
            }
        }
        static int[] ozCx = new int[256], ozCz = new int[256];

        static long OzCellKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        /// <summary>false = nothing done (the caller runs the old loop).</summary>
        static bool OzSepGridSolve()
        {
            int n = Live.Count;
            float maxR = 0f;
            for (int q = 0; q < n; q++)
            {
                if (!sepOn[q]) continue;
                var v = Live[q]; var p = v.basePos + v.sepOffset;
                if (!(Mathf.Abs(p.x) < 1e6f) || !(Mathf.Abs(p.z) < 1e6f) || !(v.radius >= 0f && v.radius < 1e4f)) return false;
                if (v.radius > maxR) maxR = v.radius;
            }
            float cell = 2f * maxR + 0.5f; if (cell < 1f) cell = 1f;
            float inv = 1f / cell;
            if (ozCx.Length < n) { ozCx = new int[Mathf.NextPowerOfTwo(n + 1)]; ozCz = new int[ozCx.Length]; }
            // Keep the sparse dictionary for exceptionally large custom armies.
            int words = n <= 2048 ? (n + 31) >> 5 : 0;
            int firstBand = -1;
            bool oneBand = true;
            if (words > 0)
            {
                int count = BandCount * words;
                if (bandX.Length < count)
                {
                    int capacity = Mathf.NextPowerOfTwo(count);
                    bandX = new uint[capacity]; bandZ = new uint[capacity];
                }
                else
                {
                    System.Array.Clear(bandX, 0, count);
                    System.Array.Clear(bandZ, 0, count);
                }
            }
            else ozCells.Clear();
            int used = 0;
            for (int q = 0; q < n; q++)
            {
                if (!sepOn[q]) continue;
                var v = Live[q]; var p = v.basePos + v.sepOffset;
                int cx = Mathf.FloorToInt(p.x * inv), cz = Mathf.FloorToInt(p.z * inv);
                if (words > 0)
                {
                    if (oneBand)
                    {
                        int band = (cx & BandMask) + (cz & BandMask) * BandCount;
                        if (firstBand == -1) firstBand = band;
                        else oneBand = firstBand == band;
                    }
                    ozCx[q] = (cx & BandMask) * words;
                    ozCz[q] = (cz & BandMask) * words;
                    int w = q >> 5;
                    uint bit = 1u << (q & 31);
                    for (int d = -1; d <= 1; ++d)
                    {
                        bandX[((cx + d) & BandMask) * words + w] |= bit;
                        bandZ[((cz + d) & BandMask) * words + w] |= bit;
                    }
                    continue;
                }
                ozCx[q] = cx; ozCz[q] = cz;
                long key = OzCellKey(cx, cz);
                if (!ozCells.TryGetValue(key, out var l))
                {
                    if (used < ozCellPool.Count) { l = ozCellPool[used]; l.Clear(); } else { l = new List<int>(8); ozCellPool.Add(l); }
                    used++; ozCells[key] = l;
                }
                l.Add(q);
            }
            // Stacked views in one cell cannot skip any pairs. Defer to the
            // direct loop before writing a single touch or correction.
            if (oneBand && firstBand >= 0) return false;
            for (int i = 0; i < n; i++)
            {
                var a = Live[i]; if (!sepOn[i]) continue;
                var pa = a.basePos + a.sepOffset;
                ozNear.Clear();
                if (words > 0) BandNeighbours(i, words);
                else
                {
                    int ax = ozCx[i], az = ozCz[i];
                    for (int ox = -1; ox <= 1; ox++)
                        for (int oz = -1; oz <= 1; oz++)
                            if (ozCells.TryGetValue(OzCellKey(ax + ox, az + oz), out var l))
                                for (int t = 0; t < l.Count; t++) if (l[t] > i) ozNear.Add(l[t]);
                    ozNear.Sort();
                }
                for (int t = 0; t < ozNear.Count; t++)
                {   // the old pair body (UnitView.cs SolveSeparation), unchanged
                    int j = ozNear[t];
                    var b = Live[j]; if (!sepOn[j]) continue;
                    float r = a.radius + b.radius;
                    var d = pa - (b.basePos + b.sepOffset); d.y = 0;
                    float sq = d.sqrMagnitude, rt = r + 0.12f; if (sq >= rt * rt) continue;
                    if (SimLetsThrough(a.Obj, b.Obj) || AirPair(a.Obj, b.Obj) || CrushPair(a.Obj, b.Obj)) continue;
                    a.sepTouch = b.sepTouch = true;
                    if (sq >= r * r) continue;
                    float wa = PairWeight(a, b), wb = PairWeight(b, a); if (wa + wb <= 0f) continue;
                    float dist = Mathf.Sqrt(sq);
                    var dir = dist > 1e-4f ? d / dist : Quaternion.Euler(0, (a.Obj.Id * 137 + b.Obj.Id * 71) % 360, 0) * Vector3.forward;
                    float need = r - dist;
                    a.sepCorr += dir * need * wa / (wa + wb);
                    b.sepCorr -= dir * need * wb / (wa + wb);
                }
                if (a.Obj.Kind == ZKind.Robot && a.weight > 0f)
                    Obstacles.Push(a, pa);
                if (a.weight > 0f && a.Obj.Kind != ZKind.Cannon && !a.Obj.PathInBuildingStage && !a.ExitInside() && a.game != null && a.game.World != null)
                {   // the old clearance push, unchanged
                    var cl = a.game.World.Clearance;
                    if (cl != null && cl.Enabled && cl.PushOut(pa.x * 8.0, -pa.z * 8.0, a.Obj.Kind == ZKind.Robot ? System.Math.Max(a.IsTough ? 6.0 : 5.0, a.clearPx) : 14.0, a.Obj.PathSoftPass, out double cox, out double coy))
                    { a.sepCorr += new Vector3((float)(cox / 8.0), 0f, (float)(-coy / 8.0)); a.sepTouch = true; }
                }
            }
            OzViewLoops.SepGridFrames++;
            return true;
        }
    }
}

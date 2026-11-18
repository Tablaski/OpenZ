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
        static readonly Dictionary<long, List<int>> ozCells = new Dictionary<long, List<int>>();
        static readonly List<List<int>> ozCellPool = new List<List<int>>();
        static readonly List<int> ozNear = new List<int>();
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
            ozCells.Clear();
            int used = 0;
            for (int q = 0; q < n; q++)
            {
                if (!sepOn[q]) continue;
                var v = Live[q]; var p = v.basePos + v.sepOffset;
                int cx = Mathf.FloorToInt(p.x * inv), cz = Mathf.FloorToInt(p.z * inv);
                ozCx[q] = cx; ozCz[q] = cz;
                long key = OzCellKey(cx, cz);
                if (!ozCells.TryGetValue(key, out var l))
                {
                    if (used < ozCellPool.Count) { l = ozCellPool[used]; l.Clear(); } else { l = new List<int>(8); ozCellPool.Add(l); }
                    used++; ozCells[key] = l;
                }
                l.Add(q);
            }
            for (int i = 0; i < n; i++)
            {
                var a = Live[i]; if (!sepOn[i]) continue;
                var pa = a.basePos + a.sepOffset;
                ozNear.Clear();
                int ax = ozCx[i], az = ozCz[i];
                for (int ox = -1; ox <= 1; ox++)
                    for (int oz = -1; oz <= 1; oz++)
                        if (ozCells.TryGetValue(OzCellKey(ax + ox, az + oz), out var l))
                            for (int t = 0; t < l.Count; t++) if (l[t] > i) ozNear.Add(l[t]);
                ozNear.Sort();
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
                    for (int k = 0; k < Obstacles.Count; k++)
                    {   // the old lamp-post push, unchanged
                        var o = Obstacles[k]; if (o.z <= 0f) continue;
                        float dx = pa.x - o.x, dz = pa.z - o.y, rr = o.z + a.radius * 0.7f;
                        float sq = dx * dx + dz * dz; if (sq >= rr * rr) continue;
                        float dist = Mathf.Sqrt(sq); var dir = dist > 1e-4f ? new Vector3(dx / dist, 0, dz / dist) : Vector3.right;
                        a.sepCorr += dir * (rr - dist); a.sepTouch = true;
                    }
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

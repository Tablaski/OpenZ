                                                                                                                                      
                                                                                                                                
                                             
                                                                                                                                 
                                                                                                                                  
                                                                                                                                
                                                             
                                                                                                                                    
                                                                      
using System;

namespace OpenZ.Sim
{
    public sealed partial class ZPathing
    {
        byte[] gcZm, gcRouteZm; double gcNow, gcRouteNow; int gcComp; ZObject gcUnit;
        Func<int, bool> gcInner, gcActive, gcSqueeze, gcStaticInner, gcPassTile, gcCompIs, gcRouteZone;

        // was: k => (zm[k] & ZInner) != 0
        Func<int, bool> HitInner(byte[] zm) { gcZm = zm; return gcInner ??= k => (gcZm[k] & ZInner) != 0; }
        // was: k => nComp[k] >= 0 && nActive[nComp[k]] >= now
        Func<int, bool> HitActive(double now) { gcNow = now; return gcActive ??= k => nComp[k] >= 0 && nActive[nComp[k]] >= gcNow; }
        // was: k => nComp[k] >= 0 && nSqueeze[nComp[k]]
        Func<int, bool> HitSqueeze() => gcSqueeze ??= k => nComp[k] >= 0 && nSqueeze[nComp[k]];
        // was: k => (zR[k] & ZInner) != 0
        Func<int, bool> HitStaticInner() => gcStaticInner ??= k => (zR[k] & ZInner) != 0;
        // was: k => PassTileFor(u, k)
        Func<int, bool> HitPassTile(ZObject u) { gcUnit = u; return gcPassTile ??= k => PassTileFor(gcUnit, k); }
        // was: k => nComp[k] == c
        Func<int, bool> HitComp(int c) { gcComp = c; return gcCompIs ??= k => nComp[k] == gcComp; }
        // was: t => (zm[t] & ZInner) != 0 || (nComp[t] >= 0 && nActive[nComp[t]] >= now)
        Func<int, bool> HitRouteZone(byte[] zm, double now)
        {
            gcRouteZm = zm; gcRouteNow = now;
            return gcRouteZone ??= t => (gcRouteZm[t] & ZInner) != 0 || (nComp[t] >= 0 && nActive[nComp[t]] >= gcRouteNow);
        }

        /// <summary>One edge of SegmentHits' Liang-Barsky clip, p and q as the old arrays held them. False: the segment misses.</summary>
        static bool ClipEdge(double p, double q, ref double t0, ref double t1)
        {
            if (Math.Abs(p) < 1e-12) return !(q < 0);
            double t = q / p;
            if (p < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
            return true;
        }
    }
}

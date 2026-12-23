using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                    
                                                                                                                                    
                                                                                                                                         
                                                                                                                                     
                            
                                                                                                                                       
                                                                                                                                             
                                                                                                                                           
                                                      
                                                                                                                                           
                                                                                                                                          
                            
                                                                                                                                      
                                                                                                                                          
                                                                                                                                             
                                 
               
                                                                                                                                       
                                                                                                                    
                  
    public sealed partial class ZWorld
    {
                                                                                                                                        
                                                                                            
        public static bool PerfFastRules = true;

        /// <summary>Log only (View/OzPerfLine.cs -oz-simprint): called after every rule tick when set. Reads the world, writes nothing.</summary>
        public static Action<ZWorld> AfterTickHook;

        // ------------------------------------------------------------------ the units of Objects, in object order
        int objAdds, objRemoves;                                                         // CreateObject / DeleteObject (ZWorld.cs)
        readonly List<ZObject> unitObjs = new List<ZObject>();
        int unitObjsCount = -1, unitObjsAdds = -1, unitObjsRemoves = -1;

        /// <summary>Every robot, vehicle and cannon of Objects (dead ones too, exactly the objects a loop over Objects that skips
        /// non-units would look at), in object order. Rebuilt when Objects changed since the last call: an object made or deleted, or a
        /// check that edited Objects itself (its count differs). Kind never changes after CreateObject. Never make or delete an object
        /// while looping over it (a loop over Objects could not either: its foreach would throw).</summary>
        internal List<ZObject> UnitObjects
        {
            get
            {
                if (unitObjsCount != Objects.Count || unitObjsAdds != objAdds || unitObjsRemoves != objRemoves)
                {
                    unitObjs.Clear();
                    foreach (var o in Objects) if (o.IsUnit) unitObjs.Add(o);
                    unitObjsCount = Objects.Count; unitObjsAdds = objAdds; unitObjsRemoves = objRemoves;
                }
                return unitObjs;
            }
        }

        // ------------------------------------------------------------------ DV65 run-over pass: the robots of Objects[0..n)
        readonly List<ZObject> roRobots = new List<ZObject>();
        readonly List<int> roVehicleIndices = new List<int>();
        int roRemoves, roAdds, roCount = -1;

        /// <summary>RunOverTick (ZWorld.RunOver.cs), its first line: the robots among the first n objects, in object order.</summary>
        void ListRunOverRobots(int n)
        {
                                                                             
                                                                               
            if (n == roCount && objAdds == roAdds && objRemoves == roRemoves) return;
            roRobots.Clear();
            roVehicleIndices.Clear();
            for (int j = 0; j < n && j < Objects.Count; j++)
            {
                var o = Objects[j];
                if (o.Kind == ZKind.Robot) roRobots.Add(o);
                else if (o.Kind == ZKind.Vehicle) roVehicleIndices.Add(j);
            }
            roCount = n; roAdds = objAdds; roRemoves = objRemoves;
        }

        // Mammoth and Bizon only ever ram vehicles and field guns. Both ram
        // passes check this field before doing work. Run the original loops
        // when there is a candidate, including all side effects in order.
        bool HasRammedUnit()
        {
            var set = UnitObjects;
            for (int i = 0; i < set.Count; ++i)
                if (set[i].RamDoomBy >= 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ DV28 approach walk: parked units stamped once per walk
        /// <summary>Approach walks run (DV28 NearestInRangeSpot) and the tiles they reached (log only: the per-minute perf line).</summary>
        public long ApproachWalks { get; private set; }
        public long ApproachTiles { get; private set; }

        /// <summary>NearestInRangeSpot, after apParked is listed: every footprint tile whose centre ParkedAt(centre, half, pad) would
        /// answer true for gets apBlock = apStamp. Per parked unit only the tiles near it are tested, each with ParkedAt's own test, so
        /// apBlock[tile] == apStamp is exactly ParkedAt at that tile's FootCentre.</summary>
        void StampParked(int w, int h, int half, int pad, bool robot)
        {
            int off = robot ? 8 : 16;                                                    // ZReach.FootCentre: tile * 16 + off
            foreach (var o in apParked)
            {
                int r = ZPathing.Radius(o) + pad, lim = r + half - pad, cx = o.CenterX, cy = o.CenterY;
                int tx0 = Math.Max(0, (cx - lim - off) >> 4), tx1 = Math.Min(w - 1, ((cx + lim - off) >> 4) + 1);   // (a superset of the tiles in reach: each is tested below)
                int ty0 = Math.Max(0, (cy - lim - off) >> 4), ty1 = Math.Min(h - 1, ((cy + lim - off) >> 4) + 1);
                for (int ty = ty0; ty <= ty1; ty++)
                    for (int tx = tx0; tx <= tx1; tx++)
                    {
                        var (x, y) = ZReach.FootCentre(tx, ty, robot);
                        if (Math.Abs(o.CenterX - x) < r + half - pad && Math.Abs(o.CenterY - y) < r + half - pad) apBlock[ty * w + tx] = apStamp;   // ParkedAt's test
                    }
            }
        }

        /// <summary>NearestInRangeSpot: one walk ran and reached `tiles` tiles (counters only).</summary>
        void NoteApproachWalk(int tiles) { ApproachWalks++; ApproachTiles += tiles; }

        // ------------------------------------------------------------------ the world's fingerprint (log only)
        static ulong PerfMix(ulong h, long v) { h ^= (ulong)v; h *= 1099511628211UL; h ^= h >> 31; return h; }

                                                                                                                                          
                                                                                                                                            
        public ulong RulesFingerprint(ulong h)
        {
            h = PerfMix(h, Objects.Count);
            foreach (var o in Objects)
            {
                h = PerfMix(h, o.Id); h = PerfMix(h, (long)o.Owner); h = PerfMix(h, o.LocX); h = PerfMix(h, o.LocY);
                h = PerfMix(h, BitConverter.DoubleToInt64Bits(o.XOver)); h = PerfMix(h, BitConverter.DoubleToInt64Bits(o.YOver));
                h = PerfMix(h, o.Health); h = PerfMix(h, o.Waypoints.Count);
                foreach (var p in o.Waypoints) { h = PerfMix(h, (long)p.mode); h = PerfMix(h, p.refId); h = PerfMix(h, p.x); h = PerfMix(h, p.y); }
            }
            h = IceFingerprint(h); h = ColdSwimFingerprint(h);   /* 1.6 kit l10_robot_freeze: the robots' cold, only while the rule runs */   // 1.6 DV213 (kit l10_ice): the slabs, only on a map with them (Sim/ZWorld.Ice.cs)
            return h;
        }
    }
}

using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                        
                                                                                                                              
                                                                                                                                      
                                                                                                                                      
                                                                                                                                   
                                                                                                                                   
                                                                                                                                      
                                                                                                                                   
                                                                                                                         
                                                                                                                                 
                  
    public sealed partial class ZPathing
    {
        /// <summary>Last-round fixes, one bit each (headless A/B only; the game runs the default): 1 the file minion clear of its mate walks on.</summary>
        internal static int TestLast3 = 0x1;
        internal static bool Last3Fix(int bit) => (TestLast3 & bit) != 0;
        /// <summary>Follow steps where fix 1 let a file minion walk on instead of standing.</summary>
        public int FileCornerWalks;

        /// <summary>Fix 1 (FollowTarget, single file, v3 only): the pace of a minion whose turn has not come (along &lt; 0) - at least
        /// AheadFloor x the leader's pace when the mate before it in the file (by the trail) is at least FileGap + StartMargin away on the
        /// ground; closer, it waits as before. The file's car-following and the gate (MateStepOk) still keep it off that mate. Otherwise
        /// vdes unchanged. (In the traced case that mate stood 36 px off: 28 px aside and 23 px BEHIND it along the heading.)</summary>
        internal double FileCornerPace(ZObject m, ZObject l, ZObject pred, double s, double along, double vl, double vdes)
        {
            if (!CommitOn || !Last3Fix(1) || pred == null || along >= 0 || s < 1 || vl <= GoSpeed) return vdes;
            double floor = AheadFloor * vl;
            if (vdes >= floor) return vdes;
            double ex = CX(pred) - CX(m), ey = CY(pred) - CY(m);
            double gap = FileGap(l) + StartMargin;
            if (ex * ex + ey * ey < gap * gap) return vdes;                              // (close behind it on the ground: waits as before)
            FileCornerWalks++;
            return floor;
        }
    }
}

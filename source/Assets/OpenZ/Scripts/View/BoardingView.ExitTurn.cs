using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                
                                                                                                                                           
                                                                                                                                                                      
                                                                
                  
    public partial class BoardingView
    {
        /// <summary>N2: a hatch-exit figure turns at a human rate (on).</summary>
        public static bool ExitTurnEaseOn = true;
        /// <summary>N2: its largest turn (deg/s), the facing gap the hand-over waits for (deg), the longest wait past the walk's end (s), and how near his
        /// robot's spot (m) he pivots on the idle stance instead of stepping.</summary>
        public static float ExitTurnDegPerSec = 420f, ExitTurnDoneDeg = 8f, ExitTurnMaxSec = 0.6f, ExitPivotM = 0.2f;
                                                                                                                                       
        public static int ExitTurnEased, ExitTurnHeldFrames;
        public static float ExitTurnMaxStepDeg;
        readonly Dictionary<Ghost, (Quaternion rot, int frame)> hatchTurnLast = new Dictionary<Ghost, (Quaternion, int)>();

        /// <summary>A figure of a hatch leap on its walk on (not getting in, not a demo).</summary>
        bool HatchWalker(Ghost g, out HatchExit st)
        {
            st = null;
            return ExitTurnEaseOn && g != null && !g.enter && !g.demo && hatchExits.Count > 0 && hatchExits.TryGetValue(g, out st) && st != null && !st.dead && st.phase == JumpPhase.Walk;
        }

                                                                                                                                                    
                                                                                                                                                                       
        void HatchTurnEase(Ghost g, Transform tr, Quaternion placed, float dt)
        {
            if (!tr || dt <= 0f || !HatchWalker(g, out var st)) return;
            var prev = hatchTurnLast.TryGetValue(g, out var last) && Time.frameCount - last.frame <= 2 ? last.rot : HatchFace(st.dir);   // the walk's first frame: from the landing's facing (drawn last frame)
            var want = tr.rotation;
            var now = Quaternion.RotateTowards(prev, want, ExitTurnDegPerSec * dt);
            if (Quaternion.Angle(now, want) > 0.01f) { tr.rotation = now; ExitTurnEased++; }
            ExitTurnMaxStepDeg = Mathf.Max(ExitTurnMaxStepDeg, Quaternion.Angle(prev, tr.rotation));
            hatchTurnLast[g] = (tr.rotation, Time.frameCount);
            if (hatchTurnLast.Count > 64) hatchTurnLast.Clear();
        }

                                                                                                                                                          
                                                                               
        bool HatchTurnInPlace(Ghost g)
        {
            if (!HatchWalker(g, out _) || !g.go || !g.live) return false;
            var a = g.go.transform.position; var b = g.live.transform.position; a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b) <= ExitPivotM && Quaternion.Angle(g.go.transform.rotation, g.live.transform.rotation) > ExitTurnDoneDeg;
        }

        /// <summary>ExitWalkReached: true = the hand-over waits (he still turns to his robot's facing).</summary>
        bool HatchTurnHolds(Ghost g)
        {
            if (!HatchWalker(g, out _) || !g.go || !g.live) return false;
            if (g.time - g.total > ExitTurnMaxSec) return false;
            if (Quaternion.Angle(g.go.transform.rotation, g.live.transform.rotation) <= ExitTurnDoneDeg) return false;
            ExitTurnHeldFrames++;
            return true;
        }
    }
}

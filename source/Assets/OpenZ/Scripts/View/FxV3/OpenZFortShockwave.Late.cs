// OpenZ (GPL-3.0) - 1.3, open_fixes_2nov wreck_toss_landing: the blast wave shoves only what was there when its front came by.
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                               
                                                                                                                                               
                                                                                                                                               
                                                                                                                                              
                                                                                                                              
                                                                                                                                            
                                                                                                                                                  
                                                                                                                                                  
                  
    public sealed partial class OpenZFortShockwave
    {
        public static bool SkipLateBodies = true;
        /// <summary>A body counts as made after the front when the front passed its place this long before the previous scan (game s).</summary>
        public static float LateGrace = 1f;
        /// <summary>Play check: bodies left alone as made after the front, the last one.</summary>
        public static int LateSkipped; public static string LastLate = "-";
        float lastScanAge = -1f;

        /// <summary>ScanBodies: true = this body came after the front (it is marked as done and never shoved).</summary>
        bool LateBody(Rigidbody rb)
        {
            if (!SkipLateBodies || lastScanAge < 0f || !rb) return false;
            if (rb.GetComponent<BuildingBreaker.Piece>() || rb.GetComponent<BuildingBreaker.BigPart>()) return false;   // the fort's own collapse: its nudge as before
            var d = rb.worldCenterOfMass - centre; d.y = 0f; float dist = d.magnitude;
            if (dist > radius) return false;                                                                           // the front has not reached it yet
            float after = lastScanAge - TimeAt(dist);
            if (after <= LateGrace) return false;
            pushed.Add(rb); LateSkipped++;
            LastLate = rb.name + " at " + dist.ToString("0") + " m, made at least " + after.ToString("0.0") + " s after the front passed";
            return true;
        }
    }
}

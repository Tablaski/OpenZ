using UnityEngine;

namespace OpenZ
{
                 
                                                                            
                            
                                                                                                                                           
                                                                                                                                         
                                                           
                                                                                                                                             
                                                                                      
                                                                                                                                            
                                                                                                                                         
                                                                                           
               
                  
    public sealed partial class OzShuttleDeathAltitudeProof
    {
        /// <summary>A bone's world box (its collider's bounds, or its capsule once the body is frozen): OzShuttleCrewFall.BoneBox.</summary>
        static Bounds BoneBox(Collider c) => OzShuttleCrewFall.BoneBox(c);

        /// <summary>A hull panel holds the bone only where its drawn metal is under it: OzShuttleCrewFall.DrawnUnder.</summary>
        static bool DrawnUnder(OzShuttleBreakup piece, Bounds bb) => OzShuttleCrewFall.DrawnUnder(piece, bb);

        /// <summary>The bodies' fall line: every body fell, from the top of its flight to where it landed, at least 0.7 x (the pads' height at
        /// the break less the height of what it landed on). text = the least fall and its need.</summary>
        static bool FallLine(out string text)
        {
            bool ok = true; float least = 99f, need = 0f; int n = 0;
            foreach (var b in OzShuttleCrewFall.Last)
            {
                if (!b || !b.Landed) continue;
                n++;
                float on = Mathf.Max(0f, b.LandedOverM - 0.3f);                                                 // hips lying: about 0.25 m over what holds them
                float want = 0.7f * Mathf.Max(0f, OzShuttleBreakup.LastBreakFeet - on);
                float fell = b.FellFromTopM;
                if (fell < least) { least = fell; need = want; }
                if (fell < want) ok = false;
            }
            text = $"the least fall from the top of a body's flight {least:F2} m against {need:F2} m (0.7 x the pads' {OzShuttleBreakup.LastBreakFeet:F2} m over what it landed on), {n} bodies";
            return ok && n > 0;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                        
                                                                                                                                        
                                                                                                                                            
                                                                                                                                        
                                                                                                                                         
                                                                            
                  
    public static class OzShuttleCrewLanding
    {
        public static bool Enabled = true;
                                                                                                                                               
                                                             
        public static int MidAir, Landings;
        public static readonly List<string> Last = new List<string>();
        static float lastThrow = -1f;

        /// <summary>OzBodyLandingPart, a hard contact before the landing: true = up in the air against something flying (not the landing).</summary>
        public static bool InAir(OzBodyLanding state, Collision c)
        {
            if (!Enabled || !state || c == null || c.contactCount == 0) return false;
            if (!state.TryGetComponent<OzShuttleCrewFall>(out var fall) || !fall) return false;          // not the shuttle's crew: as before
            if (OzShuttleCrewFall.LastThrowAt != lastThrow) { lastThrow = OzShuttleCrewFall.LastThrowAt; Last.Clear(); }
            var cp = c.GetContact(0);
            var touch = OzShuttleBreakup.CrewTouchOf(c.collider);                                             // K256k: a piece still tumbling is no landing
            float over = OzShuttleBreakup.OverSurface(cp.point);
            if (OzShuttleDeathPlan.Lands(touch, cp.normal.y, over, OzShuttleDeathPlan.BodyNearM))
            {
                Landings++;
                bool top = over > OzShuttleDeathPlan.BodyNearM && touch != OzShuttleDeathPlan.Touch.Ground && touch != OzShuttleDeathPlan.Touch.Water;
                if (Last.Count < 32) Last.Add($"{over:F2} m {(top ? "on top of " + (touch == OzShuttleDeathPlan.Touch.Scenery ? "scenery" : "a lying piece / body") : touch == OzShuttleDeathPlan.Touch.Ground ? "ground" : touch == OzShuttleDeathPlan.Touch.Water ? "water" : "near the ground")}");
                return false;
            }
            MidAir++;
            return true;
        }
    }
}

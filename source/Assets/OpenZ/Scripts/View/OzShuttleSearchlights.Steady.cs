using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                      
                                                                                                                                    
                                                                                                                             
                            
                                                                                          
                                                                                                                                       
                                                                                                                   
               
                                                                                                         
                  
    public sealed partial class OzShuttleSearchlights
    {
        /// <summary>The most a landing lamp's head turns from its housing (deg) and the ease of its aim (1/s).</summary>
        public static float SteadyMaxDeg = 80f, SteadyRate = 9f;
        Vector3[] steadyW; bool steadyOn;

        /// <summary>OzShuttleNightLights.Step: the landing lamps onto the points beside the landing point (on), else back to their housings.</summary>
        internal void AimLandingSteady(bool on, Vector3 at, Vector3 side, float spread, float dt)
        {
            if (dead || dt <= 0f) return;
            if (!on) { steadyOn = false; AimLanding(false, at, side, spread, OzShuttleNightLights.LandingMaxAimDeg, OzShuttleNightLights.LandingAimRate, dt); return; }   // back to the housings at the old pace
            if (steadyW == null || steadyW.Length != lamps.Length) { steadyW = new Vector3[lamps.Length]; steadyOn = false; }
            float a = 1f - Mathf.Exp(-SteadyRate * dt);
            for (int i = 0; i < lamps.Length; i++)
            {
                var L = lamps[i]; if (L == null || !L.head) continue;
                var house = root.TransformDirection(L.aimL);
                var want = house;
                var d = at + side * (i == 0 ? spread : -spread) - L.head.position;
                if (d.sqrMagnitude > 1e-4f)
                {
                    d.Normalize();
                    float ang = Vector3.Angle(house, d);
                    want = ang > SteadyMaxDeg ? Vector3.Slerp(house, d, SteadyMaxDeg / ang) : d;
                }
                if (!steadyOn || steadyW[i].sqrMagnitude < 0.5f) steadyW[i] = L.head.forward;                 // from where the head looks now
                var w = Vector3.Slerp(steadyW[i], want, a);
                float wa = Vector3.Angle(house, w);
                if (wa > SteadyMaxDeg) w = Vector3.Slerp(house, w, SteadyMaxDeg / wa);                            // the hull turned under it: never past its limit
                steadyW[i] = w.normalized;
                L.head.rotation = Quaternion.LookRotation(steadyW[i], Mathf.Abs(steadyW[i].y) > 0.95f ? root.forward : Vector3.up);
            }
            steadyOn = true;
        }
    }
}

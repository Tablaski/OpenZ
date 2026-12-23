using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                          
                                                                                                                                          
                                                                                                                                         
                                                                                                                                         
                                                                                                                                           
                                                                                                                                          
                                                                                                                                      
                                                                                                             
                                                                                              
                  
    public sealed partial class OzShuttleBreakup
    {
        /// <summary>Switch: the air cans' own tumble out of the hull (on).</summary>
        public static bool CanAirOwn = true;
        /// <summary>The air cans' throw out of the hull (m/s, relative to the ship): out, up; the crack's factor; the share of the round's push.</summary>
        public static float CanAirOut0 = 3f, CanAirOut1 = 6f, CanAirUp0 = 0.5f, CanAirUp1 = 2.5f, CanAirCrackK = 0.75f, CanAirShoveK = 0.35f;

        /// <summary>FuelCans' loop: one air can's velocity (the ship's way + its own throw along dir + a little of the round's push).
        /// Three draws from the death's own generator, always in this order.</summary>
        static Vector3 CanAirThrow(System.Random rnd, Vector3 vel, Vector3 dir, Vector3 shove, string how)
        {
            float k = how == OzShuttleDeathPlan.Crack ? CanAirCrackK : 1f;
            float vo = (CanAirOut0 + (float)rnd.NextDouble() * (CanAirOut1 - CanAirOut0)) * k;
            float vu = (CanAirUp0 + (float)rnd.NextDouble() * (CanAirUp1 - CanAirUp0)) * k;
            float sk = CanAirShoveK * (0.8f + 0.4f * (float)rnd.NextDouble());
            return vel + dir * vo + Vector3.up * vu + shove * sk;
        }

                                                                                                                                           
                                                                                                                      
        static OzFuelCan.Batch NoteCanThrow(OzFuelCan.Batch bt, Vector3 vel, bool air)
        {
            if (bt == null) return null;
            bt.shipVel = vel; bt.ownAirThrow = air && CanAirOwn;
            var g = ZGame.I; float hSum = 0f; int n = 0;
            for (int i = 0; i < canVel.Count && i < canAt.Count; i++)
            {
                var rel = canVel[i] - vel; float up = rel.y; rel.y = 0f;
                bt.relOutMax = Mathf.Max(bt.relOutMax, rel.magnitude); bt.relUpMin = Mathf.Min(bt.relUpMin, up); bt.relUpMax = Mathf.Max(bt.relUpMax, up);
                var p = canAt[i]; hSum += g ? p.y - g.GroundY(p.x, p.z) : 0f; n++;
            }
            bt.dropH = n > 0 ? hSum / n : 0f;
            return bt;
        }
    }
}

using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                     
                                                                                                     
       
                                       
                                                                                                                                     
                                                                                                                                           
                                                                                                                                             
                                                                                                                                           
                                                                                                                                         
                                                                                                                                           
                                                                                                                      
                                                                                                                                       
                                                                                                                                     
                                                                                                                               
                                                                                                                                          
                                                                                                                                        
                                                                                                                                
                                                                                                                                          
                                                                                                                                        
                                                                                                                                          
                                                                                                                               
                                                                                                                                           
                                                                                                                                      
                                                                  
                  
    public partial class UnitAim
    {
        /// <summary>The switch (the Play check turns it off for its comparison run and back on).</summary>
        public static bool SteadyOn = true;
        /// <summary>Seconds the gun stays on its last point while it has no target; the minimum range as a multiple of the muzzles' reach;
        /// the fastest slew a waiting shot may ask for (deg/s).</summary>
        public static float SteadyLingerS = 1.0f, SteadyRangeK = 1.25f, SteadyDeadlineMax = 720f, SteadyDeadlineMinSmooth = 0.05f;
        /// <summary>Statistics (the Play check): yaw steps scaled down, frames the gun stayed on its last point, slews sped up for a waiting shot.</summary>
        public static int SteadyGainCuts, SteadyLingerFrames, SteadyDeadlineSlews;

        float steadyReach;
        Vector3 steadyP; bool steadyBall; float steadyT, steadyG, steadyAt = -100f;

                                                                                                                              
        public float ProofYawAngle => yawJ != null ? yawJ.ang : 0f;
        public float ProofYawSpeed => yawJ != null ? yawJ.vel : 0f;
                                                                    
        public int ProofHeld => held.Count;

        /// <summary>SolveGunFor: the minimum range round the turn axis, at least 1.25 x the farthest muzzle's flat reach seen (4 m before).</summary>
        float SteadyMinRange(Vector3 pivot)
        {
            if (!SteadyOn) return 4f;
            foreach (var m in muzzles)
            {
                if (!m.t) continue;
                var d = m.t.position - pivot; d.y = 0f;
                steadyReach = Mathf.Max(steadyReach, d.magnitude);
            }
            return Mathf.Max(4f, SteadyRangeK * steadyReach);
        }

        /// <summary>SolveGunFor: the yaw step's scale. The error seen from muzzle i changes with the yaw at -(1 + u.r / |u|^2) (u = muzzle to
        /// aim point, r = turn axis to muzzle, both flat), so the step divided by the mean of that slope lands on the answer instead of past
        /// it. A slope at or under 1 (barrels turned away from the point) keeps the plain step.</summary>
        float SteadyGain(Vector3 P, Vector3 yawAxis)
        {
            if (!SteadyOn || yawJ == null || !yawJ.t || muzzles.Count == 0) return 1f;
            var pivot = yawJ.t.position; float den = 0f; int n = 0;
            foreach (var m in muzzles)
            {
                if (!m.t) continue;
                var r = Vector3.ProjectOnPlane(m.t.position - pivot, yawAxis);
                var u = Vector3.ProjectOnPlane(P - m.t.position, yawAxis);
                float uu = u.sqrMagnitude; if (uu < 1e-6f) continue;
                den += 1f + Vector3.Dot(u, r) / uu; n++;
            }
            if (n == 0) return 1f;
            den /= n;
            if (den <= 1f) return 1f;
            SteadyGainCuts++;
            return 1f / den;
        }

        /// <summary>SolveGun: with a target, its point is remembered; without one (a dying target, a gap before the next), the gun stays
        /// on the remembered point for up to SteadyLingerS s instead of idling (an empty, grey vehicle never lingers: DV79's stop).</summary>
        bool SteadyHold(bool has, ref Vector3 P, ref bool ballistic, ref float T, ref float g)
        {
            if (!SteadyOn) return has;
            if (has) { steadyP = P; steadyBall = ballistic; steadyT = T; steadyG = g; steadyAt = Time.time; return true; }
            if (obj == null || obj.Owner == Team.Neutral || Time.time - steadyAt > SteadyLingerS) return false;
            P = steadyP; ballistic = steadyBall; T = steadyT; g = steadyG; SteadyLingerFrames++;
            return true;
        }

        /// <summary>SolveGun: while a shot waits for the gun, the slew's smoothing and top speed are set so it is on the shot before the
        /// wait cap (a critically damped slew covers about 98 % of the gap in 3.5 smoothing times).</summary>
        void SteadyDeadline(float gap, ref float smooth, ref float speed)
        {
            if (!SteadyOn || held.Count == 0) return;
            float rem = Mathf.Max(0.06f, held[0].maxWait - (Time.time - held[0].at));
            float s = Mathf.Max(SteadyDeadlineMinSmooth, rem / 3.5f), v = Mathf.Min(SteadyDeadlineMax, 2.2f * Mathf.Abs(gap) / rem);
            if (s < smooth || v > speed) SteadyDeadlineSlews++;
            smooth = Mathf.Min(smooth, s); speed = Mathf.Max(speed, v);
        }

        /// <summary>Target (a shell gun's pre-aim): the target's smooth place on the ground (as its view is drawn), not its whole-tick place.</summary>
        Vector3 SteadyGround(ZObject t)
        {
            if (obj.HeavyRockOn(t)) return GroundAt(t.CenterX, t.LocY + ZWorld.RockFootPx);            // DV164: the rock's drawn foot, where the rules aim the shell (Sim/ZObject.HeavyRock.cs)
            if (!SteadyOn) return GroundAt(t.CenterX, t.CenterY);
            var w = game.CenterWorldSmooth(t); w.y = game.GroundY(w.x, w.z);
            return w;
        }
    }
}

                                                                                                                                          
                                                                                                                                       
                             
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                    
                                                                                                                                      
                                                                    
                                                                                                                                              
                                                                                                                                           
                                                                                                                                         
                                                                                                                                         
                                                                                                                                                    
                                                                                                         
                                                                                                                                              
                                    
                                                                                                                                        
                                                                                                                                      
                                                                                                                                
                                                                                                                                             
                                                                                                                                             
                                                                                                                                         
                                                                                                                                              
                                                                                                                                         
                                                                                                                                   
                                                                                                                                              
                                                                                                             
                  
    public sealed partial class L07HutAnimals
    {
        /// <summary>Switch: false = the old flee at the calm walk pace with the waddle take (exactly as before this kit).</summary>
        public static bool PenFleeFast = true;
        /// <summary>Top flee speed (m/s on the ground). 3.2 m/s = 25.6 px/s: above a walking grunt / laser / sniper (14 px/s = 1.75 m/s), a
        /// light tank or APC (1.75), the mech (1.5), a heavy tank (1.13), a jeep (2.13) and a RUNNING grunt (14 x 1.8 = 25.2 px/s = 3.15 m/s).</summary>
        public static float PenFleeTop = 3.2f;
        /// <summary>Seconds from standing to the top speed (after the 0.18 s pose blend).</summary>
        public static float PenFleeAccelTime = 0.4f;
        /// <summary>Braking (m/s2) for the eased stop at the goal and in front of something in the way.</summary>
        public static float PenFleeDecel = 4f;
        /// <summary>Speed cap (m/s) while the pose still blends from the alert into the run (the first 0.18 s): the waddle take only.</summary>
        public static float PenFleeStartCap = 0.5f;
        /// <summary>Ground speeds (m/s) between which the panic take blends in over the waddle.</summary>
        public static float PenFleeGaitLo = 0.55f, PenFleeGaitHi = 1.1f;
        /// <summary>The panic take never plays faster than this times its own speed (1.067 m/s x scale); the top speed is capped to match.</summary>
        public static float PenFleeRateCap = 2.2f;
        /// <summary>Eased turn of a fleeing penguin: SmoothDampAngle time (s) and its top rate (deg/s). The calm walk keeps 0.45 s / 90 deg/s.</summary>
        public static float PenFleeTurnTau = 0.3f, PenFleeTurnMax = 180f;
                                                                                                                                             
                                                                                                                                             
                                                                     
        public static float PenFleeFacePow = 2f;
                                                                                                                                             
                                                                                                 
        public static float PenFleeDoorSpeed = 0.8f;
        /// <summary>Check: one log line per finished flee run (bird, top speed, distance, time, rise, end speed, take rate).</summary>
        public static bool PenFleeTrace = false;

        /// <summary>Counters (reset at each level 10 start): flee runs started, finished at the goal (or a shut way), frames braking for
        /// something in the way, runs that ended above 1.2 m/s (a hard stop), the highest ground speed of any run (m/s), the highest panic
        /// take rate (x its own speed), the last run's top speed / distance / time / rise to 90 % of its top / end speed, the mean top.</summary>
        public static int PenFleeRuns, PenFleeDone, PenFleeBrakeFrames, PenFleeHardStops;
        public static float PenFleeTopSeen, PenFleeMaxRate, PenFleeLastTop, PenFleeLastDist, PenFleeLastTime, PenFleeLastRise, PenFleeLastEnd, PenFleeMeanTop;
        static float pfTopSum;

        float[] pfV, pfPh, pfW, pfTop, pfDist, pfRise, pfVg; bool pfSaid;

        bool PenFleeFastHere(Animal a) => PenFleeFast && penWater != null && PenCalmHere(a);

        void PenFleeArrays()
        {
            int n = all.Count; if (pfV != null && pfV.Length == n) return;
            pfV = new float[n]; pfPh = new float[n]; pfW = new float[n]; pfTop = new float[n]; pfDist = new float[n]; pfRise = new float[n]; pfVg = new float[n];
            PenFleeRuns = PenFleeDone = PenFleeBrakeFrames = PenFleeHardStops = 0;
            PenFleeTopSeen = PenFleeMaxRate = PenFleeLastTop = PenFleeLastDist = PenFleeLastTime = PenFleeLastRise = PenFleeLastEnd = PenFleeMeanTop = 0f; pfTopSum = 0f;
        }

        /// <summary>The walk pace (m/s): the calm walk, the eased stop's end speed and the waddle's on-the-spot rate.</summary>
        static float PenFleeWalkPace(Spec s) => s.walk * s.walkRate * s.scale;
        /// <summary>The top speed this penguin may reach: PenFleeTop, capped where the panic take would have to run faster than PenFleeRateCap.</summary>
        static float PenFleeTopNow(Spec s) => Mathf.Max(PenFleeWalkPace(s), Mathf.Min(PenFleeTop, s.run * s.scale * PenFleeRateCap));

        /// <summary>Step, St.Run of a calm penguin: speed (quick start, eased stop, early brake), the move (Move: the same walk tests), the gait
        /// phase by the real ground speed, the step sounds on the feet. Arrival as before (Arrived).</summary>
        void PenFleeStep(Animal a, Hut h, float dt)
        {
            PenFleeArrays();
            var s = a.s; int i = a.idx;
            if (a.t <= 0f)
            {   // a new run (Set put a.t to 0; St.Run does not use a.t otherwise)
                pfV[i] = 0f; pfPh[i] = 0f; pfW[i] = 0f; pfTop[i] = 0f; pfDist[i] = 0f; pfRise[i] = -1f; pfVg[i] = 0f; PenFleeRuns++;
                if (!pfSaid) { pfSaid = true; Debug.Log($"[OpenZ] L10 penguins flee speed (kit l10_penguin_flee_speed): {(PenFleeFast ? "on" : "off")}, top {PenFleeTopNow(s):F2} m/s (calm walk {PenFleeWalkPace(s):F3} m/s), rise {PenFleeAccelTime:F2} s, brake {PenFleeDecel:F1} m/s2, panic take from {PenFleeGaitLo:F2}-{PenFleeGaitHi:F2} m/s, take rate cap x{PenFleeRateCap:F1}, turn {PenFleeTurnMax:F0} deg/s"); }
            }
            bool first = a.t <= 0f;
            a.t += dt;
            float top = PenFleeTopNow(s), walk = PenFleeWalkPace(s);
            var to = a.goal - a.pos; to.y = 0f; float d = to.magnitude;
            float fk = 1f;
            if (d > 0.35f) fk = PenFaceK(a, to / d);   // Move's own turn-first rule, same distance test
            float rem = Mathf.Max(0f, d - 0.12f), v = pfV[i];
            if (a.leg == 0 && d > 0.35f && v > walk)
            {   // brake early for a penguin or a unit in the way: probe the next stretch with Move's own tests
                var dir = to / d; float look = Mathf.Min(d, 0.6f + v * v / (2f * Mathf.Max(0.5f, PenFleeDecel)));
                for (int k = 1; k <= 3; k++)
                {
                    float x = look * k / 3f; var q = a.pos + dir * x;
                    if (!Walk(a, h, q.x, q.z) || PenSepBlocked(a, q)) { rem = Mathf.Min(rem, Mathf.Max(0f, x - 0.45f)); PenFleeBrakeFrames++; break; }
                }
            }
            float want = Mathf.Min(top * Mathf.Pow(fk, Mathf.Max(1f, PenFleeFacePow)), Mathf.Sqrt(walk * walk + 2f * Mathf.Max(0.5f, PenFleeDecel) * rem));
            if (a.fade > 0f) want = Mathf.Min(want, PenFleeStartCap);
            if (a.leg == 3) want = Mathf.Min(want, Mathf.Max(walk, PenFleeDoorSpeed));                                                         
            float up = top / Mathf.Max(0.05f, PenFleeAccelTime);
            v = want > v ? Mathf.Min(want, v + up * dt) : Mathf.Max(want, v - Mathf.Max(PenFleeDecel, up) * dt);
            if (fk <= 0.01f) v = 0f;   // turning on the spot first (as the calm walk does)
            pfV[i] = v;

            var p0 = a.pos;
            bool arrived;
            if (d < 0.12f) arrived = true;                                   // Move's own arrival test
            else if (v * dt < 1e-5f)
            {                                                                                                                                        
                                                                                                                                                    
                                                                                                                                       
                if (a.kind != Kind.Penguin || !PenguinEase || d > 0.35f) a.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                arrived = false;
            }
            else arrived = Move(a, h, v / fk, dt);   // v > 0 means fk > 0.01; Move multiplies by the same PenFaceK: the ground speed is v
            float moved = Mathf.Sqrt(Flat(a.pos, p0)), vg = moved / dt;
            pfVg[i] = vg; pfDist[i] += moved;
            if (vg > pfTop[i]) pfTop[i] = vg;
            if (pfRise[i] < 0f && vg >= 0.9f * top) pfRise[i] = a.t;

            // the gait: one phase for both takes, advanced by the real ground speed over the blended stride (feet planted at any speed)
            float sw = s.walk * s.scale * (s.wb - s.wa) / Fps, sr = s.run * s.scale * (s.rb - s.ra) / Fps;
            float wt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PenFleeGaitLo, PenFleeGaitHi, vg));
            pfW[i] = Mathf.MoveTowards(pfW[i], wt, dt / 0.15f);
            float stride = Mathf.Lerp(sw, sr, pfW[i]);
            float loops = Mathf.Max(vg, walk) / Mathf.Max(0.01f, stride);   // loops a second; at least the waddle's own rate (stepping while it turns)
            float takeRate = loops * (s.rb - s.ra) / Fps;                     // the panic take's rate (x its own speed) at this phase speed
            if (pfW[i] > 0.5f && takeRate > PenFleeMaxRate) PenFleeMaxRate = takeRate;
            float ph0 = pfPh[i], ph1 = ph0 + loops * dt;
            pfPh[i] = Mathf.Repeat(ph1, 1f);
            // a foot lands at phase 0 (left) and 0.5 (right); in the panic gait one sound a loop (left foot), so a running group is not a rattle
            bool foot = first || (pfW[i] > 0.5f ? Mathf.Floor(ph1) > Mathf.Floor(ph0) : Mathf.Floor(ph1 * 2f) > Mathf.Floor(ph0 * 2f));

            if (arrived)
            {                                                                                                                                
                if (a.leg != 2 || HutGone(h)) PenFleeEnd(a);
                Arrived(a, h);
            }
            if (foot && a.st != St.Hidden && Visible(a.pos)) Snd(a, pfW[i] > 0.5f ? s.sndRun : s.sndWalk, 1f);
        }

        void PenFleeEnd(Animal a)
        {
            int i = a.idx; PenFleeDone++;
            float top = pfTop[i], end = pfV[i];
            if (top > PenFleeTopSeen) PenFleeTopSeen = top;
            if (end > 1.2f) PenFleeHardStops++;
            PenFleeLastTop = top; PenFleeLastDist = pfDist[i]; PenFleeLastTime = a.t; PenFleeLastRise = pfRise[i]; PenFleeLastEnd = end;
            pfTopSum += top; PenFleeMeanTop = pfTopSum / PenFleeDone;
            if (PenFleeTrace) Debug.Log($"[L10 penguin flee] bird {i} hut {a.hut}{(huts[a.hut].colony ? " (colony)" : "")} leg {a.leg}: top {top:F2} m/s, {pfDist[i]:F1} m in {a.t:F2} s, rise to 90 % {(pfRise[i] < 0f ? "never" : pfRise[i].ToString("F2") + " s")}, end {end:F2} m/s, panic take max x{PenFleeMaxRate:F2}");
        }

        /// <summary>Pose, St.Run of a calm penguin: the waddle and the panic take at the same gait phase, blended by the ground speed; the
        /// state-change blend (0.18 s) as before. True = posed.</summary>
        void PenFleePose(Animal a, Rig r)
        {
            PenFleeArrays();
            var s = a.s; int i = a.idx; float ph = pfPh[i], w = pfW[i];
            float tw = Loop(r, s.wa, s.wb, ph * (s.wb - s.wa) / Fps);
            float tr = Loop(r, s.ra, s.rb, ph * (s.rb - s.ra) / Fps);
            float main = w < 0.5f ? tw : tr;
            a.lastT = main;                                       // a later state change blends from the take that shows most
            if (a.fade > 0f) r.Pose(main, a.fromT, a.fade);       // the first 0.18 s: the speed is held under PenFleeGaitLo, so w is 0 (waddle)
            else r.Pose(tw, tr, w);
        }

        /// <summary>Pose: the eased turn of a fleeing penguin (true = done).</summary>
        bool PenFleeTurn(Animal a, float dt)
        {
            if (a.st != St.Run || !PenFleeFastHere(a)) return false;
            a.drawYaw = Mathf.SmoothDampAngle(a.drawYaw, a.yaw, ref penYawV[a.idx], Mathf.Max(0.05f, PenFleeTurnTau), PenFleeTurnMax, Mathf.Max(dt, 1e-4f));
            return true;
        }

        public static string PenFleeStatusNow => $"[L10 penguins flee speed] {(PenFleeFast ? "on" : "off")}: runs {PenFleeRuns}, done {PenFleeDone}, top seen {PenFleeTopSeen:F2} m/s, mean top {PenFleeMeanTop:F2} m/s, panic take max x{PenFleeMaxRate:F2}, last: top {PenFleeLastTop:F2} m/s, {PenFleeLastDist:F1} m in {PenFleeLastTime:F2} s, rise {PenFleeLastRise:F2} s, end {PenFleeLastEnd:F2} m/s; hard stops {PenFleeHardStops}, brake frames {PenFleeBrakeFrames}";
    }
}

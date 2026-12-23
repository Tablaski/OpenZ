using System.Collections;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                               
                                                                                                                                              
                                                                                                                                              
                                                                                                                                        
                                                                                                                                          
                                               
                                                      
                                                                                                                               
                                                                                                                                           
                                                                                                                                    
                                                                                  
                                                                                                                                            
                                                                                                                                              
                                                                                                                                             
                                                                                     
                                                                                                                                             
                                                                                                                                                                                                               
                                                                                                                                            
                                                                                  
                                                                                                                             
                                                                                                                                          
                                                                                                                                         
                                                                                                                                         
                                                                                                                                               
                                                                                                                                               
                                                                                                                                          
                                                                                                                                   
                                                                                                                                             
                                                                                                                                        
                  
    public partial class BoardingView
    {
        /// <summary>On: exit walks play out (off: squeezed into catchUp when the robot acts, as before).</summary>
        public static bool ExitWalkKeepOn = true;
        /// <summary>K441b, on: the shuttle's walk from the ramp foot to the robot is planned again on the ship as drawn, at rule DV132's pace
        /// (off: as K441 keyed it when the squad was let out).</summary>
        public static bool ExitReplanOn = true;
        /// <summary>The fastest the figure walks on to a robot that moved meanwhile (m/s; the running clip x1.4); the walk then ends later, on it.</summary>
        public static float ExitChaseMps = 4.5f;
        /// <summary>Over the walk's last seconds the figure turns to its robot's own facing.</summary>
        public static float ExitFaceBlendSec = 0.35f;
        /// <summary>Safety: this long past the walk's own end the figure is handed over wherever it is (s).</summary>
        public static float ExitChaseMaxSec = 6f;
        /// <summary>Held shots per robot while its figure walks out, and the gap between them when they are drawn (s, game time).</summary>
        public static int ExitHeldMax = 3;
        public static float ExitReleaseGapSec = 0.12f;
                                                                                                                                                  
                                                                                                                                             
                                                                                                                                              
                                                                                                                                                
                                                                                     
        public static float ExitDuePaceMax = 1.4f, ExitDueLeadSec = (float)ZWorld.ExitHandSec;

                                                                                                                                             
                                                                                                                                                
                                                                    
        public static int ExitSqueezesSkipped, ExitChased, ExitWalksEnded, ExitShotsHeld, ExitShotsReleased, ExitShotsDropped, ExitShotsNotHeld, ExitPacedUp;
                                                                                                                                            
                                                                                                                                                           
        public static float ExitMaxStepM, ExitMaxMps, ExitLastHandGapM, ExitLastHandTurnDeg, ExitWorstHandGapM, ExitWorstHandTurnDeg, ExitPaceMaxSeen;
                                                                                                                                              
                                                                                                                                         
        public static int ExitReplanned;
        public static float ExitReplanCutMaxS, ExitReplanAddMaxS;
        public static readonly List<string> ExitReplanLog = new List<string>();

        readonly HashSet<Ghost> exitSqueezeSeen = new HashSet<Ghost>(), exitChased = new HashSet<Ghost>(), exitReplanned = new HashSet<Ghost>();
        readonly Dictionary<Ghost, double> exitDue = new Dictionary<Ghost, double>();
        readonly Dictionary<int, List<ZEvent>> exitHeld = new Dictionary<int, List<ZEvent>>();
        readonly Dictionary<int, GameObject> exitDoorWalkers = new Dictionary<int, GameObject>();
        CombatView exitCombat;

                                                                           
        public static void ExitWalkStatsReset()
        {
            ExitSqueezesSkipped = ExitChased = ExitWalksEnded = ExitShotsHeld = ExitShotsReleased = ExitShotsDropped = ExitShotsNotHeld = ExitPacedUp = 0;
            ExitMaxStepM = ExitMaxMps = ExitLastHandGapM = ExitLastHandTurnDeg = ExitWorstHandGapM = ExitWorstHandTurnDeg = ExitPaceMaxSeen = 0f;
            ExitReplanned = 0; ExitReplanCutMaxS = ExitReplanAddMaxS = 0f; ExitReplanLog.Clear();
        }

        /// <summary>StepGhost: does an exit walk get squeezed this frame? acted = the old test (its robot fired, was shot at or moved).</summary>
        bool ExitWalkActs(Ghost g, bool acted)
        {
            if (!ExitWalkKeepOn || g.demo) return acted;
            if (acted && exitSqueezeSeen.Add(g)) ExitSqueezesSkipped++;
            ExitWalkReplan(g);
            ExitWalkDuePace(g);
            return false;
        }

        /// <summary>K441b: the shuttle's walk from the ramp foot to its robot planned again on the ship AS DRAWN, once, as the figure steps off
        /// the ramp's tip (StepGhost runs in LateUpdate: the ship stands where OzPlayableShuttle draws it, parked by then). BuildShuttleExit keyed
        /// it when the squad was let out, in Update, on UnitView.Sync's own vehicle pose of the ship (see the class summary). The legs after the
        /// ramp foot are walked again (WalkTo: round the hull only when the way to the robot crosses it) and timed at rule DV132's own pace,
        /// ZWorld.ExitWalkMps, the last leg at least ZWorld.ExitWalkMinSec (OzExitWalkPace.LegSec): the walk the rule counts for its out moment.
        /// Everything up to the ramp foot (the rules' moment, K418's doorway, K422's paces) is not touched.</summary>
        void ExitWalkReplan(Ghost g)
        {
            if (!ExitReplanOn || g.enter || g.demo || g.footT <= 0f || !g.live || g.keys.Count < 3 || exitReplanned.Contains(g)) return;
            int footK = -1; float acc = 0f;
            for (int i = 1; i < g.keys.Count; i++)
            {
                acc += g.keys[i].dur;
                if (Mathf.Abs(acc - g.footT) <= 1e-3f) { footK = i; break; }
                if (acc > g.footT + 1e-3f) break;
            }
            if (footK < 1 || footK >= g.keys.Count - 1) { exitReplanned.Add(g); return; }                   // not a shuttle exit as BuildShuttleExit keys it: left alone
            if (g.time < g.footT - g.keys[footK].dur) return;                                              // still in the bay or on the ramp: planned as it steps off the tip
            exitReplanned.Add(g);
            System.Func<Vector3> foot = g.keys[footK].at, to = g.keys[g.keys.Count - 1].at;
            if (foot == null || to == null) return;
            float before = g.total - g.footT, detour = g.detour;
            g.keys.RemoveRange(footK + 1, g.keys.Count - footK - 1);
            WalkTo(g, foot, to, minLast: (float)ZWorld.ExitWalkMinSec);
            g.detour = detour;                                                                              // the shuttle's walk has no detour budget (no Finish)
            float mps = (float)ZWorld.ExitWalkMps, path = 0f;
            for (int i = footK + 1; i < g.keys.Count; i++)
            {
                float len = Dist(g.keys[i - 1].at, g.keys[i].at); path += len;
                g.keys[i].dur = Mathf.Max(0.02f, (float)OzExitWalkPace.LegSec(len, mps, i == g.keys.Count - 1 ? ZWorld.ExitWalkMinSec : 0.02));
            }
            g.total = Sum(g.keys);
            float after = g.total - g.footT;
            ExitReplanned++;
            ExitReplanCutMaxS = Mathf.Max(ExitReplanCutMaxS, before - after); ExitReplanAddMaxS = Mathf.Max(ExitReplanAddMaxS, after - before);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            ExitReplanLog.Add($"#{g.robotId}: from the ramp foot {path.ToString("0.00", inv)} m in {g.keys.Count - footK - 1} leg(s) at {mps.ToString("0.0", inv)} m/s: {after.ToString("0.00", inv)} s (keyed at the let-out {before.ToString("0.00", inv)} s)");
            if (ExitReplanLog.Count > 32) ExitReplanLog.RemoveAt(0);
        }

        /// <summary>Rule DV132's out moment (read once, while the rules still hold the robot): the rest of the walk evenly faster when its own
        /// pace would end it later than the lead before that moment (at most ExitDuePaceMax; never a squeeze; OzExitWalkPace.DueSpeedMul).</summary>
        void ExitWalkDuePace(Ghost g)
        {
            if (g.enter || !g.live || !game || game.World == null) return;
            if (!exitDue.TryGetValue(g, out double due))
            {
                var o = g.live.Obj;
                exitDue[g] = due = o != null && ZWorld.ExitWalkHoldOn && o.ExitOutAt >= 0 ? o.ExitOutAt : -1;
            }
            if (due < 0 || (g.footT > 0f && g.time < g.footT)) return;                                    // no DV132 hold; the shuttle: from its ramp foot on
            float rest = g.total - g.time, left = (float)(due - ExitDueLeadSec - game.World.Time);
            float need = (float)OzExitWalkPace.DueSpeedMul(rest, left, g.speedMul, ExitDuePaceMax);
            if (need <= g.speedMul) return;
            if (g.speedMul <= 1f) ExitPacedUp++;
            g.speedMul = need; ExitPaceMaxSeen = Mathf.Max(ExitPaceMaxSeen, need);
        }

        /// <summary>StepGhost, right after Place: the walk on to the robot follows it and ends on it, the figure turning to the robot's own
        /// facing at the end; `from` = where the figure stood last frame, dt = game time.</summary>
        void ExitWalkSmooth(Ghost g, Vector3 from, float dt)
        {
            if (!ExitWalkKeepOn || g.enter || g.demo || g.done || !g.go || !g.live || g.keys.Count < 2) return;
            var tr = g.go.transform;
            var placedRot = tr.rotation;                                                                    // 1.5 N2: as Place drew it this frame
            var last = g.keys[g.keys.Count - 1];
            float left = g.total - g.time, leftT = left / Mathf.Max(1f, g.speedMul);                      // walk time left; the same in game time (paced up: ExitWalkDuePace)
            if (dt > 0f && left <= last.dur)
            {   // the walk on to the robot (BuildExit / BuildShuttleExit / BuildApcExit end with WalkTo to the robot's model)
                var goal = Ground(g.live.transform.position);
                var flat = goal - from; flat.y = 0f; float d = flat.magnitude;
                float step = (float)OzExitWalkPace.LastStep(d, Mathf.Max(0f, leftT), dt, ExitChaseMps);
                var p = Ground(d > 1e-5f ? from + flat / d * step : goal);
                float after = Mathf.Max(0f, d - step), v = step / dt;
                if (left < 0f && after > (float)OzExitWalkPace.ReachM && exitChased.Add(g)) ExitChased++;
                if (d > 0.05f) g.rot = Quaternion.Slerp(g.rot, Quaternion.LookRotation(-flat / d, Vector3.up), 1f - Mathf.Exp(-dt * 14f));   // robot front = -z
                float w = (float)OzExitWalkPace.FaceBlend(Mathf.Max(leftT, after / Mathf.Max(0.5f, ExitChaseMps)), ExitFaceBlendSec);
                tr.SetPositionAndRotation(p, Quaternion.Slerp(g.rot, g.live.transform.rotation, w));
                // the clip Place chose for this key (the same name: no second cross-fade in the frame), its speed from the pace drawn
                float vKey = (last.at() - g.keys[g.keys.Count - 2].at()).magnitude / Mathf.Max(0.05f, last.dur);
                bool run = vKey > 2.4f;
                float spd = Mathf.Clamp(v / (run ? RunClipSpeed : WalkClipSpeed), 0.6f, 2.5f);
                bool pivot = HatchTurnInPlace(g);                                                           // 1.5 N2: on his spot, still turning to his robot's facing: he pivots on the idle stance (no walk steps crossing his legs)
                string now = g.clipNow; Play(g.anim, ref now, pivot ? "idle" : run ? "run_forward" : "walking", pivot ? SimRate : spd * SimRate); g.clipNow = now;
                Band(g.skin, tr, g.hips, tr.localScale.x);
            }
            HatchTurnEase(g, tr, placedRot, dt);                                                            // 1.5 N2: after a hatch leap he turns at a human rate, never in one frame (View/BoardingView.ExitTurn.cs)
            if (dt > 0f && g.go.activeInHierarchy)
            {
                var mv = tr.position - from; mv.y = 0f; float m = mv.magnitude;
                if (m > ExitMaxStepM) ExitMaxStepM = m;
                if (m / dt > ExitMaxMps) ExitMaxMps = m / dt;
            }
        }

        /// <summary>StepGhost: the walk's time is up; an exit walk ends only on its robot (or ExitChaseMaxSec past its end).</summary>
        bool ExitWalkReached(Ghost g)
        {
            if (!ExitWalkKeepOn || g.enter || g.demo || !g.go || !g.live) return true;
            var a = g.go.transform.position; var b = g.live.transform.position; a.y = 0f; b.y = 0f;
            if (HatchTurnHolds(g)) return false;                                                          // 1.5 N2: still turning to his robot's facing (View/BoardingView.ExitTurn.cs)
            return OzExitWalkPace.Reached(Vector3.Distance(a, b), g.time - g.total, ExitChaseMaxSec);
        }

        /// <summary>EndGhost, right after the robot's own model is shown again: the hand-over measured, the shots held meanwhile drawn.</summary>
        void ExitWalkEnded(Ghost g, bool abort)
        {
            exitSqueezeSeen.Remove(g); exitChased.Remove(g); exitDue.Remove(g); exitReplanned.Remove(g);
            if (g.enter || g.demo) return;
            if (!abort && g.go && g.live)
            {
                var a = g.go.transform.position; var b = g.live.transform.position; a.y = 0f; b.y = 0f;
                ExitLastHandGapM = Vector3.Distance(a, b); ExitLastHandTurnDeg = Quaternion.Angle(g.go.transform.rotation, g.live.transform.rotation);
                ExitWorstHandGapM = Mathf.Max(ExitWorstHandGapM, ExitLastHandGapM); ExitWorstHandTurnDeg = Mathf.Max(ExitWorstHandTurnDeg, ExitLastHandTurnDeg);
                ExitWalksEnded++;
            }
            if (g.robotId >= 0 && exitHeld.TryGetValue(g.robotId, out var list))
            {
                exitHeld.Remove(g.robotId);
                if (!abort && g.live && !g.live.Dying && list.Count > 0) StartCoroutine(ExitRelease(list));
                else ExitShotsDropped += list.Count;
            }
        }

        IEnumerator ExitRelease(List<ZEvent> list)
        {
            foreach (var e in list)
            {
                if (!exitCombat) exitCombat = FindFirstObjectByType<CombatView>();
                var a = game && game.World != null ? game.World.GetAny(e.objId) : null;
                if (exitCombat && a != null && !a.Destroyed && a.KillAt < 0) { exitCombat.DrawHeld(e); ExitShotsReleased++; }
                else ExitShotsDropped++;
                float t = 0f;
                while (t < ExitReleaseGapSec) { t += Time.deltaTime * SimRate; yield return null; }
            }
        }

        /// <summary>CombatView.DrawShot: a robot whose figure is still walking out of a carrier fired; true = the shot is held and drawn from
        /// its own model when the walk is over (a killing shot cannot wait: false, drawn now).</summary>
        public static bool HoldShotWhileExiting(ZEvent e, ZObject a, ZObject t)
        {
            var bv = I;
            if (!ExitWalkKeepOn || !bv || a == null || a.Kind != ZKind.Robot) return false;
            Ghost g = null;
            foreach (var x in bv.ghosts) if (!x.enter && !x.demo && !x.done && x.go && x.live && x.robotId == a.Id) { g = x; break; }
            if (g == null && !(bv.exitDoorWalkers.TryGetValue(a.Id, out var walker) && walker)) return false;   // no exit walk, no K418 walker (a figure saved off a destroyed shuttle's ramp)
            if (t == null || WeaponsV2.KillRoll(e, t)) { ExitShotsNotHeld++; return false; }               // the killing roll (a death, a sniped driver) plays now
            if (!bv.exitHeld.TryGetValue(a.Id, out var list)) bv.exitHeld[a.Id] = list = new List<ZEvent>();
            if (list.Count < ExitHeldMax) { list.Add(e); ExitShotsHeld++; } else ExitShotsDropped++;
            return true;
        }

        /// <summary>K418's DoorwayWalkOn hook: a figure saved off a destroyed shuttle's ramp walks on to its robot (its robot's model hidden until
        /// it arrives): its robot's shots wait for it too, and are drawn when it is there.</summary>
        void ExitWalkDoorWalker(int robotId, GameObject go)
        {
            if (!ExitWalkKeepOn || robotId < 0 || !go) return;
            exitDoorWalkers[robotId] = go;
            StartCoroutine(ExitDoorWalkerWatch(robotId, go));
        }

        IEnumerator ExitDoorWalkerWatch(int robotId, GameObject go)
        {
            while (go) yield return null;                                                                     // the walk destroys its figure when it is there
            if (exitDoorWalkers.TryGetValue(robotId, out var x) && x == go) exitDoorWalkers.Remove(robotId);
            if (!exitHeld.TryGetValue(robotId, out var list)) yield break;
            exitHeld.Remove(robotId);
            var v = View(robotId);
            if (v && !v.Dying && list.Count > 0) StartCoroutine(ExitRelease(list)); else ExitShotsDropped += list.Count;
        }

                                                                                                                                       
                                                                              
        public static int ExitWalkFigure(int robotId, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero; rot = Quaternion.identity; var bv = I; if (!bv) return 0;
            foreach (var x in bv.ghosts)
            {
                if (x.enter || x.demo || x.done || !x.go || !x.live || x.robotId != robotId) continue;
                if (!x.go.activeInHierarchy) return 1;
                pos = x.go.transform.position; rot = x.go.transform.rotation; return 2;
            }
            return 0;
        }

                                                                            
        public void ExitWalkIds(List<int> into)
        {
            into.Clear();
            foreach (var x in ghosts) if (!x.enter && !x.demo && !x.done && x.go && x.live && x.robotId >= 0) into.Add(x.robotId);
        }
    }
}

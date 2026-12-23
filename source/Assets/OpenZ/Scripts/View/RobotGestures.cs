using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                      
                                                                                                                                     
                                                                                                                                   
                                                                                                                                    
                                                                                                                                 
                                                                                                              
                                                                                                                                   
                                                                                          
                                                                                                                                    
                                                                                                                                     
                                                                                                                             
                                                                                                             
                  
    [DefaultExecutionOrder(95)]
    public class RobotGestures : MonoBehaviour
    {
        public enum Kind { None, Salute, FistPump, Wave, ArmUp, BigPump }
                                              
        public static int Salutes, Celebrations, SkippedEnemyNear, SkippedBusy, Peaks;
                                                                                                             
        public static float LastLift;

        UnitView view; Animator anim; Transform lArm, lFore, lHand, rArm, head, chest;
        Kind kind; float t0, dur, speed = 1f, stopAt = -1f, peakLift; bool counted, victory, silent;

        ZObject watchedFlag;

        public static bool Begin(UnitView v, Kind k, float delay, bool victory=false, bool quiet=false)
            => StartGesture(v, k, delay, victory, quiet, null);

        static bool StartGesture(UnitView v, Kind k, float delay, bool victory, bool quiet, ZObject flag)
        {
            if (!v || v.Obj == null || v.Obj.Kind != ZKind.Robot || v.Obj.IsEvilZod || v.Dying || !v.gameObject.activeInHierarchy) return false;   // DV161: he salutes nobody
            var g = v.GetComponent<RobotGestures>(); if (!g) g = v.gameObject.AddComponent<RobotGestures>();
            if (!g.Bind(v) || (k==Kind.Salute && g.kind!=Kind.None)) return false;
            g.watchedFlag = flag;
            g.kind = k; g.speed = flag == null ? Random.Range(0.92f, 1.08f) : 1f; g.t0 = Time.time + delay; g.stopAt = -1f; g.peakLift = 0f; g.counted = false;
            g.victory=victory; g.silent=quiet;
            g.enabled=true;
            g.dur = k == Kind.Salute ? 1.1f : k == Kind.BigPump ? 1.5f : k == Kind.Wave ? 1.5f : k == Kind.ArmUp ? 1.25f : 1.4f;
            return true;
        }

        public static Kind CelebrationOf(string type)
        {
            switch (type)
            {
                case "psycho": case "pyro": return Kind.Wave;
                case "sniper": case "laser": return Kind.ArmUp;
                case "tough": return Kind.BigPump;
                default: return Kind.FistPump;                                                      // grunt, electrobot
            }
        }

        bool Bind(UnitView v)
        {
            view = v;
            if (anim && lArm) return true;
            anim = v.GetComponentInChildren<Animator>();
            if (!anim || !anim.isHuman) return false;
            lArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); lFore = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand); rArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            chest = anim.GetBoneTransform(HumanBodyBones.UpperChest); if (!chest) chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            return lArm && lFore && lHand && rArm && head;
        }

        /// <summary>A real order or a fight (formation shuffles of an idle squad do not count).</summary>
        public static bool Busy(ZObject o)
        {
            if (o == null || o.Destroyed || o.AttackObject != null || o.Stunned) return true;
            var lead = o.IsMinion && o.Leader != null ? o.Leader : o;
            return lead.Waypoints.Count > 0;
        }

        void LateUpdate()
        {
            if (kind == Kind.None || !view || view.Obj == null) return;
            if (watchedFlag != null && !IdleAtPole(view, watchedFlag))
            {
                kind = Kind.None;
                enabled = false;
                return;
            }
            if (!counted)
            {
                if (Time.time < t0) return;
                if(view.Dying || view.Obj.Destroyed || (!victory && kind!=Kind.Salute && Fighting(view)))
                { kind=Kind.None; SkippedBusy++; enabled=false; return; }
                counted = true; t0 = Time.time;
                if (kind == Kind.Salute) Salutes++; else Celebrations++;
                if(!silent)CombatAudio.I?.PlayPitched("rob_gesture", view.transform.position + Vector3.up * 2f, kind == Kind.Salute ? 0.2f : 0.26f, 0.25f, view.Obj.Id, Random.Range(0.95f, 1.12f),
                                           "sd_robot_servo_a", "sd_robot_servo_b", "sd_robot_servo_c");
                if(!silent)OzSoundLog.Add("GESTURE", "rob_gesture", "sd_robot_servo", kind.ToString(), 0.22f, view.transform.position);
            }
            float t = (Time.time - t0) * speed;
            bool busy = view.Dying || view.Obj.Destroyed || (!victory && (kind==Kind.Salute?Busy(view.Obj):Fighting(view)));
            if (busy && stopAt < 0f) stopAt = t;
            float w = Mathf.Clamp01(t / 0.22f) * Mathf.Clamp01((dur - t) / 0.3f);
            if (stopAt >= 0f) w *= Mathf.Clamp01(1f - (t - stopAt) / 0.15f);
            if (t >= dur || w <= 0f && stopAt >= 0f) { kind = Kind.None; LastLift = peakLift; Peaks++; enabled=false; return; }
            w = w * w * (3f - 2f * w);
            var right = rArm.position - lArm.position; right.y = 0f;
            if (right.sqrMagnitude < 1e-6f) return;
            float s = right.magnitude; right /= s;
            var up = Vector3.up; var fwd = Vector3.Cross(right, up);
            float L = (lFore.position - lArm.position).magnitude + (lHand.position - lFore.position).magnitude;
            var sh = lArm.position;
            Vector3 goal, hint;
            float ph = t * Mathf.PI * 2f;
            switch (kind)
            {
                case Kind.Salute:
                    goal = head.position + fwd * (0.16f * L) - right * (0.10f * L) + up * (0.04f * L);
                    hint = sh - right * L + fwd * (0.25f * L) + up * (0.05f * L);
                    break;
                case Kind.ArmUp:
                    goal = sh + up * (0.96f * L) - right * (0.14f * L) + fwd * (0.06f * L);
                    hint = sh - right * (0.6f * L) + fwd * (0.3f * L);
                    break;
                case Kind.Wave:
                    goal = sh + up * (0.88f * L) - right * ((0.18f + 0.26f * Mathf.Sin(ph * 1.6f)) * L) + fwd * (0.1f * L);
                    hint = sh - right * (0.8f * L) + fwd * (0.2f * L);
                    break;
                case Kind.BigPump:
                case Kind.FistPump:
                {
                    float hz = kind == Kind.BigPump ? 0.9f : 2.0f;
                    float p = 0.5f - 0.5f * Mathf.Cos(Mathf.Max(0f, t - 0.15f) * Mathf.PI * 2f * hz);
                    var low = sh + up * (0.42f * L) - right * (0.25f * L) + fwd * (0.30f * L);
                    var high = sh + up * (0.95f * L) - right * (0.12f * L) + fwd * (0.08f * L);
                    goal = Vector3.Lerp(low, high, p);
                    hint = sh - right * (0.7f * L) + fwd * (0.25f * L);
                    break;
                }
                default: return;
            }
            if (kind != Kind.Salute && chest)
            {   // celebrations: a little lean back and the chin up
                chest.rotation = Quaternion.AngleAxis(-7f * w, right) * chest.rotation;
                head.rotation = Quaternion.AngleAxis(-9f * w, right) * head.rotation;
            }
            TwoBone(lArm, lFore, lHand, Vector3.Lerp(lHand.position, goal, w), Vector3.Lerp(lFore.position, hint, w));
            peakLift = Mathf.Max(peakLift, (lHand.position.y - sh.y) / Mathf.Max(0.01f, L));
        }

        /// <summary>Analytic two-bone IK: upper a, lower b, end c to target, elbow toward the hint.</summary>
        static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            float la = (b.position - a.position).magnitude, lb = (c.position - b.position).magnitude;
            var at = target - a.position; float d = Mathf.Clamp(at.magnitude, 0.01f, la + lb - 0.001f);
            var dir = at.normalized;
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f), sinA = Mathf.Sqrt(1f - cosA * cosA);
            var hp = hint - a.position; var perp = hp - dir * Vector3.Dot(hp, dir);
            perp = perp.sqrMagnitude < 1e-6f ? Vector3.down : perp.normalized;
            var elbow = a.position + dir * (la * cosA) + perp * (la * sinA);
            a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + dir * d - b.position) * b.rotation;
        }

        // ------------------------------------------------------------------ triggers
        static bool Fighting(UnitView v) => v.Obj.Stunned || v.ReactingAny ||
            (v.Obj.AttackObject!=null && !v.Obj.AttackObject.Destroyed);
        void OnDisable(){kind=Kind.None; watchedFlag=null;}

        // A vehicle can reach the pole a moment before its infantry. Allow only
        // nearby idle allies to acknowledge it. Never touch paths, orders or audio.
        static bool IdleAtPole(UnitView v, ZObject flag)
        {
            if (!v || !v.isActiveAndEnabled) return false;
            var m = v.Obj;
            if (m == null || m.Kind != ZKind.Robot || m.Owner != flag.Owner || m.IsEvilZod || m.IsFortDefender ||
                !ZWorld.FlagInRange(m, flag, m.CenterX, m.CenterY)) return false;
            var leader = m.Leader ?? m;
            return !m.IsMoving && m.Waypoints.Count == 0 && !Busy(m) && !m.DragonAiming && m.KillAt < 0 &&
                leader.Owner == m.Owner && !leader.IsMoving && !Busy(leader) && leader.KillAt < 0 &&
                !v.Dying && !v.OzFarBusy && !v.ReactingAny && !v.AnticActive && !v.Grabbing &&
                Time.time >= v.LastFireAt + .9f && !OpenZEnding.Holds(m.Id);
        }

        static bool EligibleAtPole(UnitView v, ZObject flag)
        {
            if (!IdleAtPole(v, flag) || v.AnticBusyReason() != null) return false;
            var gestures = v.GetComponent<RobotGestures>();
            return !gestures || gestures.kind == Kind.None;
        }

        internal static void OnVehicleCapture(ZGame game, ZObject by, ZObject flag, Team team)
        {
            if (!game || game.World == null || game.World.GameOver || flag == null || by == null ||
                by.Kind != ZKind.Vehicle || by.IsShuttle || team == Team.Neutral || by.Owner != team ||
                flag.Owner != team) return;
            // One event, one squad. Resolve ties by ID even if the view order differs.
            ZObject nearest = null;
            int best = int.MaxValue;
            foreach (var v in game.Views.Values)
            {
                if (!EligibleAtPole(v, flag)) continue;
                var m = v.Obj;
                int dx = m.CenterX - flag.CenterX, dy = m.CenterY - flag.CenterY;
                int distance = dx * dx + dy * dy;
                if (distance > best || (distance == best && nearest != null && m.Id >= nearest.Id)) continue;
                nearest = m;
                best = distance;
            }
            if (nearest == null) return;
            var lead = nearest.Leader ?? nearest;
            void Wave(ZObject m)
            {
                if (m != null && game.Views.TryGetValue(m.Id, out var v) && v && v.Obj == m && EligibleAtPole(v, flag))
                    StartGesture(v, Kind.ArmUp, 0f, false, true, flag);
            }
            Wave(lead);
            foreach (var m in lead.Minions) Wave(m);
        }
        // The squad can keep its order and celebrate in stride. Reserve the
        // spoken response for a safe capture, never interrupt a weapon hit.
        public static void OnFlagCaptured(ZGame game, ZObject by, Vector3? pole=null)
        {
            if (game == null || by == null || by.Kind != ZKind.Robot) return;
            var lead = by.IsMinion && by.Leader != null ? by.Leader : by;
            var W = game.World; bool safe=true; const int R = 12 * 16;
            foreach (var o in W.Objects)
            {
                if (!(o.Kind == ZKind.Robot || o.Kind == ZKind.Vehicle || o.Kind == ZKind.Cannon) || o.Destroyed || o.KillAt >= 0) continue;
                if (o.Owner == lead.Owner || o.Owner == Team.Neutral) continue;
                double dx = o.CenterX - lead.CenterX, dy = o.CenterY - lead.CenterY;
                if (dx * dx + dy * dy <= (double)R * R) { safe=false; break; }
            }
            var k = CelebrationOf(lead.Type); int n = 0;
            var squad = new List<ZObject> { lead }; squad.AddRange(lead.Minions);
            foreach (var m in squad)
                {
                if(!game.Views.TryGetValue(m.Id,out var v) || !v || !v.isActiveAndEnabled ||
                    v.Obj==null || v.Dying || m.Destroyed || m.IsEvilZod || m.KillAt>=0 || Fighting(v))
                { SkippedBusy++; continue; }
                var cheer=v.GetComponent<OpenZCheer>();
                if(!cheer) cheer=v.gameObject.AddComponent<OpenZCheer>();
                if(pole.HasValue)v.StepAroundPole(pole.Value);
                cheer.Begin(v,false,m.Id,true);
                n++;
            }
            if (safe && n > 0 && lead.Owner == game.player) CombatAudio.I?.Voice("celebrate", new[] { "alan_emo_yeah_1", "alan_emo_yeah_2" }, 0.75f, 6f, true);
            Debug.Log($"[OpenZ] gestures: {lead.Type}#{lead.Id} ({lead.Owner}) took a flag: {k} x{n}");
        }
    }

    /// <summary>bundle_exe2_gameplay (18): polls PlayerInput's selection (as AudioDirector does for the selection voice) and lets
    /// every newly selected idle robot salute (at most 6 squads per selection).</summary>
    public class RobotGestureDirector : MonoBehaviour
    {
        ZGame game; PlayerInput input; float lastSel = -10f;
        void Update()
        {
            if (!game) game = ZGame.I; if (!game || game.World == null) return;
            if (!input) input = FindFirstObjectByType<PlayerInput>(); if (!input) return;
            if (input.SelectTime == lastSel || input.SelectTime <= 0f) return;
            lastSel = input.SelectTime;
            if (game.World.GameOver) return;
            int squads = 0;
            foreach (var u in input.Selection)
            {
                if (u == null || u.Kind != ZKind.Robot || u.Owner != game.player || u.IsMinion) continue;
                if (squads >= 6) break;
                var squad = new List<ZObject> { u }; squad.AddRange(u.Minions);
                bool any = false;
                foreach (var m in squad)
                {
                    if (RobotGestures.Busy(m)) { RobotGestures.SkippedBusy++; continue; }
                    if (game.Views.TryGetValue(m.Id, out var v) && RobotGestures.Begin(v, RobotGestures.Kind.Salute, Random.Range(0.05f, 0.22f))) any = true;
                }
                if (any) squads++;
            }
        }
    }
}

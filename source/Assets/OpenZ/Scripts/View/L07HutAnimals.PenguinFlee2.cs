// OpenZ (GPL-3.0)
// View only: no
// rule reads this file; level 7's hut animals never pass here (every hook asks PenCalmHere = Kind.Penguin first).
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// Why the calm penguins (PenguinCalm + PenguinSimple) stood and ignored units, read in the code of exe 202h:
    ///   1 A STOPPED UNIT WAS NO THREAT. RefreshUnits files a robot or vehicle that is not moving under "obs" only; ThreatNear reads moving
    ///     units only. Worse, Walk refuses every point within 1.8 m of such a unit, so a penguin that a robot stopped beside could not take
    ///     a single step (every way out started inside the 1.8 m): it stood there for as long as the robot did.
    ///   2 THE WAY OUT ON A SHORE. StartRun tried 7 lines of 7 m within 90 deg of straight-away; at a shore with the unit coming from inland
    ///     every one of them ends in the water (Walk / PenCalmDry), so it stood IDLE, and the Idle state is alerted again on the very next
    ///     frame: look 0.8-1.4 s, fail, look again, for ever, without a step.
    /// Cure (switch <see cref="PenFlee2"/>; off = exe 202h exactly):
    ///   - any robot or vehicle of any side counts: moving within the old radii (fleeRobot 7 m / fleeVehicle 12 m), STANDING within
    ///     <see cref="PenFlee2StillRobot"/> / <see cref="PenFlee2StillVehicle"/> (guns, as before, are only obstacles);
    ///   - a penguin inside 1.8 m of a standing unit may step AWAY from it (never closer), and a calm penguin's wander or push-apart never
    ///     leads it deeper into a standing unit's flee circle (so it does not walk straight back after a flee);
    ///   - the way out is searched round the full circle: 0, +-30, +-60, +-90, +-120, +-150, 180 deg off straight-away, each at 5, 3.5 and
    ///     2 m; first only on its own ground (within its colony's / igloo's roam), then as far as Walk allows (roam + 6 m). A way counts when
    ///     it is dry and walkable all along (Walk), ends at least 1 m (0.4 x its length for short ones) farther from the nearest robot /
    ///     vehicle / threat than the penguin stands now, never passes closer to a unit than the penguin is (and never within 1.5 m), and its
    ///     end is free of other penguins (PenSepGoalFree, as every calm goal). Of the ways that count, the one whose end is farthest from the
    ///     units plus PenFlee2OpenK (0.5 m) for each of 8 ways onward that stay walkable for 2.5 m wins (no dead end against the water);
    ///     straight-away wins a tie. (Offline: first-found took the birds into the shore corner where the units then trapped them.)
    ///   - no way at all: it stays alert (looking, no turn, no new call) 1.5-2.5 s and tries again from where the units are THEN (calm again
    ///     when none is near any more), instead of the idle that was alerted again on the next frame. The look take is not restarted (it
    ///     holds its last frame), so a cornered penguin does not snap its head every 2 s;
    ///   - a hidden igloo penguin stays inside while a robot / vehicle stands by its door (standing radius + 2 m), so a parked unit does
    ///     not start an out / alert / run home / out loop at the door.
    /// KEPT as they are: the calm alert (looks 0.8-1.4 s, does not turn to the threat), turn on the spot then walk (PenFaceK), the walk pace,
    /// PenSpacing (goal free, step stop, push-apart), the calm idle after a step away, igloo penguins going home.
    /// Counters for the Unity lane (<see cref="PenFlee2Status"/>, also one log line a minute of game time on level 10) run with the switch
    /// on or off, so the two can be compared: overlaps (pairs of penguins closer than 0.45 m, sampled every 0.5 s), turn-backs (a new walk
    /// within 3 s of the last one that heads more than 120 deg the other way), stuck (a walk that moves under 0.1 m in 2 s), skates (a
    /// moving frame with the body more than 60 deg off its way), ignores (a penguin standing within 3 m of a robot / vehicle for more than
    /// 1.5 s at a stretch).
    /// </summary>
    public sealed partial class L07HutAnimals
    {
        public static bool PenFlee2 = true;
        /// <summary>Alert radius (m) of a STANDING robot / vehicle. Not const, so the lane can try other values in Play (the moving radii are 7 / 12 m).</summary>
        public static float PenFlee2StillRobot = 4f, PenFlee2StillVehicle = 6f;
        public const float PenFlee2Pass = 1.5f;
        /// <summary>Proof: ways out taken, of them wider than 90 deg off straight-away, of them off the penguin's own ground; searches that found none;
        /// igloo penguins kept inside because a robot / vehicle stands by their door.</summary>
        public static int PenFlee2Runs, PenFlee2Wide, PenFlee2Out, PenFlee2Fails, PenFlee2HeldIn;
        static readonly float[] PenFlee2Len = { 5f, 3.5f, 2f };
        bool[] penFleeRetry;
        public static float PenFlee2OpenK = 0.5f;

        /// <summary>How open the ground round p is: of 8 ways, how many are walkable for 2.5 m (0..8).</summary>
        int PenFlee2Open(Animal a, Hut h, Vector3 p)
        {
            int n = 0;
            for (int k = 0; k < 8; k++)
            {
                float ang = k * Mathf.PI * 0.25f, c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                if (Walk(a, h, p.x + c * 1.25f, p.z + s * 1.25f) && Walk(a, h, p.x + c * 2.5f, p.z + s * 2.5f)) n++;
            }
            return n;
        }
        readonly List<Vector3> penStill = new List<Vector3>(); readonly List<bool> penStillVeh = new List<bool>();   // standing robots / vehicles (RefreshUnits)

        bool PenFlee2Here(Animal a) => PenFlee2 && PenCalmHere(a);

        /// <summary>Step: the nearest unit that alerts a calm penguin: moving within 7 / 12 m (ThreatNear), standing within 4 / 6 m.</summary>
        bool PenFlee2Near(Animal a, out Vector3 at)
        {
            // a fresh alert test (Walk / Look / Idle, never the retry Alert): a retry left over from an Alert the penguin left another way
            // (igloo bird sent home, proof calls) must not turn the next alert (a blast or shot) into a unit re-check that calms it down
            if (penFleeRetry != null && a.idx < penFleeRetry.Length) penFleeRetry[a.idx] = false;
            bool hit = ThreatNear(a.pos, out at);
            float best = hit ? Flat(at, a.pos) : float.MaxValue;
            for (int i = 0; i < penStill.Count; i++)
            {
                float d = Flat(penStill[i], a.pos), r = penStillVeh[i] ? PenFlee2StillVehicle : PenFlee2StillRobot;
                if (d < r * r && d < best) { best = d; at = penStill[i]; hit = true; }
            }
            return hit;
        }

        /// <summary>Walk, for a calm penguin: the 1.8 m keep-off round a standing unit or gun lets it step away (never closer); outside a flee
        /// (its search runs in Alert, the way itself in Run) it never steps deeper into a standing robot's / vehicle's flee circle.</summary>
        bool PenFlee2Keep(Animal a, float x, float z)
        {
            var p = new Vector3(x, 0f, z);
            for (int i = 0; i < obs.Count; i++) { float d = Flat(obs[i], p); if (d < 1.8f * 1.8f && d <= Flat(obs[i], a.pos)) return false; }
            if (a.st == St.Run || a.st == St.Alert) return true;   // a way out is checked by PenFlee2Run (farther from every unit at its end, never past one)
            for (int i = 0; i < penStill.Count; i++)
            {
                float d = Flat(penStill[i], p), r = penStillVeh[i] ? PenFlee2StillVehicle : PenFlee2StillRobot;
                if (d < r * r && d < Flat(penStill[i], a.pos)) return false;
            }
            return true;
        }

        /// <summary>Distance (m) from p to the nearest robot / vehicle (moving or standing) or to the threat point.</summary>
        float PenFlee2Clear(Animal a, Vector3 p)
        {
            float best = Flat(a.threat, p);
            for (int i = 0; i < unitPos.Count; i++) best = Mathf.Min(best, Flat(unitPos[i], p));
            for (int i = 0; i < penStill.Count; i++) best = Mathf.Min(best, Flat(penStill[i], p));
            return Mathf.Sqrt(best);
        }

        static float PenFlee2Seg(Vector3 u, Vector3 p, Vector3 q)
        {
            float dx = q.x - p.x, dz = q.z - p.z, l2 = dx * dx + dz * dz;
            float t = l2 > 1e-6f ? Mathf.Clamp01(((u.x - p.x) * dx + (u.z - p.z) * dz) / l2) : 0f;
            float ex = p.x + dx * t - u.x, ez = p.z + dz * t - u.z;
            return Mathf.Sqrt(ex * ex + ez * ez);
        }

        static bool PenFlee2Closer(Vector3 u, Vector3 p, Vector3 q)
        {
            float start = Mathf.Sqrt(Flat(u, p));
            return PenFlee2Seg(u, p, q) < Mathf.Min(PenFlee2Pass, start - 0.05f);
        }

        /// <summary>The line p -> q passes closer to a unit (or the threat point) than p is, or within 1.5 m of one.</summary>
        bool PenFlee2Crosses(Animal a, Vector3 p, Vector3 q)
        {
            if (PenFlee2Closer(a.threat, p, q)) return true;
            for (int i = 0; i < unitPos.Count; i++) if (PenFlee2Closer(unitPos[i], p, q)) return true;
            for (int i = 0; i < penStill.Count; i++) if (PenFlee2Closer(penStill[i], p, q)) return true;
            return false;
        }

        /// <summary>StartRun for a calm penguin: the way out, searched round the full circle, own ground first. Always handles the penguin.</summary>
        void PenFlee2Run(Animal a, Hut h)
        {
            if (penFleeRetry == null || penFleeRetry.Length != all.Count) penFleeRetry = new bool[all.Count];
            if (penFleeRetry[a.idx])
            {   // a try again after "none found": the units have moved on; flee the nearest one now, or calm down if none is near any more
                penFleeRetry[a.idx] = false;
                if (!PenFlee2Near(a, out var th)) { PenCalmIdle(a, false); return; }
                a.threat = th;
            }
            var away = a.pos - a.threat; away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            float c0 = PenFlee2Clear(a, a.pos), roam = PenRoam(a);
            a.leg = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                float bestScore = float.MinValue; Vector3 best = a.pos; int bestK = 0;
                for (int k = 0; k < 12; k++)
                {
                    var dir = Quaternion.Euler(0f, (k % 2 == 1 ? 1 : -1) * ((k + 1) / 2) * 30f, 0f) * away;   // 0, +30, -30, ... +-150, 180
                    for (int li = 0; li < PenFlee2Len.Length; li++)
                    {
                        float len = PenFlee2Len[li]; var g = a.pos + dir * len;
                        if (pass == 0 && Flat(g, h.pos) > roam * roam) continue;
                        float clear = PenFlee2Clear(a, g);
                        if (clear < c0 + Mathf.Min(1f, 0.4f * len)) continue;
                        if (PenFlee2Crosses(a, a.pos, g)) continue;
                        if (PenSpacing && !PenSepGoalFree(a, g)) continue;
                        if (!WalkLine(a, h, a.pos, g)) continue;
                        // the farther from the units and the more open ground round the end (no dead end at the water), the better; straight away wins a tie
                        float score = clear + PenFlee2OpenK * PenFlee2Open(a, h, g) - 0.01f * ((k + 1) / 2);
                        if (score > bestScore) { bestScore = score; best = g; bestK = k; }
                    }
                }
                if (bestScore == float.MinValue) continue;
                a.goal = best; Set(a, St.Run); PenFlee2Runs++;
                if (bestK >= 7) PenFlee2Wide++;
                if (pass == 1) PenFlee2Out++;
                return;
            }
            PenFlee2Fails++; penFleeRetry[a.idx] = true;   // stays looking (no turn, no call), then tries again
            // already looking: keep the look take running (it plays once and holds its last frame), only the wait starts again; a new
            // Set would put the take back to its first frame with a 0.18 s blend every 1.5-2.5 s (a head snap: his B2 "no jitter")
            if (a.st == St.Alert) { a.t = 0f; a.dur = Rf(a.rng, 1.5f, 2.5f); }
            else Set(a, St.Alert, Rf(a.rng, 1.5f, 2.5f));
        }

        /// <summary>Hidden igloo penguin (not a colony): stays inside while a robot / vehicle STANDS within its standing alert radius + 2 m of
        /// the door (the come-out gate of 202h reads moving units only, so a unit parked by an igloo would start an out / alert / run home /
        /// out loop at the door). Same wait as the 202h gate.</summary>
        bool PenFlee2HoldIn(Animal a, Hut h)
        {
            if (!PenFlee2Here(a) || h.colony) return false;
            for (int i = 0; i < penStill.Count; i++)
            {
                float r = (penStillVeh[i] ? PenFlee2StillVehicle : PenFlee2StillRobot) + 2f;
                if (Flat(penStill[i], h.door) < r * r) { PenFlee2HeldIn++; return true; }
            }
            return false;
        }

        // ------------------------------------------------------------------ counters for the Unity lane (read only: change nothing)
        public static int PenWatchSamples, PenWatchOverlaps, PenWatchTurnBacks, PenWatchStuck, PenWatchSkates, PenWatchIgnores;
        St[] pwSt; float[] pwHead, pwEnd, pwStill, pwNear; Vector3[] pwPos; bool[] pwStuck, pwIgn; float pwSample, pwLog; bool pwSaid;

        // These comparisons feed the penguin diagnostic log only. Keep both
        // editor and development instrumentation while omitting its release call.
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void PenFlee2Watch(float dt)
        {
            if (penWater == null || dt <= 0f) return;   // level 10 only (PenguinSetup ran)
            int n = all.Count;
            if (pwSt == null || pwSt.Length != n)
            {
                pwSt = new St[n]; pwHead = new float[n]; pwEnd = new float[n]; pwStill = new float[n]; pwNear = new float[n]; pwPos = new Vector3[n]; pwStuck = new bool[n]; pwIgn = new bool[n];
                for (int i = 0; i < n; i++) { pwSt[i] = all[i].st; pwPos[i] = all[i].pos; pwEnd[i] = -99f; }
                PenWatchSamples = PenWatchOverlaps = PenWatchTurnBacks = PenWatchStuck = PenWatchSkates = PenWatchIgnores = 0;
                PenFlee2Runs = PenFlee2Wide = PenFlee2Out = PenFlee2Fails = PenFlee2HeldIn = 0;
            }
            if (!pwSaid) { pwSaid = true; Debug.Log($"[OpenZ] L10 penguins flee2 (kit l10_penguin_flee2): {(PenFlee2 ? "on" : "off")}, moving units {fleeRobot:F0} / {fleeVehicle:F0} m, standing {PenFlee2StillRobot:F0} / {PenFlee2StillVehicle:F0} m, way out round the full circle"); }
            for (int i = 0; i < n; i++)
            {
                var a = all[i]; if (a.kind != Kind.Penguin) continue;
                bool moving = a.st == St.Walk || a.st == St.Run, was = pwSt[i] == St.Walk || pwSt[i] == St.Run;
                if (moving && !was)
                {
                    var to = a.goal - a.pos; to.y = 0f;
                    if (to.sqrMagnitude > 0.01f)
                    {
                        float head = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                        if (clock - pwEnd[i] < 3f && Mathf.Abs(Mathf.DeltaAngle(head, pwHead[i])) > 120f) PenWatchTurnBacks++;
                        pwHead[i] = head;
                    }
                    pwStill[i] = 0f; pwStuck[i] = false;
                }
                if (!moving && was) pwEnd[i] = clock;
                var step = a.pos - pwPos[i]; step.y = 0f; float m = step.magnitude;
                if (moving)
                {
                    if (m > 0.05f * dt && Mathf.Abs(Mathf.DeltaAngle(a.drawYaw, Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg)) > 60f) PenWatchSkates++;
                    pwStill[i] = m < 0.05f * dt ? pwStill[i] + dt : Mathf.Max(0f, pwStill[i] - dt);
                    if (pwStill[i] > 2f && !pwStuck[i]) { pwStuck[i] = true; PenWatchStuck++; }
                }
                bool stand = a.st == St.Idle || a.st == St.Look || a.st == St.Alert, near = false;
                if (stand)
                {
                    for (int u = 0; u < unitPos.Count && !near; u++) near = Flat(unitPos[u], a.pos) < 9f;
                    for (int u = 0; u < penStill.Count && !near; u++) near = Flat(penStill[u], a.pos) < 9f;
                }
                pwNear[i] = near ? pwNear[i] + dt : 0f;
                if (pwNear[i] > 1.5f) { if (!pwIgn[i]) { pwIgn[i] = true; PenWatchIgnores++; } } else if (!near) pwIgn[i] = false;
                pwSt[i] = a.st; pwPos[i] = a.pos;
            }
            pwSample -= dt;
            if (pwSample <= 0f)
            {
                pwSample = 0.5f; PenWatchSamples++;
                for (int i = 0; i < n; i++)
                {
                    var a = all[i]; if (a.kind != Kind.Penguin || !PenWatchShown(a)) continue;
                    for (int j = i + 1; j < n; j++) { var b = all[j]; if (b.kind == Kind.Penguin && PenWatchShown(b) && Flat(a.pos, b.pos) < 0.45f * 0.45f) PenWatchOverlaps++; }
                }
            }
            pwLog += dt;
            if (pwLog >= 60f) { pwLog = 0f; Debug.Log(PenFlee2Status()); }
        }

        static bool PenWatchShown(Animal a) => a.st != St.Hidden && a.st != St.Gone && a.st != St.Under && a.st != St.Die;

        public static string PenFlee2Status() => $"[L10 penguins flee2] switch {(PenFlee2 ? "on" : "off")}: ways out {PenFlee2Runs} (wider than 90 deg {PenFlee2Wide}, off own ground {PenFlee2Out}), none found {PenFlee2Fails}, igloo waits held in {PenFlee2HeldIn} | watch: samples {PenWatchSamples}, overlaps {PenWatchOverlaps}, turn-backs {PenWatchTurnBacks}, stuck {PenWatchStuck}, skates {PenWatchSkates}, ignores {PenWatchIgnores}";
    }
}

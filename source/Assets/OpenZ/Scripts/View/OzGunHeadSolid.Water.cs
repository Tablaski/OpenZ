// OpenZ (GPL-3.0) - 1.6, kit fx16_gun_head_solid_fix1 (tracker N93, round 2 after the check exe of 7 Dec): a thrown gun head that meets open
// water sinks (level 10: it is gone), a head at an ice edge whose centre is over open water tips in. View only: nothing under Scripts/Sim.
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// What the check exe showed: (1) a head thrown into open water went to the shared water rule (OzWaterLanding), which holds a medium or large
    /// piece floating with 60 % of its height under the surface, or on the bed where that is nearer. On level 10 the walk surface under the open
    /// water lies a few centimetres under the water sheet (-0.19 against -0.20), so the head sat on it half out of the water "like on a shelf",
    /// and the rule then drew round it, every frame it held it, the water shader's contact foam (OpenZWaterContact.hlsl: broken flecks on one
    /// side of its waterline outline: the white dashed arc) and every 1.8-3.2 s a lap stamp. (2) round 1's ground counted that walk surface
    /// under the water as support, so a head at an ice edge could lie with its lowest point, or its centre, over open water.
    /// <para>Now (<see cref="WaterOn"/>), for the heads of <see cref="Types"/> only:</para>
    /// <list type="bullet">
    /// <item>the ground a head rests on (<see cref="Ground"/>) is the ice top where level 10 ice holds, the BED under open water (level 10: the
    /// map's drawn open water, by the shore picture OzL10Shores16.LandAt, else its tile, is <see cref="DeepBedM"/> deep: its drawn lake bed lies
    /// 1.4 m and more down and the water there is opaque), else ZGame.GroundY. Nothing over open water holds it up.</item>
    /// <item>landing spot over open water: the arc ends with its lowest point on the surface in its stable pose; the shared splash of its size
    /// (OzWaterLanding.Splash: droplets, the 1.5 landing stamp in the water itself (OzWaterBlast.Landing), the splash sound of its size); then it
    /// sinks in <see cref="SinkSeconds"/> with a fading roll, bubbles at the surface for <see cref="BubblesFor"/> s (the level 10 hull's own
    /// bubbles and its "l10_ice_bubbles" sound where the level has it). Level 10: it goes down to the deep bed and is gone (its renderers off).
    /// Elsewhere it lies on the real bed (seen only where the water is shallow). The water rule never holds it: no contact foam, no laps.</item>
    /// <item>a head that landed at an ice edge or a bank: when its centre of mass is over open water, or not over its contacts, it tips in: the
    /// existing landing clang and dust where it hits, then in <see cref="TipInSeconds"/> it falls over the edge by <see cref="TipInDeg"/> into the
    /// nearest open water along the way it leans (else the nearest within 4 m) and takes the open-water way above. Else it stays as round 1 laid it.</item>
    /// </list>
    /// Log: "[OpenZ N93] head into water ..." (water height, bed, depth, tipped in or not, sunk to, gone or on the bed). Switch <see cref="WaterOn"/>
    /// (false = round 1 exactly).
    /// </summary>
    public static partial class OzGunHeadSolid
    {
        public static bool WaterOn = true;
        /// <summary>Level 10 open water's depth for a head (m), how far under the surface its top at least ends there (m), the sink (s),
        /// the tip over an edge (s, deg), how long bubbles rise (s).</summary>
        public static float DeepBedM = 3.2f, GoneUnderM = 0.5f, SinkSeconds = 2.2f, TipInSeconds = 0.45f, TipInDeg = 35f, BubblesFor = 3.5f;
        /// <summary>Counters (look / log): heads planned into water, tipped in at an edge, sunk and gone, lying on a shallow bed; the last one in words.</summary>
        public static int WaterPlans, TipIns, Gone, OnBed, NoWaterNear, ToLava;
        /// <summary>Check aid, never saved: the turn about the vertical (deg) of the next heads' rest pose; -1 = the random draw (default).</summary>
        public static float TestYawDeg = -1f;
        public static string LastWater = "-";

        /// <summary>A head's way into the water, planned at the throw (or at an edge, from its rest plan).</summary>
        public sealed class WaterPlan
        {
            public RestPlan plan; public Quaternion rot, edgeRot; public Vector3 spot, entry, edgeAt; public float wy, bed, targetY, topRel, lowRel;
            public bool tipIn, gone, l10;
        }

        /// <summary>Level 10: open water drawn at p (no holding ice; the shore picture says water, else the map tile is open water).</summary>
        public static bool L10Water(Vector3 p)
        {
            if (!OzL10IceView.I || IceHolds(p)) return false;
            float la = OzL10Shores16.LandAt(p.x, p.z);
            if (!float.IsNaN(la)) return la < 0f;
            var g = ZGame.I; if (!g || g.World == null || g.World.Map == null || !g.World.Map.HasIce) return false;
            int k = g.World.Map.IceKind(Mathf.FloorToInt(p.x * 0.5f), Mathf.FloorToInt(-p.z * 0.5f));
            return k != 0;                                                                                        // 1 open water; 2 / 3 here = ice that broke
        }

        /// <summary>Open water at p: its surface and the bed a head can rest on. Lava is never this (its own rules); level 10 ice that holds is not.</summary>
        public static bool WaterAt(Vector3 p, out float wy, out float bed)
        {
            wy = bed = 0f;
            var g = ZGame.I; if (!g || OzLava.SurfaceAt(p, out _) || IceHolds(p)) return false;
            if (L10Water(p))
            {
                if (!OzWaterLanding.OpenWaterAt(p, float.MinValue, out wy)) wy = OzL10IceView.IceTop;              // the drawn water's height (else the ice line)
                bed = wy - DeepBedM; return true;
            }
            float gy = g.GroundY(p.x, p.z);
            if (OzWaterLanding.OpenWaterAt(p, gy, out wy)) { bed = gy; return true; }
            return false;
        }

        /// <summary>Ground: the ice top where level 10 ice holds, the bed under open water, else ZGame.GroundY.</summary>
        /// <summary>The plan's ground probes, cached in 1 cm cells for the frame of the plan only (review 7 Dec: the tip loop asked up to 70,000
        /// probes in the throw frame on bumps or at an edge; with the cache at most about 17,000 are made, the median 20-1,700: gatling\data\test_cache.json).</summary>
        static readonly Dictionary<long, float> planGround = new Dictionary<long, float>(4096);
        static int planGroundFrame = -1;
        public static int PlanProbes, PlanProbesMade;
        internal static void PlanCacheBegin() { planGround.Clear(); planGroundFrame = Time.frameCount; PlanProbes = PlanProbesMade = 0; }

        static float GroundW(float x, float z)
        {
            if (planGroundFrame == Time.frameCount)
            {
                PlanProbes++;
                long key = ((long)Mathf.FloorToInt(x * 100f) << 32) ^ (uint)Mathf.FloorToInt(z * 100f);
                if (planGround.TryGetValue(key, out float hit)) return hit;
                PlanProbesMade++; float v = GroundWExact(x, z); planGround[key] = v; return v;
            }
            return GroundWExact(x, z);
        }

        static float GroundWExact(float x, float z)
        {
            var g = ZGame.I; float y = g ? g.GroundY(x, z) : 0f; var p = new Vector3(x, 0f, z);
            if (OzL10IceView.I && OzL10IceWalk.Solid(p)) return Mathf.Max(y, OzL10IceView.IceTop);
            if (OzLava.SurfaceAt(p, out float lava)) return lava - DeepBedM;                                             // lava holds nothing up either (its own rule melts what comes in)
            if (WaterAt(p, out _, out float bed)) return bed;
            return y;
        }

        /// <summary>The way into the water at `spot` in pose `rot`: the arc's end with its lowest point on the surface, the sink's end.</summary>
        internal static WaterPlan Into(RestPlan plan, Vector3 spot, Quaternion rot, float wy, float bed)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in plan.pts) { float y = (rot * p).y; if (y < lo) lo = y; if (y > hi) hi = y; }
            var w = new WaterPlan { plan = plan, rot = rot, spot = spot, wy = wy, bed = bed, lowRel = lo, topRel = hi, l10 = L10Water(spot) };
            w.entry = new Vector3(spot.x, wy - lo, spot.z);
            if (w.l10) { w.targetY = Mathf.Min(bed - lo, wy - GoneUnderM - hi); w.gone = true; }                    // level 10: down to the deep bed, its top GoneUnderM under at least: out of sight
            else { w.targetY = Mathf.Min(w.entry.y, Fit(plan.pts, spot, rot)); w.gone = false; }                    // elsewhere: on the real bed (and what it leans on)
            return w;
        }

        /// <summary>The nearest open water from `from` along `dir` (quarter-metre steps to 4 m), else in 8 directions within 4 m; false = none.</summary>
        internal static bool WaterNear(Vector3 from, Vector3 dir, out Vector3 at, out float wy, out float bed)
        {
            at = from; wy = bed = 0f; dir.y = 0f;
            if (dir.sqrMagnitude > 1e-6f)
            {
                dir.Normalize();
                for (float s = 0f; s <= 4f; s += 0.25f) { at = from + dir * s; if (WaterAt(at, out wy, out bed)) return true; }
            }
            for (float s = 0.25f; s <= 4f; s += 0.25f)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI * 0.25f; at = from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * s;
                    if (WaterAt(at, out wy, out bed)) return true;
                }
            return false;
        }

        /// <summary>The log's gap: of every drawn vertex within 0.5 m of its lowest, the one nearest its support (open water is no support).</summary>
        internal static void NearestSupport(Transform piece, ref float y, ref Vector3 at, ref float g)
        {
            float low = y, best = y - g;
            foreach (var r in piece.GetComponentsInChildren<MeshRenderer>())
            {
                if (!Body(r) || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var M = r.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var w = M.MultiplyPoint3x4(v); if (w.y > low + 0.5f) continue;
                    float gg = Ground(w.x, w.z); if (w.y - gg < best) { best = w.y - gg; y = w.y; at = w; g = gg; }
                }
            }
        }

        /// <summary>Lava (level 7) at p.</summary>
        public static bool LavaAt(Vector3 p) => OzLava.SurfaceAt(p, out _);

        /// <summary>Lava from `from` along `dir` within 4 m, else in 8 directions within 4 m.</summary>
        internal static bool LavaNear(Vector3 from, Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-6f) { dir.Normalize(); for (float s = 0f; s <= 4f; s += 0.25f) if (LavaAt(from + dir * s)) return true; }
            for (float s = 0.25f; s <= 4f; s += 0.25f)
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI * 0.25f; if (LavaAt(from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * s)) return true; }
            return false;
        }

        internal static void ReportWater(Transform piece, WaterPlan w, ZObject unit, bool done)
        {
            var g = ZGame.I;
            LastWater = $"head into water {unit?.Type}#{unit?.Id} {(g ? g.level : "-")}: water y {w.wy:F3}, bed {w.bed:F3} ({(w.l10 ? "level 10 open water, deep" : "the ground under the water")}), at ({w.spot.x:F2}, {w.spot.z:F2})" +
                        $"{(w.tipIn ? $", tipped in from the edge at ({w.edgeAt.x:F2}, {w.edgeAt.z:F2})" : "")}; sank to y {piece.position.y:F3} in {SinkSeconds:F1} s, its top {w.wy - (piece.position.y + w.topRel):+0.00;-0.00} m under the surface, " +
                        $"{(w.gone ? "gone (renderers off)" : "lies on the bed")}{(done ? "" : " (not finished)")}; throw frame: copies {LastSwapMs:F2} ms, plan {LastPlanMs:F2} ms";
            if (LogRest) Debug.Log("[OpenZ N93] " + LastWater);
        }
    }

    /// <summary>A gun head going into open water (OzGunHeadSolid.WaterOn): tip over the edge (when it landed at one), the splash, the sink, bubbles;
    /// gone on level 10, on the bed elsewhere. Waits while the game is paused.</summary>
    public sealed class OzGunHeadSink : MonoBehaviour
    {
        internal OzGunHeadSolid.WaterPlan w; internal UnitView owner; internal ZObject unit;
        Vector3 vel, rollAxis; float t, nextBubble = 0.9f; int phase; bool bubbleSound;

        internal void Begin(Vector3 velocity)
        {
            vel = velocity; t = 0f;
            var h = new Vector3(vel.x, 0f, vel.z); rollAxis = h.sqrMagnitude > 0.01f ? h.normalized : Vector3.forward;
            if (w.tipIn) { phase = 0; transform.SetPositionAndRotation(w.edgeAt, w.edgeRot); }
            else { transform.SetPositionAndRotation(w.entry, w.rot); Splash(); }
        }

        void Splash()
        {
            var at = new Vector3(w.spot.x, w.wy, w.spot.z);
            var size = OzWaterLanding.SizeOf(transform);
            OzWaterLanding.Splash(at, size, "gun head", Mathf.Max(2.5f, vel.magnitude), false, transform.GetInstanceID(), null);
            if (OzGunHeadSolid.LogRest) Debug.Log($"[OpenZ N93] head splash {unit?.Type}#{unit?.Id} at ({at.x:F2}, {at.y:F3}, {at.z:F2}), game time {Time.time:F2}, {(w.tipIn ? "tipped in from the edge" : "straight in")}, size {size}");
            OzGunHeadSolid.ToWater++;
            phase = 1; t = 0f; nextBubble = 0.9f;
        }

        void Update()
        {
            var g = ZGame.I; float dt = g && g.paused ? 0f : Time.deltaTime;
            if (dt <= 0f || phase >= 3) return;
            t += dt;
            if (phase == 0)
            {   // over the edge: it falls faster and faster, its top toward the water
                float k = Mathf.Clamp01(t / OzGunHeadSolid.TipInSeconds), e = k * k;
                transform.SetPositionAndRotation(Vector3.Lerp(w.edgeAt, w.entry, e), Quaternion.Slerp(w.edgeRot, w.rot, e));
                if (k >= 1f) Splash();
                return;
            }
            if (phase == 1)
            {
                float k = Mathf.Clamp01(t / OzGunHeadSolid.SinkSeconds), fall = k * k * (3f - 2f * k);
                float roll = 5f * Mathf.Sin(t * 3.1f) * (1f - k);
                transform.SetPositionAndRotation(new Vector3(w.spot.x, Mathf.Lerp(w.entry.y, w.targetY, fall), w.spot.z), Quaternion.AngleAxis(roll, rollAxis) * w.rot);
                Bubbles();
                if (k < 1f) return;
                transform.SetPositionAndRotation(new Vector3(w.spot.x, w.targetY, w.spot.z), w.rot);
                if (w.gone)
                {
                    if (owner) owner.HeadRemoved("sank out of sight in open water (OzGunHeadSink, renderers off)");   // 1.6 kit fx16_gun_head_solid_fix2 (N93 round 3): the log line
                    foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
                    OzGunHeadSolid.Gone++;
                }
                else OzGunHeadSolid.OnBed++;
                OzGunHeadSolid.ReportWater(transform, w, unit, true);
                phase = w.gone ? 2 : 3;
                return;
            }
            Bubbles();
            if (t > OzGunHeadSolid.BubblesFor) phase = 3;
        }

        void Bubbles()
        {
            if (!w.gone || t >= OzGunHeadSolid.BubblesFor || t < nextBubble) return;
            nextBubble = t + Random.Range(0.12f, 0.3f);
            var j = Random.insideUnitSphere * 0.7f; j.y = 0f;
            OzWaterSplash.Drops(new Vector3(w.spot.x, w.wy + 0.02f, w.spot.z) + j, 0.12f, 2, new Color(0.7f, 0.82f, 0.88f));    // the level 10 hull's bubbles (OzL10IceView.SinkStep)
            if (!bubbleSound && w.l10)
            {
                bubbleSound = true; var ad = AudioDirector.I;
                if (ad && AudioDirector.Has("l10_ice_bubbles")) ad.Play("l10_ice_bubbles", new Vector3(w.spot.x, w.wy, w.spot.z), -1, 0.8f, 1f);
            }
        }
    }

    public partial class UnitView
    {
        OzGunHeadSolid.WaterPlan headWater;

        /// <summary>UpdateToss, the landing frame: this head goes into the water by its own way (the water rule is not asked, no clang on water).</summary>
        bool HeadSolidWet() => headWater != null && OzGunHeadSolid.On && OzGunHeadSolid.WaterOn;

        /// <summary>HeadAimRest: the landing spot is open water: the pose from its own shape, the arc's end with its lowest point on the surface.</summary>
        bool HeadWaterAim()
        {
            if (!OzGunHeadSolid.WaterAt(tossTo, out float wy, out float bed)) return false;
            var plan = OzGunHeadSolid.Plan(tossed, tossTo, Obj);
            if (plan == null) return false;
            var w = OzGunHeadSolid.Into(plan, new Vector3(tossTo.x, 0f, tossTo.z), plan.rot, wy, bed);
            tossEaseRest = w.rot; tossRestPicked = true; tossTo = w.entry;
            LastTossAimMove = tossAimMove = 0f; TossAimed++;
            headWater = w; headPlan = null; OzGunHeadSolid.WaterPlans++;
            return true;
        }

        /// <summary>HeadAimRest, after round 1's plan on ice or ground: the edge rule. Its centre over open water, or not over its contacts: it will tip in.</summary>
        void HeadEdgeRule(OzGunHeadSolid.RestPlan plan)
        {
            if (plan == null) return;
            var comW = plan.at + plan.rot * plan.com;
            var lean = comW - plan.at; lean.y = 0f;
            if (OzGunHeadSolid.LavaAt(comW) || OzGunHeadSolid.LavaAt(plan.at)) { HeadToLavaRule(); return; }                        // its middle over lava: the lava rule
            bool overWater = OzGunHeadSolid.WaterAt(comW, out _, out _);
            if (!overWater && plan.margin >= 0f) return;                                                             // its support holds it: it stays
            if (!OzGunHeadSolid.WaterNear(comW, lean, out var spot, out float wy, out float bed))
            {
                if (OzGunHeadSolid.LavaNear(comW, lean)) { HeadToLavaRule(); return; }                                    // it tips toward lava: the lava rule
                OzGunHeadSolid.NoWaterNear++; return;                                                                    // nowhere to go: it stays (logged by its rest line)
            }
            var dir = spot - plan.at; dir.y = 0f; if (dir.sqrMagnitude < 1e-6f) dir = lean; if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            var rot = Quaternion.AngleAxis(OzGunHeadSolid.TipInDeg, Vector3.Cross(Vector3.up, dir.normalized)) * plan.rot;   // its top falls toward the water
            var w = OzGunHeadSolid.Into(plan, new Vector3(spot.x, 0f, spot.z), rot, wy, bed);
            w.tipIn = true; w.edgeAt = plan.at; w.edgeRot = plan.rot;
            headWater = w; headPlan = null; OzGunHeadSolid.TipIns++;
        }

        /// <summary>Level 7: a head whose middle is over lava (or that tips toward it) lands as before this kit: the heavy landing, then the shared
        /// water / lava rule (OzWaterLanding.Enter: its middle, its pivot, its edge) takes it into the lava melt (OzLavaMelt). Its arc and pose
        /// stay as planned; its meshes stay solid.</summary>
        void HeadToLavaRule()
        {
            headPlan = null; headWater = null; OzGunHeadSolid.ToLava++;
            if (OzGunHeadSolid.LogRest) Debug.Log($"[OpenZ N93] head to the lava rule {Obj?.Type}#{Obj?.Id}: its middle over lava or it leans into it; the shared rule takes it at the landing");
        }

        /// <summary>HeadSolidLanding, first: a head planned into the water starts its way in (at an edge: the clang and dust where it hits first).</summary>
        bool HeadWaterLanding(Vector3 p)
        {
            if (!HeadSolidWet() || !tossed) return false;
            float T = Mathf.Max(0.1f, tossDur);
            var vel = new Vector3((tossTo.x - tossFrom.x) / T, (tossTo.y - tossFrom.y - 4f * tossApex) / T, (tossTo.z - tossFrom.z) / T);
            var old = tossed.GetComponent<OzHeavyLanding>(); if (old) Destroy(old);
            var s = tossed.GetComponent<OzGunHeadSink>(); if (!s) s = tossed.gameObject.AddComponent<OzGunHeadSink>();
            s.w = headWater; s.owner = this; s.unit = Obj;
            if (headWater.tipIn) TossLanded(TossDustAt(p));
            s.Begin(vel);
            return true;
        }
    }
}

using UnityEngine;

namespace OpenZ
{

    /// <summary>
    /// The arcs that crawl over a stunned
    /// (or jolted, or just zapped-dead) unit. Before: 3-6 arcs of 9 points (8 straight pieces with hard corners) 0.2-0.36 m WIDE in
    /// world metres (a thick white band once zoomed in, a blur from the RTS camera), between points on one box round the whole model,
    /// bowed out by 22 % of their length (lines in the air, wider than the ship). Now:
    /// <list type="bullet">
    /// <item>FITTED: the end points are on the unit's own parts (<see cref="OzStunHull"/>), chosen on the side the camera sees, 0.18-0.85
    /// of the unit's half size apart (a jeep's arcs short, the shuttle's long, at most 2.2 m; robots at most 1 m), never straight
    /// through the body (end normals more than ~95 degrees apart are refused); the arc follows the skin: its sideways crackle lies
    /// ALONG the surface, the outward part is a third of that, plus the curvature's own sag (chord / 2 x tan(angle / 4)) and 2.5 cm,
    /// so it hugs a round hull instead of cutting through it or standing off it.</item>
    /// <item>FINE: 33 points per arc (5 levels of midpoint displacement, roughness 0.55: big kinks and fine crackle), 0-2 forked
    /// branches (9 points), a new shape every 50 ms (3 frames at 60 fps; seeded: id x arc x tick), the end points jump every
    /// 0.07-0.18 s, one shape in eight is skipped (a dark flicker), the strength wavers; line width in SCREEN terms: the core ribbon
    /// is 4 px (or 2.2 cm, whichever is wider) with a ~1.35 px white-hot core, the branches 3 px: crisp at every zoom.</item>
    /// <item>GLOW kept: a soft wide blue aura under every arc (7 px or 14 cm, the bloom picks it up), small contact sparks (5 px glows)
    /// where an arc touches the hull; the hull's own cyan emission, the flickering blue light, the dripping sparks and the timer ring
    /// stay as they were (OpenZElectroFx.StunFx). At night the core x0.72 and the aura x0.6 (dark ground: no white blob).</item>
    /// <item>CHEAP: fixed buffers (static, one stunned unit drawn at a time), no allocation per frame; the arcs go into the one
    /// ElectroArcs mesh (one draw call for every electric effect).</item>
    /// </list>
    /// View only: its own xorshift (ElectroBoltShape.Rng), never UnityEngine.Random for shapes, never the sim's random.
    /// </summary>
    public sealed class OzStunArcs
    {
        public const int MaxArcs = 16;
        const int Levels = 5, N = (1 << Levels) + 1, BLevels = 3, BN = (1 << BLevels) + 1;
        struct Arc { public int a, b; public float until, str; public uint seed; }
        readonly Arc[] arcs = new Arc[MaxArcs];

        // ---- the look (linear HDR; set on the numbers of the old stun arc: core 7 / glow 1.4, Ice; bolt aura: Glow colour)
        // check round: CorePx 2.2 -> 4 and CoreShare 0.42 -> 0.6 (the bright core stays ~1.35 px wide: 0.56 x share x width). A 2.2 px
        // ribbon with a 0.42 Gaussian core put the core BETWEEN pixel centres along most of the arc (brightness 0.5 .. 6.5 from pixel
        // to pixel: a dotted, aliased line); at 4 px the nearest pixel centre is always inside the core (0.7 .. 1.0). Branches 1.5 -> 3 px.
        // fix round after exe 20 (lead: "so thin and so white that on the snow they are almost invisible ... THE GLOW IS GONE"): an
        // additive white line cannot show on white snow (white + white = white) and a 1.35 px core gives the bloom almost nothing.
        // Now: the core ribbon 4 -> 7 px with share 0.64 (white-hot core FWHM 0.561 x 0.64 x 7 = 2.5 px at 1080p, the same on screen
        // from 35 to 100 m: CoreWorld 0.035 m only wins below ~12 m), core 6.5 -> 9, its own edge glow 2.2 -> 3 in a SATURATED cyan-blue
        // (Edge, was Ice 0.30 / 0.78 / 1: nearly white), and the aura (below) wide, bright and TINTING: it darkens what lies under it
        // toward deep blue (ElectroArcs.Tint, premultiplied blend in OpenZ/ElectroArc) so a blue-white line reads on white snow.
        public static float CorePx = 7f, CoreWorld = 0.035f, CoreShare = 0.64f, CoreGain = 9f, GlowGain = 3f;
        public static Color Edge = new Color(0.10f, 0.55f, 1f);
        public static float BranchPx = 5f, BranchWorld = 0.025f, BranchGain = 7f, BranchGlow = 2.4f;
        /// <summary>check round: the arc ends stand this far off the skin along its normal (m; robots LiftRobot). OpenZ/ElectroArc fades
        /// every ribbon by (scene depth - arc depth) / 0.12 m (M_ElectroArc _SoftDepth) and depth-tests it: at the builder's 2.5 cm an arc
        /// on the hull drew at ~25 % and its ends (on a rounded box 3 % INSIDE a boxy part) not at all. 7 cm = about 1 px from the RTS
        /// camera: still on the hull to the eye, ~70-100 % bright.</summary>
        public static float Lift = 0.07f, LiftRobot = 0.045f;
        /// <summary>fix round after exe 20: the glow halo round every arc. AuraPx 7 -> 20 (about 8 x the core; its half-bright band ~9 px),
        /// AuraGain 0.65 -> 1.25 (on snow the blue channel passes the day bloom threshold 1.25 = ~1.65 linear: a blue bloom). AuraTint =
        /// how far the halo pulls what lies under it toward deep blue (0 = additive only, as before; day 0.5, night 0.18: dark ice needs
        /// no darkening, the light alone reads there). StunSoft: the soft-depth fade of the stun ribbons (m; the material's 0.12 dimmed
        /// arcs lifted 7 cm off the skin to ~60 %).</summary>
        public static float AuraPx = 20f, AuraWorld = 0.10f, AuraGain = 1.25f, AuraTint = 0.5f, AuraTintNight = 0.18f, StunSoft = 0.03f;
        public static float SparkPx = 8f, SparkWorld = 0.10f, SparkGain = 8f;
        public static float NightCore = 0.72f, NightAura = 0.6f;
        public static float ShapeHz = 20f, DarkChance = 0.08f;
        /// <summary>Arcs alive at once at full stun: ArcsBase + ArcsPerSize x the hull's half size, 3..16 (robot 3-4, jeep ~6, tank 8-10,
        /// Mammoth / shuttle 13-16). Was 2 + 2.2 x size, 3..10. JumpMin / JumpSpan: an arc's ends jump to new points every
        /// JumpMin .. JumpMin + JumpSpan s (shape: ShapeHz new shapes a second).</summary>
        public static float ArcsBase = 2f, ArcsPerSize = 3.4f, JumpMin = 0.07f, JumpSpan = 0.11f;
        /// <summary>Counters for the look check (OpenZElectroFx Report / the look hook's get). fix round 2: ArcsPicked = arc ends chosen,
        /// ArcsFacing = of those, arcs whose BOTH ends face the camera (built on the seen side), ArcsPulled = arcs drawn pulled toward the
        /// camera (in front of their own hull), LastWant / LastDrawn = the last stunned unit's wanted / drawn arcs in its last frame.</summary>
        public static int ArcsDrawn, BranchesDrawn, SparksDrawn, Refused;
        public static int ArcsPicked, ArcsFacing, ArcsPulled, LastWant, LastDrawn;
        /// <summary>fix round 2 after exe 21 (lead
        /// the arcs lie on the hull's skin and OpenZ/ElectroArc depth-tests them (ZTest LEqual), so any part of an arc that
        /// dips into or behind its own hull was hidden. Every point of an arc (core, branches, contact sparks) is now moved toward the
        /// camera along its own view ray by PullView m (robots PullRobot): a point moved along its view ray stays on the SAME pixel (the
        /// width has a screen floor), so nothing shifts on screen, but the arc now lies in front of its own hull; a unit or a wall that
        /// stands in front by more than that still hides it. Light: the stun's blue point light (was 7 three-units, range 6 m, 0.3 m over
        /// the hull's centre = inside the hull: it lit the ground, never the top the camera sees) now LightThree, LightLift m above the
        /// unit's top, range LightRangeBase + LightRangeSize x half size (LightRangeMin .. LightRangeMax).</summary>
        public static float PullView = 0.8f, PullRobot = 0.3f;
        public static float LightThree = 13f, LightLift = 1.1f, LightRangeBase = 3.5f, LightRangeSize = 1.6f, LightRangeMin = 5f, LightRangeMax = 10f;
        public static float LightRange(OzStunHull h) => Mathf.Clamp(LightRangeBase + LightRangeSize * (h != null ? h.Size : 1f), LightRangeMin, LightRangeMax);

        static Vector3 Pull(Vector3 p, Vector3 cam, float d)
        {
            var v = cam - p; float m = v.magnitude;
            return m > d * 3f ? p + v * (d / m) : p;
        }

        static readonly float[] t = new float[N]; static readonly Vector2[] off = new Vector2[N]; static readonly Vector3[] p = new Vector3[N];
        static readonly float[] bt = new float[BN]; static readonly Vector2[] bo = new Vector2[BN]; static readonly Vector3[] bp = new Vector3[BN];

        uint pick = 0x6C8E9CF5u;
        float Rand() { var r = new ElectroBoltShape.Rng(pick); float v = r.Next(); pick = pick * 1664525u + 1013904223u; return v; }
        int RandInt(int n) => Mathf.Min(n - 1, (int)(Rand() * n));

        /// <summary>How many arcs a unit of this size carries at full stun: a robot 3-4, a jeep 5, a tank 6-7, the Mammoth / shuttle 9-10.</summary>
        public static int WantArcs(OzStunHull h) => h == null ? 0 : Mathf.Clamp(Mathf.RoundToInt(ArcsBase + h.Size * ArcsPerSize), 3, MaxArcs);

        /// <summary>A fresh hit: every arc jumps at once.</summary>
        public void Burst() { for (int i = 0; i < arcs.Length; i++) arcs[i].until = 0f; }

        /// <summary>Draws up to `want` arcs on the hull; returns how many were drawn (the caller's arc budget).</summary>
        public int Step(ElectroArcs ea, OzStunHull h, int id, float now, int want, float strength, Vector3 camPos)
        {
            if (ea == null || h == null || h.pts.Count < 2 || strength <= 0.01f) return 0;
            want = Mathf.Min(want, MaxArcs);
            float S = h.Size;
            float minLen = Mathf.Clamp(0.18f * S, 0.12f, 0.6f), maxLen = Mathf.Min(0.85f * S, h.Robot ? 1f : 2.2f);
            if (maxLen < minLen * 1.3f) maxLen = minLen * 1.3f;
            float nk = Mathf.Clamp01(NightGrade.NightK);
            float ck = Mathf.Lerp(1f, NightCore, nk), ak = Mathf.Lerp(1f, NightAura, nk);
            int tick = Mathf.FloorToInt(now * ShapeHz), drawn = 0, count = h.pts.Count;
            float tint = Mathf.Lerp(AuraTint, AuraTintNight, nk);
            ea.Soft = StunSoft; ea.Tint = 0f;
            float pull = h.Robot ? PullRobot : PullView;
            LastWant = want;
            for (int k = 0; k < want; k++)
            {
                ref var s = ref arcs[k];
                if (now >= s.until || s.a >= count || s.b >= count)
                {
                    s.until = now + JumpMin + JumpSpan * Rand(); s.str = 0.6f + 0.4f * Rand(); s.seed = (uint)(Rand() * 16777215f) * 2654435761u + 1u;
                    s.a = -1; s.b = -1;
                    int a = -1; bool aFace = false;
                    for (int tr = 0; tr < 10; tr++)
                    {
                        int c = RandInt(count); if (!h.pts[c].t) continue;
                        var wc = h.W(c); var tc = camPos - wc;
                        if (Vector3.Dot(h.N(c), tc) > 0.1f * tc.magnitude) { a = c; aFace = true; break; }
                        if (a < 0) a = c;
                    }
                    if (a >= 0)
                    {
                        var wa = h.W(a); var na = h.N(a); int lax = -1;
                        for (int tr = 0; tr < 16; tr++)
                        {
                            int c = RandInt(count); if (c == a || !h.pts[c].t) continue;
                            var wc = h.W(c); float d = Vector3.Distance(wa, wc);
                            if (d < minLen || d > maxLen || Vector3.Dot(na, h.N(c)) < -0.1f) continue;
                            var tc = camPos - wc;
                            if (Vector3.Dot(h.N(c), tc) > 0f) { s.a = a; s.b = c; break; }          // fix round 2: both ends on the seen side
                            if (lax < 0) lax = c;
                        }
                        if (s.a < 0 && lax >= 0) { s.a = a; s.b = lax; }
                        if (s.a >= 0) { ArcsPicked++; if (aFace && s.b != lax) ArcsFacing++; }
                    }
                    if (s.a < 0) Refused++;
                }
                if (s.a < 0 || s.b < 0 || !h.pts[s.a].t || !h.pts[s.b].t) continue;
                var r = new ElectroBoltShape.Rng(ElectroBoltShape.Hash((int)(s.seed & 0x7FFFFFFF), tick, k * 31 + id));
                if (r.Next() < DarkChance) continue;                                                   // a dark flicker
                float str = strength * s.str * (0.7f + 0.3f * r.Next());
                Vector3 nA = h.N(s.a), nB = h.N(s.b);
                float lift = h.Robot ? LiftRobot : Lift;
                Vector3 A = h.W(s.a) + nA * lift, B = h.W(s.b) + nB * lift;                            // check round: off the skin (soft depth)
                var dir = B - A; float len = dir.magnitude; if (len < 0.02f) continue;
                var nAvg = nA + nB; nAvg = nAvg.sqrMagnitude > 1e-4f ? nAvg.normalized : Vector3.up;
                var u = Vector3.Cross(dir, nAvg); float ul = u.magnitude; u = ul > 1e-5f ? u / ul : Vector3.Cross(dir, Vector3.up).normalized;
                var v = Vector3.Cross(u, dir).normalized; if (Vector3.Dot(v, nAvg) < 0f) v = -v;
                float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(nA, nB), -1f, 1f));
                float sag = 0.5f * len * Mathf.Tan(Mathf.Min(ang, 2.2f) * 0.25f);
                int n = ElectroBoltShape.Jag(ref r, Levels, 0.11f, 0.55f, t, off);
                for (int i = 0; i < n; i++)
                {
                    float ti = t[i], si = Mathf.Sin(ti * Mathf.PI);
                    p[i] = A + dir * ti + u * (off[i].x * len) + v * (Mathf.Abs(off[i].y) * 0.35f * len + (sag + 0.015f) * si);
                }
                if (pull > 0f) { for (int i = 0; i < n; i++) p[i] = Pull(p[i], camPos, pull); ArcsPulled++; }   // fix round 2: in front of its own hull
                ea.Tint = tint;                                                                        // fix round exe 20: the halo tints (reads on snow)
                ea.Ribbon(p, n, AuraWorld * Mathf.Clamp(S * 0.5f, 0.7f, 1.4f), 0.02f, 0f, AuraGain * ak, OpenZElectroFx.Glow, str * 0.85f, s.seed & 0xFFFF, 0.4f, 0.4f, AuraPx, 4f);
                ea.Tint = 0f;
                ea.Ribbon(p, n, CoreWorld, CoreShare, CoreGain * ck, GlowGain * ck, Edge, str, (s.seed >> 8) & 0xFFFF, 0.35f, 0.35f, CorePx);
                drawn++; ArcsDrawn++;
                // ---- 0-2 forked branches off the arc's middle part, along the skin
                int nb = r.Int(3);
                for (int bi = 0; bi < nb; bi++)
                {
                    int i0 = 6 + r.Int(n - 12);
                    var tan = (p[i0 + 1] - p[i0 - 1]).normalized;
                    var bd = (tan * 0.6f + u * (r.Next() < 0.5f ? -0.8f : 0.8f) + v * 0.25f).normalized;
                    var end = p[i0] + bd * (len * (0.18f + 0.22f * r.Next()));
                    int m = ElectroBoltShape.Jag(ref r, BLevels, 0.16f, 0.6f, bt, bo);
                    ElectroBoltShape.Place(p[i0], end, bt, bo, m, bp);                                 // p[] is already pulled: the branch too
                    ea.Ribbon(bp, m, BranchWorld, CoreShare, BranchGain * ck, BranchGlow * ck, Edge, str * 0.7f, bi + 3, 1f, 0.1f, BranchPx);
                    BranchesDrawn++;
                }
                // ---- contact sparks where the arc touches the hull
                if (pull > 0f) { A = Pull(A, camPos, pull); B = Pull(B, camPos, pull); }
                if (r.Next() < 0.6f) { ea.Glow(A, SparkWorld, 0.35f, SparkGain * ck, 1.3f * ck, OpenZElectroFx.Ice, str * 0.75f, SparkPx); SparksDrawn++; }
                if (r.Next() < 0.6f) { ea.Glow(B, SparkWorld, 0.35f, SparkGain * ck, 1.3f * ck, OpenZElectroFx.Ice, str * 0.75f, SparkPx); SparksDrawn++; }
            }
            ea.Tint = 0f; ea.Soft = 0f;                                                                // back to the material's own (bolts, rings)
            LastDrawn = drawn;
            return drawn;
        }
    }
}

using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                          
                                                                                                                                           
                                                                                                                                 
                                                                                                                                           
                                                                                                                                           
                                                                                                                       
                                                                                                                                               
                                                                                                                                        
                                                         
                                                                                                                                               
                                                                                                                                          
                                                                                                                              
                                                                                                                                            
                                                                                                                         
                                                                                                                                               
                                                                                                                                       
                                                                                                                                             
                                                                                                       
                  
    public sealed partial class OzL10IceView
    {
        /// <summary>THE switch of polish round 2 (read every frame of a sinking). false = the going-under as after exe 17.</summary>
        public static bool SinkUnder = true;
        /// <summary>Impact: crown streaks (jeep .. Mammoth), a heavy's apex height range (m), its reach range (m); column puffs; deck slap puffs.</summary>
        public static float UnderCrownLight = 16f, UnderCrownHeavy = 30f, UnderCrownUpMin = 1.8f, UnderCrownUpMax = 3.4f, UnderCrownOutMin = 3f, UnderCrownOutMax = 5f,
            UnderColumnPuffs = 16f, UnderSlapPuffs = 9f;
        /// <summary>Going down: the foam band's tick (s), puffs per tick (heavy), its foam width (m); the deck pour's tick (s); bubbles' gap (s).</summary>
        public static float UnderBandTick = 0.07f, UnderBandPuffs = 9f, UnderBandFoam = 1.25f, UnderPourTick = 0.09f, UnderBubbleGapMin = 0.1f, UnderBubbleGapMax = 0.2f;
        /// <summary>Gulp: the mound's width (light .. heavy, m) and height (m); the ring wave's speed (m/s) and reach past the hull's half length (m).</summary>
        public static float UnderMoundLight = 1.5f, UnderMoundHeavy = 2.4f, UnderMoundLow = 0.5f, UnderMoundHigh = 1.0f, UnderWaveSpeed = 3.2f, UnderWaveReach = 4f;
        /// <summary>The wash over the ice (mid-ford): its life (s), alpha, tint (albedo: wet, darker than the snow-topped ice); how many of 12
        /// directions must be drawn ice for it.</summary>
        public static float UnderWashLife = 7f, UnderWashAlpha = 0.42f; public static int UnderWashMinDirs = 5;
        public static Color UnderWashTint = new Color(0.30f, 0.38f, 0.44f);
        /// <summary>Afterwards: how long (light .. heavy, s), the biggest and smallest bubble dome (m), the big bursts with a pop sound (min .. max).</summary>
        public static float UnderAfterLight = 5.5f, UnderAfterHeavy = 7.5f, UnderDomeBig = 1.2f, UnderDomeSmall = 0.35f; public static int UnderPopsMin = 2, UnderPopsMax = 4;
        /// <summary>Night: the brightness floor (linear, added on the lit water puffs, x the night grade ^ UnderNightPow): spray / drops / bubbles,
        /// foam, mist. At full night a white puff ends about 2x as light as the moonlit snow, far under the bloom threshold (0.95).</summary>
        public static Color UnderNightFloor = new Color(0.17f, 0.19f, 0.22f), UnderNightFoamFloor = new Color(0.13f, 0.15f, 0.18f), UnderNightMistFloor = new Color(0.07f, 0.08f, 0.10f);
        public static float UnderNightPow = 0.8f;
        /// <summary>Sound volume per vehicle (jeep .. heavy tank / Bizon / Mammoth, all three full): passed to every contract event (the table
        /// sets the level; kit sound16_sink_under's levels assume 1.0 for a heavy tank). Jeep 0.56, light 0.66, medium 0.81.</summary>
        public static float UnderVolLight = 0.5f, UnderVolHeavy = 1f;
                                                               
        public static int UnderImpacts, UnderCrownStreaks, UnderColumns, UnderSlaps, UnderBandMade, UnderCornerBursts, UnderPourPuffs, UnderBubbles, UnderMounds,
            UnderRingWaves, UnderWashes, UnderWashPatches, UnderBubbleBursts, UnderBigBursts, UnderAfterFoam, UnderChips, UnderDone,
            UnderSndImpact, UnderSndRush, UnderSndGulp, UnderSndBubbles, UnderSndPops, UnderSndMissing;
        public static float UnderNightNow, UnderLastImpactT, UnderLastGulpT;
        public static string UnderLast = "";

        public const string USpray = "l10u_spray", UDrop = "l10u_drop", UMist = "l10u_mist", UFoam = "l10u_foam", UBubble = "l10u_bubble", UWash = "l10u_wash";
        public const string SndImpact = "l10_ford_under_impact", SndRush = "l10_ford_under_rush", SndGulp = "l10_ford_under_gulp", SndBubbles = "l10_ford_under_bubbles", SndPop = "l10_ford_under_pop";

        /// <summary>The state of one going-under.</summary>
        sealed class USt
        {
            public bool impact, gulp, rushSaid, bubSaid, wash, hidden, done;
            public float impactT, gulpT, rushT = -1f, bubT = -1f, rushAt, bubAt, gulpNow, nextBand, nextPour, nextBub, waveAt = -1f, waveR0, waveMax, waveLast, nextWave,
                afterEnd, nextBurst, popBurstAt = -1f, popSize, vol, domeK;
            public int fi, corners, popN, popI, popSaid, crown, column, slap, band, cornerN, pour, bubbles, mound, washN, bursts, big, foam, chips;
            public readonly float[] pop = new float[4], popT = new float[4];
            public Vector2 c; public Vector3 popAt;
        }

        // ------------------------------------------------------------------ the channels (made once per effect player, on first use)
        static OpenZFxPlayer uOn; static readonly Material[] uMat = new Material[6]; static float uNightSet = -1f;
        static readonly string[] UNames = { USpray, UDrop, UMist, UFoam, UBubble, UWash };

        static FxChannelDef[] UDefs() => new[]
        {
            new FxChannelDef { name = USpray, shape = FxShape.Puff, capacity = 1800, queue = 3007, opaqueness = 1f, tint = Color.white, intensity = 1f, lit = 1f, wrap = 0.55f,
                edgeSoft = 0.5f, softFade = 0.8f, sortByDistance = true, noiseAmt = 0.32f, noiseScale = 1.7f, boil = 0.55f, spin = 0.35f, bump = 0.35f, selfShadow = 0.4f,
                gravity = 9.81f, drag = 0.985f, sizeCurve = FxSizeCurve.Lerp, sizeEnd = 1.6f, alphaCurve = FxAlphaCurve.PopFade },
            new FxChannelDef { name = UDrop, shape = FxShape.Puff, capacity = 3200, queue = 3007, opaqueness = 1f, tint = Color.white, intensity = 1f, lit = 1f, wrap = 0.5f,
                edgeSoft = 0.45f, softFade = 0.4f, noiseAmt = 0.12f, noiseScale = 1.2f, boil = 0.2f, spin = 0f, bump = 0.25f, selfShadow = 0.2f,
                gravity = 9.81f, drag = 0.995f, sizeCurve = FxSizeCurve.Constant, alphaCurve = FxAlphaCurve.PopFade },
            new FxChannelDef { name = UMist, shape = FxShape.Puff, capacity = 360, queue = 3008, opaqueness = 1f, tint = Color.white, intensity = 1f, lit = 1f, wrap = 0.6f,
                edgeSoft = 0.6f, softFade = 1.5f, sortByDistance = true, noiseAmt = 0.4f, noiseScale = 1.8f, boil = 0.6f, spin = 0.3f, bump = 0.2f, selfShadow = 0.3f,
                gravity = -0.15f, drag = 0.96f, sizeCurve = FxSizeCurve.BillowGrow, alphaCurve = FxAlphaCurve.BillowFade },              // check round: fades in (no 2 m blob popping on mid-air)
            new FxChannelDef { name = UFoam, shape = FxShape.Foam, capacity = 720, queue = 3005, opaqueness = 1f, tint = Color.white, intensity = 1f, lit = 1f, flat = true,
                sizeCurve = FxSizeCurve.Lerp, sizeEnd = 2.0f, alphaCurve = FxAlphaCurve.BillowFade },                                    // check round: fades in (the 2-3 m foam patches popped on)
            new FxChannelDef { name = UBubble, shape = FxShape.Puff, capacity = 480, queue = 3006, opaqueness = 1f, tint = Color.white, intensity = 1f, lit = 1f, wrap = 0.45f,
                edgeSoft = 0.4f, softFade = 0.3f, noiseAmt = 0.18f, noiseScale = 1.4f, boil = 0.25f, spin = 0.15f, bump = 0.5f, selfShadow = 0.35f,
                gravity = 0f, drag = 0.9f, sizeCurve = FxSizeCurve.Lerp, sizeEnd = 1.45f, alphaCurve = FxAlphaCurve.BillowFade },
            new FxChannelDef { name = UWash, shape = FxShape.Foam, capacity = 120, queue = 3004, opaqueness = 1f, tint = Color.white, intensity = 1f, lit = 1f, flat = true,
                sizeCurve = FxSizeCurve.Lerp, sizeEnd = 1.6f, alphaCurve = FxAlphaCurve.BillowFade },                                    // check round: the wet sheen spreads in (0.4 s), not popped on
        };

        static bool UReady(out OpenZFxPlayer z)
        {
            z = OpenZFxPlayer.I;
            if (!z || !z.isActiveAndEnabled) return false;
            if (uOn == z && z.HasChannel(UWash)) return true;
            if (uOn != z) { for (int i = 0; i < uMat.Length; i++) uMat[i] = null; uOn = z; uNightSet = -1f; }
            var defs = UDefs();
            for (int i = 0; i < defs.Length; i++)
            {
                int k = i;
                if (!z.UeAddChannel(defs[i], (m, ps, r) => uMat[k] = m)) return false;
            }
            uNightSet = -1f; UNight();                                                                    // the floor from the first frame
            return true;
        }

        /// <summary>The night floor: the emission of the six channels follows the night grade (0 by day: the game's lit puffs exactly).</summary>
        static void UNight()
        {
            if (uOn == null) return;
            float nk = Mathf.Pow(Mathf.Clamp01(NightGrade.NightK), UnderNightPow);
            UnderNightNow = nk;
            if (Mathf.Abs(nk - uNightSet) < 0.002f) return;
            uNightSet = nk;
            for (int i = 0; i < uMat.Length; i++)
            {
                var m = uMat[i]; if (!m) continue;
                var f = i == 2 ? UnderNightMistFloor : i == 3 ? UnderNightFoamFloor : i == 5 ? Color.black : UnderNightFloor;
                m.SetVector("_EmissionColor", new Vector4(f.r * nk, f.g * nk, f.b * nk, 1f));
            }
        }

        static Color UW(float white) => OzWaterSplash.Tint(WaterWhite, white);
        static void USnd(USt u, string id, Vector3 at, float vol, float pitch)
        {
            var ad = AudioDirector.I;
            if (ad && AudioDirector.Has(id)) ad.Play(id, at, -1, vol, pitch); else UnderSndMissing++;
        }

        /// <summary>How far the hull reaches toward d (ext) and across it (wid), from its footprint (start yaw).</summary>
        void Ext(DSink s, Vector2 d, out float ext, out float wid)
        {
            var R = new Vector2(s.right.x, s.right.z); var F = new Vector2(s.fwd.x, s.fwd.z); var pp = new Vector2(-d.y, d.x);
            ext = Mathf.Abs(Vector2.Dot(d, F)) * s.hl + Mathf.Abs(Vector2.Dot(d, R)) * s.hw;
            wid = Mathf.Abs(Vector2.Dot(pp, F)) * s.hl + Mathf.Abs(Vector2.Dot(pp, R)) * s.hw;
        }

        /// <summary>The 4 footprint corners at height h (m over the pivot) as they are drawn now: the lowest and the highest y.</summary>
        void CornerY(DSink s, Vector3 pos, Quaternion dq, float h, out float lo, out float hi)
        {
            lo = 1e9f; hi = -1e9f;
            for (int k = 0; k < 4; k++)
            {
                var o = s.right * (s.cx + ((k & 1) == 0 ? -s.hw : s.hw)) + s.fwd * (s.cz + ((k & 2) == 0 ? -s.hl : s.hl)) + Vector3.up * h;
                float y = (pos + dq * o).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
            }
        }

        // ------------------------------------------------------------------ the frame (from DuringFx while the hull is drawn)
        void UnderStep(DSink s, float t, float now)
        {
            var u = s.u; if (u == null) return;
            if (!UReady(out var z)) return;
            var c = CentreNow(s);
            var dq = s.t.rotation * Quaternion.Inverse(s.r0); var pos = s.t.position;
            if (!u.impact)
            {
                CornerY(s, pos, dq, 0.3f * s.top, out float lowY, out _);
                bool lowIn = lowY < iceY - 0.05f && t >= s.L;
                if ((t >= s.L + s.H || lowIn) && s.glNow >= 0.95f || t >= s.L + s.H + s.S) Impact(s, u, c, t, z);
            }
            if (u.impact && !u.rushSaid && now >= u.rushAt)
            {
                u.rushSaid = true; u.rushT = t; UnderSndRush++;
                USnd(u, SndRush, new Vector3(c.x, iceY, c.y), u.vol, 1.04f - 0.08f * s.wg);
            }
            if (u.impact && !u.gulp)
            {
                GoingDown(s, u, now, c, pos, dq, z);
                CornerY(s, pos, dq, 0.65f * s.top, out _, out float hiY);
                var top = pos + dq * (s.right * s.cx + s.fwd * s.cz + Vector3.up * (0.95f * s.top));
                if (Mathf.Max(hiY, top.y) < iceY - 0.02f || t >= s.T) Gulp(s, u, t, now, c, pos, dq, z);
            }
            if (u.gulp) After(s, u, t, now, z);
        }

        /// <summary>After the view is put away: the bubbles, the foam and the wave go on to the end.</summary>
        void UnderAfterOnly(DSink s, float t, float now)
        {
            var u = s.u; if (u == null || !u.gulp) { if (u != null) u.done = true; return; }
            if (!UReady(out var z)) { u.done = true; return; }
            After(s, u, t, now, z);
        }

        // ------------------------------------------------------------------ IMPACT: the low end hits the water
        void Impact(DSink s, USt u, Vector2 c, float t, OpenZFxPlayer z)
        {
            u.impact = true; u.impactT = t; u.rushAt = Time.time + 0.2f; UnderImpacts++; UnderLastImpactT = t;
            var d2 = new Vector2(s.dir.x, s.dir.z); var pp = new Vector2(-d2.y, d2.x);
            Ext(s, d2, out float ext, out float wid);
            float kk = Mathf.Clamp(s.k / 1.13f, 0.5f, 1.15f), sk = Mathf.Sqrt(kk);
            var E = c + d2 * (0.85f * ext); float ce = Cls(E); var E3 = new Vector3(E.x, SurfY(ce), E.y);
            USnd(u, SndImpact, E3, u.vol, 1.08f - 0.16f * s.wg); UnderSndImpact++;
            // the crown: streaks of water round the entering end (the front two thirds of the outline), each a string of round drops on its own arc
            var R = new Vector2(s.right.x, s.right.z); var F = new Vector2(s.fwd.x, s.fwd.z);
            float th0 = Mathf.Atan2(Vector2.Dot(d2, F) / Mathf.Max(0.1f, s.hl), Vector2.Dot(d2, R) / Mathf.Max(0.1f, s.hw)) / 6.2831853f;
            int n = Mathf.RoundToInt(Mathf.Lerp(UnderCrownLight, UnderCrownHeavy, Mathf.Clamp01(s.wg / 0.9f)));
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.Range(-0.4f, 0.4f)) / n;
                Perim(s, c, th0 + (a - 0.5f) * 0.74f, Random.Range(0.05f, 0.35f), out var p, out var nn);
                float cl = Cls(p); if (cl < -0.5f) continue;                                                // no water thrown up out of the bank
                var root = new Vector3(p.x, SurfY(cl), p.y);
                var o2 = (nn + Random.insideUnitCircle * 0.3f).normalized; var outw = new Vector3(o2.x, 0f, o2.y);
                float front = Mathf.Max(0f, Vector2.Dot(o2, d2));
                float h = Random.Range(UnderCrownUpMin, UnderCrownUpMax) * kk * (0.85f + 0.25f * front), vy = Mathf.Sqrt(2f * 9.81f * h), fl = 2f * vy / 9.81f;
                float reach = Random.Range(UnderCrownOutMin, UnderCrownOutMax) * kk * (0.85f + 0.2f * front), vo = reach / fl;
                int m = 4 + (i % 3);
                for (int j = 0; j < m; j++)
                {
                    float f = 1f - 0.085f * j;
                    var v = outw * (vo * f) + Vector3.up * (vy * f) + Random.insideUnitSphere * 0.25f;
                    Emit(z, UDrop, root + Vector3.up * 0.1f + outw * (0.08f * j), v, fl * f * Random.Range(0.95f, 1.05f) + 0.05f, Random.Range(0.16f, 0.28f) * sk * (1f - 0.1f * j),
                         UW(0.9f), 0.95f, j * 0.012f);
                }
                // the streak's body: a soft lobe of water riding the same arc (reads at the RTS camera where single drops are 3-5 px)
                Emit(z, USpray, root + Vector3.up * 0.2f, outw * (vo * 0.93f) + Vector3.up * (vy * 0.93f), fl * 0.93f, Random.Range(0.32f, 0.5f) * sk, UW(Random.Range(0.85f, 0.95f)), 0.85f, 0.02f);
                Emit(z, USpray, root + Vector3.up * 0.15f, Vector3.up * (Random.Range(3f, 4.5f) * sk) + outw * Random.Range(0.6f, 1.4f), Random.Range(0.6f, 0.85f),
                     Random.Range(0.55f, 0.9f) * s.qs, UW(Random.Range(0.82f, 0.95f)), 0.9f, Random.Range(0f, 0.04f));
                if (i % 3 == 0)
                    Emit(z, UMist, root + Vector3.up * (0.8f * kk), outw * 0.8f + Vector3.up * 0.6f + Wind() * 0.5f, Random.Range(1.6f, 2.4f), Random.Range(1.2f, 1.8f) * s.qs,
                         UW(0.9f), 0.24f, Random.Range(0.08f, 0.2f));
                // it lands: a small splash in the water, a wet spatter on the ice
                var land = root + outw * reach; float cl2 = Cls(new Vector2(land.x, land.z));
                if (cl2 >= -0.5f)
                {
                    land.y = WetCls(cl2) ? SurfY(cl2) : iceY + DramaIceLift;
                    for (int j = 0; j < 3; j++)
                        Emit(z, UDrop, land + Vector3.up * 0.05f, Vector3.up * Random.Range(1.1f, 2f) + Random.insideUnitSphere * 0.7f, Random.Range(0.35f, 0.5f), Random.Range(0.07f, 0.12f) * sk,
                             UW(0.88f), 0.9f, fl * 0.95f);
                    if (WetCls(cl2) && i % 2 == 0)
                        Emit(z, UFoam, new Vector3(land.x, FoamY(cl2), land.z), Vector3.zero, Random.Range(0.9f, 1.3f), Random.Range(0.4f, 0.65f) * sk, UW(0.8f), 0.6f, fl);
                }
                u.crown++; UnderCrownStreaks++;
            }
            // the white column in the middle of the crown
            var ec = E3 - new Vector3(d2.x, 0f, d2.y) * 0.25f;
            int np = Mathf.RoundToInt(UnderColumnPuffs * (0.6f + 0.4f * kk));
            for (int i = 0; i < np; i++)
            {
                float tilt = Random.Range(0f, 0.25f), sp = Random.Range(4.5f, 8f) * sk; var r = Random.insideUnitCircle; var ring = new Vector3(r.x, 0f, r.y);
                var d = Vector3.up * Mathf.Cos(tilt) + ring.normalized * Mathf.Sin(tilt);
                Emit(z, USpray, ec + ring * (0.6f * kk) + Vector3.up * 0.2f, d * sp, Random.Range(0.9f, 1.3f), Random.Range(0.8f, 1.4f) * s.qs, UW(Random.Range(0.8f, 0.95f)), 0.92f, Random.Range(0f, 0.06f));
                if (i % 2 == 0)
                    for (int j = 0; j < 3; j++)
                        Emit(z, UDrop, ec + Vector3.up * Random.Range(0.6f, 1.6f) * kk + ring * 0.4f, d * (sp * Random.Range(0.8f, 1.2f)) + Random.insideUnitSphere * 1.4f, Random.Range(0.9f, 1.4f),
                             Random.Range(0.1f, 0.2f) * sk, UW(0.9f), 0.92f, Random.Range(0.02f, 0.1f));
                u.column++;
            }
            for (int i = 0; i < 3; i++)
                Emit(z, UMist, ec + Vector3.up * Random.Range(1.2f, 2.6f) * kk, Random.insideUnitSphere * 0.6f + Vector3.up * 0.5f + Wind() * 0.6f, Random.Range(1.8f, 2.6f),
                     Random.Range(1.8f, 2.6f) * s.qs, UW(0.92f), 0.26f, Random.Range(0.15f, 0.35f));
            UnderColumns++;
            // a sheet of water slapping back over the deck from the entering end
            int ns = Mathf.RoundToInt(UnderSlapPuffs * (0.7f + 0.3f * kk));
            var back = -new Vector3(d2.x, 0f, d2.y); var side = new Vector3(pp.x, 0f, pp.y);
            for (int j = 0; j < ns; j++)
            {
                float along = Random.Range(0.1f, 0.9f);
                var at = E3 + back * (along * ext * 1.1f) + side * (Random.Range(-0.7f, 0.7f) * wid) + Vector3.up * (0.25f + 0.55f * along * s.top);
                Emit(z, USpray, at, back * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(1.5f, 2.5f), Random.Range(0.55f, 0.75f), Random.Range(0.6f, 1f) * s.qs,
                     UW(Random.Range(0.8f, 0.92f)), 0.88f, 0.04f + 0.05f * j);
                u.slap++; UnderSlaps++;
            }
            KickFloes(s, 1f, false);
        }

        /// <summary>Height of a flat foam particle over the surface the camera sees.</summary>
        float FoamY(float cl) => iceY + OpenZFxCatalog.RippleLift * 0.6f + (cl >= 0.85f && cl < 0.95f ? 0f : DramaIceLift);

        // ------------------------------------------------------------------ GOING DOWN
        void GoingDown(DSink s, USt u, float now, Vector2 c, Vector3 pos, Quaternion dq, OpenZFxPlayer z)
        {
            if (now >= u.nextBand)
            {   // the foam band: where the hull's side cuts the water, white water churns and foam lies, all round, every tick
                u.nextBand = now + UnderBandTick;
                int made = 0, want = Mathf.RoundToInt(UnderBandPuffs * Mathf.Lerp(0.65f, 1.15f, Mathf.Clamp01(s.wg / 0.9f)));
                for (int tries = 0; tries < 24 && made < want; tries++)
                {
                    u.fi = (u.fi + 7) % 24;
                    float th = (u.fi + Random.Range(-0.4f, 0.4f)) / 24f * 6.2831853f, cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                    var o = s.right * (s.cx + Mathf.Clamp(cs * s.hw * 1.25f, -s.hw, s.hw)) + s.fwd * (s.cz + Mathf.Clamp(sn * s.hl * 1.25f, -s.hl, s.hl));
                    var lo = pos + dq * (o + Vector3.up * 0.05f); var hi = pos + dq * (o + Vector3.up * (s.top * 0.85f));
                    if (lo.y > iceY + 0.02f || hi.y < iceY - 0.05f) continue;                               // this part of the hull is not at the water now
                    float f = hi.y - lo.y > 0.05f ? Mathf.Clamp01((iceY - lo.y) / (hi.y - lo.y)) : 0.5f;
                    var x = Vector3.Lerp(lo, hi, f); var p2 = new Vector2(x.x, x.z);
                    float cl = Cls(p2); if (!WetCls(cl)) continue;                                          // never on the bank or the standing ice
                    var nw = dq * (s.right * (cs / Mathf.Max(0.3f, s.hw)) + s.fwd * (sn / Mathf.Max(0.3f, s.hl))); nw.y = 0f;
                    var outw = nw.sqrMagnitude > 1e-4f ? nw.normalized : -s.dir; var tan = new Vector3(-outw.z, 0f, outw.x);
                    var at = new Vector3(x.x, SurfY(cl), x.z) + outw * 0.2f;
                    Emit(z, USpray, at + Vector3.up * 0.05f + outw * Random.Range(0f, 0.3f), Vector3.up * Random.Range(0.8f, 2.2f) + outw * Random.Range(0.4f, 1.2f) + tan * Random.Range(-0.5f, 0.5f),
                         Random.Range(0.4f, 0.65f), Random.Range(0.45f, 0.8f) * s.qs, UW(Random.Range(0.82f, 0.95f)), 0.88f, 0f);
                    if (made % 2 == 0)
                    {
                        Emit(z, UFoam, new Vector3(x.x, FoamY(cl), x.z) + outw * Random.Range(0.3f, 0.7f), outw * Random.Range(0.2f, 0.5f) + tan * Random.Range(-0.2f, 0.2f),
                             Random.Range(0.9f, 1.3f), UnderBandFoam * Random.Range(0.8f, 1.2f) * s.qs, UW(0.82f), 0.8f, 0f);
                        u.foam++;
                    }
                    if (made % 3 == 0)
                        Emit(z, UDrop, at + Vector3.up * 0.2f, Vector3.up * Random.Range(2f, 3.5f) + outw * Random.Range(0.6f, 1.5f), Random.Range(0.5f, 0.75f), Random.Range(0.08f, 0.15f) * s.qs,
                             UW(0.9f), 0.92f, 0f);
                    made++; u.band++; UnderBandMade++;
                }
                CornerBursts(s, u, pos, dq, z);
            }
            if (now >= u.nextPour)
            {   // the deck half under: water pours across it toward the low side
                u.nextPour = now + UnderPourTick;
                var d2 = new Vector2(s.dir.x, s.dir.z); Ext(s, d2, out float ext, out float wid);
                var off = s.right * s.cx + s.fwd * s.cz; var deck = Vector3.up * (s.top * 0.85f);
                var yA = (pos + dq * (off - s.dir * ext + deck)).y; var yB = (pos + dq * (off + s.dir * ext + deck)).y;
                if (yB < iceY && yA > iceY + 0.05f)
                {
                    float a = Mathf.Lerp(-ext, ext, Mathf.Clamp01((yA - iceY) / Mathf.Max(0.01f, yA - yB)));
                    var down = dq * s.dir; down.y = 0f; down = down.sqrMagnitude > 1e-4f ? down.normalized : s.dir; var side = new Vector3(-down.z, 0f, down.x);
                    for (int j = 0; j < 3; j++)
                    {
                        var q = pos + dq * (off + s.dir * (a - Random.Range(0.1f, 0.6f)) + deck) + side * (Random.Range(-0.8f, 0.8f) * wid);
                        q.y = Mathf.Max(q.y, iceY) + 0.1f;
                        Emit(z, USpray, q, down * Random.Range(1.6f, 2.6f) + Vector3.up * Random.Range(0.3f, 0.9f), Random.Range(0.45f, 0.65f), Random.Range(0.5f, 0.85f) * s.qs,
                             UW(Random.Range(0.8f, 0.92f)), 0.85f, j * 0.03f);
                        u.pour++; UnderPourPuffs++;
                    }
                    Emit(z, UDrop, pos + dq * (off + s.dir * a + deck) + Vector3.up * 0.15f, down * Random.Range(1.5f, 2.5f) + Vector3.up * Random.Range(1.2f, 2f), 0.5f,
                         Random.Range(0.09f, 0.15f) * s.qs, UW(0.9f), 0.9f, 0f);
                }
            }
            if (now >= u.nextBub)
            {   // big air bubbles breaking round the hull
                u.nextBub = now + Random.Range(UnderBubbleGapMin, UnderBubbleGapMax);
                Perim(s, c, Random.value, Random.Range(0.2f, 0.9f), out var p, out _);
                float cl = Cls(p);
                if (WetCls(cl)) { Dome(z, new Vector3(p.x, SurfY(cl), p.y), Random.Range(0.3f, 0.7f) * s.qs, Random.Range(0.35f, 0.55f), out _); u.bubbles++; UnderBubbles++; }
            }
        }

        /// <summary>A spray burst where a deck corner goes under (each corner once).</summary>
        void CornerBursts(DSink s, USt u, Vector3 pos, Quaternion dq, OpenZFxPlayer z)
        {
            if (u.corners == 15) return;
            for (int k = 0; k < 4; k++)
            {
                if ((u.corners & (1 << k)) != 0) continue;
                var o = s.right * (s.cx + ((k & 1) == 0 ? -s.hw : s.hw)) + s.fwd * (s.cz + ((k & 2) == 0 ? -s.hl : s.hl)) + Vector3.up * (s.top * 0.6f);
                var x = pos + dq * o; if (x.y > iceY - 0.05f) continue;
                u.corners |= 1 << k;
                var p = new Vector2(x.x, x.z); float cl = Cls(p); if (!WetCls(cl)) continue;
                var at = new Vector3(x.x, SurfY(cl), x.z); var ow = new Vector3(x.x - pos.x, 0f, x.z - pos.z); ow = ow.sqrMagnitude > 1e-4f ? ow.normalized : s.dir;
                for (int j = 0; j < 8; j++)
                    Emit(z, UDrop, at + Vector3.up * 0.1f, Vector3.up * Random.Range(2.5f, 4.5f) + (ow + Random.insideUnitSphere * 0.6f) * Random.Range(1f, 2f), Random.Range(0.6f, 0.9f),
                         Random.Range(0.1f, 0.18f) * s.qs, UW(0.9f), 0.92f, Random.Range(0f, 0.04f));
                for (int j = 0; j < 2; j++)
                    Emit(z, USpray, at + Vector3.up * 0.1f, Vector3.up * Random.Range(2f, 3.5f) + ow * Random.Range(0.5f, 1.2f), Random.Range(0.55f, 0.75f), Random.Range(0.6f, 0.9f) * s.qs,
                         UW(0.9f), 0.9f, j * 0.05f);
                Emit(z, UFoam, new Vector3(x.x, FoamY(cl), x.z), ow * 0.3f, Random.Range(1.2f, 1.6f), Random.Range(0.9f, 1.2f) * s.qs, UW(0.82f), 0.75f, 0.1f);
                u.cornerN++; UnderCornerBursts++;
            }
        }

        /// <summary>One bubble dome: it swells on the surface and bursts with a little spray at about 72 % of its life (burst = the time).</summary>
        void Dome(OpenZFxPlayer z, Vector3 at, float size, float life, out float burst)
        {
            Emit(z, UBubble, at + Vector3.up * (0.05f * size), Vector3.up * 0.04f, life, size, UW(Random.Range(0.55f, 0.72f)), 0.85f, 0f);
            float bd = life * 0.72f; burst = Time.time + bd; float q = Mathf.Sqrt(Mathf.Max(0.1f, size));
            int n = 4 + Mathf.RoundToInt(3f * Mathf.Clamp01(size));
            for (int j = 0; j < n; j++)
            {
                var r = Random.insideUnitCircle.normalized;
                Emit(z, UDrop, at + new Vector3(r.x, 0f, r.y) * (0.3f * size) + Vector3.up * (0.25f * size), Vector3.up * Random.Range(1.2f, 2.6f) * q + new Vector3(r.x, 0f, r.y) * Random.Range(0.4f, 1f) * q,
                     Random.Range(0.4f, 0.6f), Random.Range(0.06f, 0.11f) * q, UW(0.9f), 0.9f, bd + Random.Range(0f, 0.04f));
            }
            Emit(z, UFoam, new Vector3(at.x, at.y - 0.1f + OpenZFxCatalog.RippleLift * 0.6f, at.z), Vector3.zero, Random.Range(1f, 1.5f), 0.9f * size, UW(0.8f), 0.6f, bd);
        }

        // ------------------------------------------------------------------ GULP: the water closes over it
        void Gulp(DSink s, USt u, float t, float now, Vector2 c, Vector3 pos, Quaternion dq, OpenZFxPlayer z)
        {
            u.gulp = true; u.gulpT = t; u.gulpNow = now; u.bubAt = now + 0.3f; UnderLastGulpT = t;
            // where it went: the middle of its footprint as drawn, half way to its last corners
            Vector2 last = Vector2.zero;
            for (int k = 0; k < 4; k++)
            {
                var o = s.right * (s.cx + ((k & 1) == 0 ? -s.hw : s.hw)) + s.fwd * (s.cz + ((k & 2) == 0 ? -s.hl : s.hl)) + Vector3.up * (0.65f * s.top);
                var x = pos + dq * o; last += new Vector2(x.x, x.z) * 0.25f;
            }
            u.c = Vector2.Lerp(c, last, 0.5f);
            float cl = Cls(u.c); var cw = new Vector3(u.c.x, SurfY(cl), u.c.y);
            float wk = Mathf.Clamp01(s.wg / 0.9f), W = Mathf.Lerp(UnderMoundLight, UnderMoundHeavy, wk), H = Mathf.Lerp(UnderMoundLow, UnderMoundHigh, wk);
            UnderSndGulp++;
            if (AudioDirector.Has(SndGulp)) USnd(u, SndGulp, cw, u.vol, 1.1f - 0.2f * s.wg);
            else { UnderSndMissing++; Snd2("l10_ford_gurgle", "l10_ice_bubbles", cw, 1f, 1f, 0.75f); }        // the sound kit not there yet: as before (counted)
            // the mound of white water: rises and collapses outward
            int n = 7 + Mathf.RoundToInt(3f * s.wg);
            for (int i = 0; i < n; i++)
            {
                var r = Random.insideUnitCircle * (0.35f * W); var rr = new Vector3(r.x, 0f, r.y);
                var outw = r.sqrMagnitude > 1e-4f ? rr.normalized : Vector3.zero;
                Emit(z, USpray, cw + rr * 0.6f, Vector3.up * Mathf.Sqrt(2f * 9.81f * H * Random.Range(0.6f, 1f)) + outw * Random.Range(0.3f, 0.8f), Random.Range(0.85f, 1.15f),
                     Random.Range(0.55f, 0.8f) * W, UW(Random.Range(0.85f, 0.95f)), 0.93f, Random.Range(0f, 0.05f));
            }
            for (int i = 0; i < 12 + Mathf.RoundToInt(4f * s.wg); i++)
            {   // the air bursting out of it
                var r = Random.insideUnitCircle; var rr = new Vector3(r.x, 0f, r.y);
                Emit(z, UDrop, cw + rr * (0.3f * W) + Vector3.up * (0.3f * H), Vector3.up * Random.Range(3.5f, 6f) + rr * Random.Range(0.5f, 1.5f), Random.Range(0.8f, 1.2f),
                     Random.Range(0.1f, 0.2f) * s.qs, UW(0.9f), 0.92f, Random.Range(0.05f, 0.15f));
            }
            for (int i = 0; i < 2; i++)
                Emit(z, UMist, cw + Vector3.up * (0.8f + 0.6f * i), Vector3.up * 0.5f + Wind() * 0.6f, Random.Range(1.8f, 2.4f), Random.Range(1.6f, 2.2f) * W * 0.8f, UW(0.92f), 0.24f, 0.2f);
            for (int i = 0; i < 12 + Mathf.RoundToInt(4f * s.wg); i++)
            {   // the collapse: a low skirt of white water running out
                float a = Random.value * 6.2831853f; var rr = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var p = cw + rr * (0.45f * W * Random.Range(0.8f, 1.2f));
                float c2 = Cls(new Vector2(p.x, p.z)); if (c2 < -0.5f) continue;
                p.y = SurfY(c2);
                Emit(z, USpray, p, rr * Random.Range(1.8f, 3f) + Vector3.up * Random.Range(0.4f, 0.9f), Random.Range(0.55f, 0.8f), Random.Range(0.5f, 0.85f) * s.qs, UW(Random.Range(0.82f, 0.92f)), 0.88f,
                     Random.Range(0.38f, 0.5f));
            }
            u.mound++; UnderMounds++;
            // the ring wave (WaveStep)
            u.waveAt = now + 0.4f; u.waveR0 = 0.45f * W; u.waveMax = s.hl + UnderWaveReach; u.nextWave = u.waveAt; u.waveLast = u.waveR0; UnderRingWaves++;
            // in the middle of a ford: the water surges up through the hole and washes over the ice round it
            int ice = 0; float rr0 = Mathf.Max(s.hw, 0.6f * s.hl) + 1f;
            for (int k = 0; k < 12; k++)
            {
                float a = k / 12f * 6.2831853f; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (Cls(u.c + d * rr0) == 0f) ice++;
            }
            if (ice >= UnderWashMinDirs && z.HasChannel(UWash))
            {
                u.wash = true; UnderWashes++;
                for (int k = 0; k < 12; k++)
                {
                    float a = (k + Random.Range(-0.3f, 0.3f)) / 12f * 6.2831853f; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float edge = -1f;
                    for (float r = 0.5f; r <= s.hl + 2.5f; r += 0.5f) if (Cls(u.c + d * r) == 0f) { edge = r; break; }
                    if (edge < 0f) continue;
                    var e = u.c + d * edge; var d3 = new Vector3(d.x, 0f, d.y);
                    Emit(z, USpray, new Vector3(e.x, iceY + DramaIceLift, e.y), d3 * Random.Range(2f, 3f) + Vector3.up * Random.Range(1.5f, 2.5f), Random.Range(0.6f, 0.8f),
                         Random.Range(0.6f, 0.9f) * s.qs, UW(0.88f), 0.88f, Random.Range(0.2f, 0.3f));
                    var wp = e + d * Random.Range(0.5f, 1.5f);
                    if (Cls(wp) < -0.5f) continue;
                    Emit(z, UWash, new Vector3(wp.x, iceY + DramaIceLift + 0.03f, wp.y), d3 * Random.Range(0.12f, 0.25f), UnderWashLife * Random.Range(0.85f, 1.15f), Random.Range(1.6f, 2.6f),
                         UnderWashTint, UnderWashAlpha, Random.Range(0.3f, 0.6f));
                    Emit(z, UFoam, new Vector3(e.x, iceY + DramaIceLift + 0.04f, e.y) + d3 * 0.4f, d3 * 0.3f, Random.Range(1.6f, 2.4f), Random.Range(0.7f, 1.1f), UW(0.8f), 0.55f, 0.35f);
                    u.washN++; UnderWashPatches++;
                }
            }
            // the foam patch where it went down, spreading slowly and breaking up
            int nf = 5 + Mathf.RoundToInt(3f * s.wg);
            for (int i = 0; i < nf; i++)
            {
                var r = Random.insideUnitCircle * (0.5f * W); var p = u.c + r; float c2 = Cls(p); if (c2 < -0.5f) continue;
                var d = r.sqrMagnitude > 1e-4f ? r.normalized : Random.insideUnitCircle.normalized;
                Emit(z, UFoam, new Vector3(p.x, FoamY(c2), p.y), new Vector3(d.x, 0f, d.y) * Random.Range(0.15f, 0.35f), Random.Range(4.5f, 6.5f), Random.Range(1.1f, 1.8f) * W * 0.8f,
                     UW(0.82f), 0.7f, 0.15f + 0.1f * i);
                u.foam++; UnderAfterFoam++;
            }
            // a few ice chips that come up and bob
            int nc = 3 + Mathf.RoundToInt(3f * s.wg);
            for (int i = 0; i < nc; i++)
            {
                var r = Random.insideUnitCircle * (0.6f * W); var rr = new Vector3(r.x, 0f, r.y);
                FlingChunk(new Vector3(u.c.x + r.x, iceY - 0.05f, u.c.y + r.y), Vector3.up * Random.Range(1f, 1.8f) + rr * Random.Range(0.3f, 0.8f), Random.Range(0.18f, 0.4f),
                           Random.Range(80f, 200f), false, s.slab, Random.Range(2.5f, 3.8f));   // gone by the chunks' 6 s limit (no pop)
                u.chips++; UnderChips++;
            }
            // afterwards: how long, and the big bursts the pop follows
            float wkk = Mathf.Clamp01(s.wg / 0.9f);
            u.afterEnd = now + Mathf.Lerp(UnderAfterLight, UnderAfterHeavy, wkk); u.nextBurst = now + 0.25f; u.domeK = Mathf.Lerp(0.6f, 1f, wkk);
            u.popN = Mathf.Clamp(UnderPopsMin + (s.wg >= 0.45f ? 1 : 0) + (s.wg >= 0.9f ? 1 : 0), 0, Mathf.Min(4, UnderPopsMax));
            float tp = now + Random.Range(0.9f, 1.5f);
            for (int i = 0; i < u.popN; i++) { u.pop[i] = Mathf.Min(tp, u.afterEnd - 0.8f); tp += Random.Range(0.8f, 1.6f); }
        }

        // ------------------------------------------------------------------ AFTERWARDS
        void After(DSink s, USt u, float t, float now, OpenZFxPlayer z)
        {
            if (!u.bubSaid && now >= u.bubAt)
            {
                u.bubSaid = true; u.bubT = t; UnderSndBubbles++;
                if (AudioDirector.Has(SndBubbles)) USnd(u, SndBubbles, new Vector3(u.c.x, iceY, u.c.y), u.vol, 1.05f - 0.1f * s.wg); else UnderSndMissing++;   // check round: counted
            }
            if (!AudioDirector.Has(SndBubbles) && t >= s.T + 2.2f && !s.last)
            {   // the sound kit not there yet: the last gurgle as before
                s.last = true; Snd2("l10_ford_gurgle", "l10_ice_bubbles", new Vector3(u.c.x, iceY, u.c.y), 0.8f, 0.8f, 0.6f);
            }
            WaveStep(s, u, now, z);
            if (u.popBurstAt > 0f && now >= u.popBurstAt)
            {   // a big burst: its pop, on the frame the dome bursts
                u.popBurstAt = -1f; UnderSndPops++;
                if (u.popSaid < 4) u.popT[u.popSaid] = t; u.popSaid++;
                USnd(u, SndPop, u.popAt, u.vol * Random.Range(0.85f, 1f), Mathf.Lerp(1.12f, 0.88f, Mathf.Clamp01(u.popSize / 1.2f)));
                for (int j = 0; j < 2; j++)
                    Emit(z, USpray, u.popAt + Vector3.up * 0.1f, Vector3.up * Random.Range(1.2f, 2f) + Random.insideUnitSphere * 0.5f, Random.Range(0.45f, 0.6f), Random.Range(0.4f, 0.6f) * u.popSize,
                         UW(0.9f), 0.85f, 0f);
            }
            if (now < u.afterEnd)
            {
                float f = Mathf.Clamp01((now - u.gulpNow) / Mathf.Max(0.5f, u.afterEnd - u.gulpNow));
                if (u.popI < u.popN && now >= u.pop[u.popI] && u.popBurstAt < 0f)
                {   // a big dome with two smaller ones beside it
                    u.popI++; u.big++; UnderBigBursts++;
                    var r = Random.insideUnitCircle * (0.25f * Mathf.Max(1f, s.hl)); var p = u.c + r; float cl = Cls(p);
                    if (cl >= -0.5f)
                    {
                        float size = Random.Range(0.7f, 1f) * UnderDomeBig * u.domeK;
                        var at = new Vector3(p.x, SurfY(cl), p.y);
                        Dome(z, at, size, Random.Range(0.6f, 0.8f), out float burst);
                        for (int j = 0; j < 2; j++) { var q = Random.insideUnitCircle * size; Dome(z, at + new Vector3(q.x, 0f, q.y), size * Random.Range(0.35f, 0.5f), Random.Range(0.4f, 0.55f), out _); }
                        u.popBurstAt = burst; u.popAt = at; u.popSize = size; u.bursts += 3; UnderBubbleBursts += 3;
                    }
                }
                if (now >= u.nextBurst)
                {   // the bubbles: big ones first, then smaller and rarer
                    u.nextBurst = now + Mathf.Lerp(0.18f, 1f, f * f) * Random.Range(0.7f, 1.3f);
                    if (Random.value < Mathf.Lerp(1f, 0.55f, f))
                    {
                        int k = f < 0.3f ? Random.Range(1, 4) : 1;
                        for (int j = 0; j < k; j++)
                        {
                            var r = Random.insideUnitCircle * (0.35f * Mathf.Max(1f, s.hl) * (1f - 0.4f * f)); var p = u.c + r; float cl = Cls(p);
                            if (cl < -0.5f) continue;
                            float size = Mathf.Lerp(UnderDomeBig * 0.8f, UnderDomeSmall, f) * Random.Range(0.6f, 1f) * u.domeK;
                            Dome(z, new Vector3(p.x, SurfY(cl), p.y), size, Random.Range(0.4f, 0.65f), out _);
                            u.bursts++; UnderBubbleBursts++;
                        }
                    }
                }
            }
            else if (u.popBurstAt < 0f && now >= u.afterEnd + 1f && !u.done)
            {
                u.done = true; UnderDone++;
                var sb = new System.Text.StringBuilder(96);
                for (int i = 0; i < Mathf.Min(4, u.popSaid); i++) { if (i > 0) sb.Append(' '); sb.Append(u.popT[i].ToString("F2")); }
                UnderLast = $"[OpenZ] L10 sink under: {s.type} #{s.id} impact at {u.impactT:F2} s (crown {u.crown} streaks, column {u.column} puffs, deck slap {u.slap}), going down {u.gulpT - u.impactT:F2} s (foam band {u.band} puffs, corner bursts {u.cornerN}, deck pour {u.pour}, bubbles {u.bubbles}), gulp at {u.gulpT:F2} s (mound {u.mound}, ring wave {u.waveR0:F1} -> {u.waveMax:F1} m, wash {(u.wash ? u.washN + " patches" : "no (open water round it)")}), after {u.afterEnd - u.gulpNow:F1} s (bubble domes {u.bursts}, big bursts {u.big}, foam {u.foam}, chips {u.chips}); sounds asked (s after the break): impact {u.impactT:F2}, rush {u.rushT:F2}, gulp {u.gulpT:F2}, bubbles {u.bubT:F2}, pops {(u.popSaid > 0 ? sb.ToString() : "none")}; rows {(AudioDirector.Has(SndImpact) && AudioDirector.Has(SndPop) ? "present" : "MISSING (old gurgles used)")}, vol {u.vol:F2}, night floor {UnderNightNow:F2}";
                Debug.Log(UnderLast);
            }
        }

        /// <summary>The ring wave: an uneven front of low white water running out from the mound; it kicks and shoves the floes as it passes.</summary>
        void WaveStep(DSink s, USt u, float now, OpenZFxPlayer z)
        {
            if (u.waveAt < 0f || now < u.waveAt || now < u.nextWave) return;
            float front = u.waveR0 + UnderWaveSpeed * (now - u.waveAt);
            if (front > u.waveMax) { u.waveAt = -1f; return; }
            u.nextWave = now + 0.08f;
            float ff = Mathf.Clamp01((front - u.waveR0) / Mathf.Max(0.5f, u.waveMax - u.waveR0));
            int n = 5 + Mathf.RoundToInt(3f * (1f - ff));
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * 6.2831853f; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var p = new Vector2(u.c.x, u.c.y) + new Vector2(d.x, d.z) * (front * Random.Range(0.92f, 1.08f)); float cl = Cls(p);
                if (!WetCls(cl)) continue;
                Emit(z, USpray, new Vector3(p.x, SurfY(cl), p.y), d * Random.Range(1.5f, 2.5f) + Vector3.up * Random.Range(0.4f, 1f) * (1f - 0.6f * ff), Random.Range(0.4f, 0.55f),
                     Random.Range(0.35f, 0.6f) * (1f - 0.5f * ff) * s.qs, UW(Random.Range(0.8f, 0.9f)), 0.8f * (1f - 0.6f * ff), 0f);
                if (i % 2 == 0)
                    Emit(z, UFoam, new Vector3(p.x, FoamY(cl), p.y), d * 0.4f, Random.Range(1f, 1.4f), Random.Range(0.6f, 0.9f) * (1f - 0.4f * ff), UW(0.8f), 0.6f * (1f - 0.5f * ff), 0f);
            }
            var v = s.slab; if (v == null || v.ffx.Count == 0) return;
            for (int i = 0; i < v.parts.Count && i < v.ffx.Count; i++)
            {
                var pt = v.parts[i]; if (!pt.t) continue;
                var fp = pt.t.position; var dd = new Vector2(fp.x - u.c.x, fp.z - u.c.y); float dist = dd.magnitude;
                if (dist < u.waveLast - 0.3f || dist > front + 0.5f) continue;                                // the front passes it now
                var f = v.ffx[i]; float k = 1f - ff;
                f.kick = Mathf.Max(f.kick, 0.85f * k);
                var away = dist > 0.01f ? dd / dist : Vector2.right;
                f.push += new Vector3(away.x, 0f, away.y) * (0.35f * k);
                if (f.push.sqrMagnitude > 1.8f * 1.8f) f.push = f.push.normalized * 1.8f;
            }
            u.waveLast = front;
        }
    }
}

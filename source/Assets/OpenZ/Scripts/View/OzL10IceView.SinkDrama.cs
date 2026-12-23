using System.Collections.Generic;
using System.Reflection;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                   
                                                                                                                                                 
                                                                                                                                                 
                                                                                                                               
                                                                                                                                            
                                                                                                                                                
                                                                                                                             
                                                                                                                                         
                                                                                                                                          
                                                                                                                                                 
                                                                                                                                            
                                                                                                                                             
                                                                                                                                            
                                                                                                                                               
                                                                                                                                              
                                                                                              
                                                                                                                                             
                                                                                                                                             
                                                                                                                                            
                                                                                                                                              
                                                                                                                                              
                                                                                                                                            
                                                                                                                       
                                                                                                                                                
                                                                                                                                                  
                                                                                                                                            
                                                                                                                                                 
                  
    public sealed partial class OzL10IceView
    {
        /// <summary>THE switch of kit l10_sink_drama (read at every sinking). false = the sinking of kit l10_ford_fx exactly.</summary>
        public static bool SinkDrama = true;
                                                                                                                                              
                                                                                                                                        
                                              
        public const float SinkTotalSeconds = 3.9f;
        /// <summary>The same time before this kit (kit l10_ford_fx: 0.35 + hang 1.3 + under 2.8 s for the Mammoth).</summary>
        public const float SinkTotalSecondsBefore = 4.45f;
        /// <summary>The phases (s), light .. heavy: the lurch, the hang on the edge, the slip into the water, the plunge under.</summary>
        public static float DramaLurch = 0.25f, DramaHangLight = 0.4f, DramaHangHeavy = 0.65f, DramaSlipLight = 0.8f, DramaSlipHeavy = 1.0f, DramaUnderLight = 1.2f, DramaUnderHeavy = 2.0f;
        /// <summary>Tilt (deg): the lurch, its overshoot, the hang, the steepest at the end of the slip (light .. heavy), more while going under;
        /// rate limits (deg/s, m/s); held tilt / drop while the hull is still over drawn ice.</summary>
        public static float DramaLurchDeg = 7f, DramaLurchRebound = 2f, DramaHangDeg = 9f, DramaTiltLight = 40f, DramaTiltHeavy = 34f, DramaUnderExtraDeg = 6f,
            DramaTiltRate = 90f, DramaDownRate = 4.5f, DramaIceTilt = 3f, DramaIceDown = 0.05f;
        /// <summary>Longest slide (m), the slide's peak speed (m/s), the largest swing (deg, light .. heavy), seconds it keeps sinking after it
        /// is under, the margin (m) round any ice / slab tile that still counts as drawn ice.</summary>
        public static float DramaMaxSlide = 5f, DramaSlidePeak = 3.4f, DramaYawLight = 20f, DramaYawHeavy = 12f, DramaAfter = 2.6f, DramaIceMargin = 1.2f;
                                                                                                                                                   
                                                                                                                                                 
                                                                                                                                             
                                                                                                                                              
                                                                                                                                                      
        public static float DramaHoleCone = 0.5f;
        /// <summary>What one footprint point counts in the search: on land, on drawn ice (water 0.7 .. 1).</summary>
        public static float DramaLandScore = -2.5f, DramaIceScore = -1.2f;
        /// <summary>Spawn height over the water line (m) where ice or floes are drawn (else 0.06 m): no splash drawn under the ice.</summary>
        public static float DramaIceLift = 0.22f;
        /// <summary>The break: Jet size per fx scale at the water-side edge, at its two corners; the crown (Drops size per fx scale).</summary>
        public static float DramaJetK = 0.44f, DramaCornerJetK = 0.27f, DramaCrownK = 0.9f;
        /// <summary>Going down: the foam collar's tick (s), puffs per tick, puff size (m), foam patch size (m).</summary>
        public static float DramaCollarTick = 0.1f, DramaCollarPuffs = 5f, DramaCollarSize = 0.7f, DramaCollarFoam = 1.5f;
        /// <summary>Under: bubble domes (heavy; light 14), over how many seconds; the foam patches' size (m).</summary>
        public static float DramaBoilDomes = 20f, DramaBoilSeconds = 1.6f, DramaBoilFoam = 1.8f;
        /// <summary>Snow dust: puffs (heavy), size (m), alpha; the deck's shake-off puffs.</summary>
        public static float DramaDustPuffs = 26f, DramaDustSize = 1.8f, DramaDustAlpha = 0.4f, DramaShakePuffs = 9f;
        /// <summary>Ice plates flung at the break (light .. Mammoth), and plates broken off where the hull rides over drawn ice (at most).</summary>
        public static float DramaChunksLight = 10f, DramaChunksHeavy = 34f, DramaPathPlates = 10f;
                                                               
        public static int DramaSinks, DramaBursts, DramaChunksFlung, DramaCrowdDodges, DramaSnowPuffs, DramaCollarMade, DramaCornerSplashes, DramaBoilDomesMade,
            DramaPlates, DramaNoClear, DramaTurretFrozen, DramaGatedFrames;
        public static float DramaLastSlide, DramaLastScale, DramaLastLeadClear, DramaLastAllClear;
        public static string DramaLast = "";

        /// <summary>Plunge to fully under for a vehicle type (s).</summary>
        public static float SinkSecondsOf(string type)
        {
            float wg = Weight(type);
            return DramaLurch + Mathf.Lerp(DramaHangLight, DramaHangHeavy, wg) + Mathf.Lerp(DramaSlipLight, DramaSlipHeavy, wg) + Mathf.Lerp(DramaUnderLight, DramaUnderHeavy, wg);
        }

        static readonly Color SnowDust = new Color(0.80f, 0.85f, 0.92f);

        sealed class DSink
        {
            public Transform t; public UnitView v; public ZObject o; public int id; public string type;
            public Vector3 p0, fwd, right, dir, axis; public Quaternion r0;
            public float t0, wg, k, qs, ph, L, H, S, U, T, tiltMax, slide, yaw, downFull, tDec, wet0, wet1, nextBub, kickAmt, kickEnd, shoveEnd;
            public float slideStart, slideDur, leadClear, allClear, tiltNow, downNow, nextCollar, nextPlate;
            public float hl, hw, cx, cz, top, reach;   // the hull's drawn footprint in its own yaw frame (half length / width, centre offset), deck height, reach
            public Vector2 c0, end;                    // footprint centre at the start, and where it goes under
            public bool decided, slipSplash, awash, gulp, last, boilFoam; public int boils, boilN, corners, fi, plates;
            public Transform tur; public Quaternion turLocal;
            public SlabView slab;
            public USt u; public float glNow = 1f;     // polish round 2 (OzL10IceView.SinkUnder.cs): the going-under; how far the leading end is free of drawn ice (1 = free)
        }
        readonly List<DSink> dSinks = new List<DSink>();

                                                                                                                                       
        static FieldInfo fTurret; static bool fTurretLooked;
        static Transform TurretOf(UnitView v)
        {
            if (!fTurretLooked) { fTurretLooked = true; try { fTurret = typeof(UnitView).GetField("turret", BindingFlags.NonPublic | BindingFlags.Instance); } catch { fTurret = null; } }
            if (fTurret == null || !v) return null;
            try { return fTurret.GetValue(v) as Transform; } catch { return null; }
        }

        // ------------------------------------------------------------------ start (from StartSinkFx)
        bool StartSinkDrama(ZObject o, UnitView v, Vector3 p)
        {
            if (o == null || !v) return false;
            var t = v.transform; float wg = Weight(o.Type);
            var fwd = t.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            var s = new DSink
            {
                t = t, v = v, o = o, id = o.Id, type = o.Type, p0 = t.position, r0 = t.rotation, fwd = fwd, right = Vector3.Cross(Vector3.up, fwd),
                t0 = Time.time, wg = wg, ph = Mathf.Repeat(o.Id * 0.618034f, 1f) * 6.2831853f,
            };
            s.L = DramaLurch; s.H = Mathf.Lerp(DramaHangLight, DramaHangHeavy, wg); s.S = Mathf.Lerp(DramaSlipLight, DramaSlipHeavy, wg); s.U = Mathf.Lerp(DramaUnderLight, DramaUnderHeavy, wg);
            s.T = s.L + s.H + s.S + s.U;
            s.slideStart = s.L + 0.5f * s.H; s.slideDur = 0.5f * s.H + s.S + 0.4f * s.U;               // it starts to slide in the hang, has slid all the way 40 % into the plunge
            s.tiltMax = Mathf.Lerp(DramaTiltLight, DramaTiltHeavy, wg);
            Measure(s);
            s.k = Mathf.Clamp(0.45f + 0.55f * wg + 0.12f * (s.hl + s.hw - 3f), 0.45f, 1.4f);
            s.qs = Mathf.Clamp(Mathf.Sqrt(s.k) / 1.06f, 0.6f, 1.1f);
            s.boilN = Mathf.RoundToInt(Mathf.Lerp(14f, DramaBoilDomes, Mathf.Clamp01(wg / 0.8f)));
            s.c0 = new Vector2(s.p0.x, s.p0.z) + new Vector2(s.right.x, s.right.z) * s.cx + new Vector2(s.fwd.x, s.fwd.z) * s.cz;
            s.end = s.c0; s.leadClear = s.allClear = 0f;
            s.downFull = Mathf.Max(2.0f, (s.p0.y - iceY) + s.reach + 0.3f);   // at T the pivot is a whole reach under the water line: nothing above it, any tilt
            var tur = TurretOf(v);
            if (tur && tur != t && tur.IsChildOf(t)) { s.tur = tur; s.turLocal = Quaternion.Inverse(t.rotation) * tur.rotation; DramaTurretFrozen++; }   // fix round: the turret stays as it was at the break
            v.HoldForDeath(s.T + DramaAfter + 0.6f);
            s.u = new USt { vol = Mathf.Lerp(UnderVolLight, UnderVolHeavy, Mathf.Clamp01(wg / 0.8f)) };   // polish round 2: the going-under (sound volume per vehicle; check round: heavy, Bizon, Mammoth full)
            dSinks.Add(s); DramaSinks++;
            Snd2("l10_ford_plunge", "l10_ice_sink", p, 1f, 1f, 1.05f - 0.3f * wg);                      // the same plunge as before
            return true;
        }

        /// <summary>The hull's drawn size in its own yaw frame: every mesh's own box (8 corners in the world), flat decals left out.</summary>
        void Measure(DSink s)
        {
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f, y1 = 0f, reach = 0f; bool any = false;
            var rs = s.v.GetComponentsInChildren<Renderer>();
            foreach (var r in rs)
            {
                if (!r || !r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                var wb = r.bounds; if (wb.size.y < 0.06f) continue;                                         // a selection ring, a shadow blob
                var mf = r is MeshRenderer ? r.GetComponent<MeshFilter>() : null;
                bool local = mf && mf.sharedMesh;
                var b = local ? mf.sharedMesh.bounds : wb;
                for (int c = 0; c < 8; c++)
                {
                    var q = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z);
                    if (local) q = r.transform.TransformPoint(q);
                    q -= s.p0;
                    float lx = Vector3.Dot(q, s.right), lz = Vector3.Dot(q, s.fwd);
                    x0 = Mathf.Min(x0, lx); x1 = Mathf.Max(x1, lx); z0 = Mathf.Min(z0, lz); z1 = Mathf.Max(z1, lz); y1 = Mathf.Max(y1, q.y);
                    reach = Mathf.Max(reach, q.magnitude); any = true;
                }
            }
            if (!any) { s.hw = 1f; s.hl = 1.6f; s.cx = s.cz = 0f; s.top = 1.2f; s.reach = 2.5f; return; }
            s.hw = Mathf.Clamp((x1 - x0) * 0.5f, 0.5f, 3f); s.hl = Mathf.Clamp((z1 - z0) * 0.5f, 0.7f, 4.5f);
            s.cx = Mathf.Clamp((x0 + x1) * 0.5f, -1f, 1f); s.cz = Mathf.Clamp((z0 + z1) * 0.5f, -1.5f, 1.5f);
            s.top = Mathf.Clamp(y1, 0.5f, 4f); s.reach = Mathf.Clamp(reach, 1f, 12f);
        }

        // ------------------------------------------------------------------ where the water is
        /// <summary>What the tiles hold at world (x, z): 1 the open hole, 0.9 open water, 0.8 a slab the rules broke that the view does not
        /// draw yet, 0.55 the ice sheet, 0.5 the broken slab's rim outside the hole, 0.4 a whole slab of a ford, -1 land.</summary>
        float Wet(Vector2 q)
        {
            int tx = Mathf.FloorToInt(q.x * 0.5f), ty = Mathf.FloorToInt(-q.y * 0.5f);
            var c = w.Map.ClassAt(tx, ty);
            if (c != ZClass.Water && c != ZClass.DeepWater) return -1f;
            int si = w.IceSlabIndex(tx, ty);
            if (si >= 0 && si < slabs.Count)
            {
                var v = slabs[si];
                if (!v.s.Broken) return 0.4f;
                if (!v.broken || !v.polyOk) return 0.8f;
                return InPoly(v, q) ? 1f : 0.5f;
            }
            int k = w.Map.IceKind(tx, ty);
            return k == 2 || k == 3 ? 0.55f : 0.9f;
        }

        /// <summary>Fix round: what the CAMERA sees at (x, z): 1 the hole, 0.9 open water with no ice or slab tile within DramaIceMargin m (the
        /// drawn skirt reaches past its tiles), 0.7 open water by a bank, 0.6 a slab breaking now, 0.2 open water beside drawn ice, 0 drawn
        /// ice (the sheet, a slab's rim, a whole slab), -1 land.</summary>
        float Cls(Vector2 q)
        {
            float wv = Wet(q);
            if (wv < -0.5f) return -1f;
            if (wv >= 0.95f) return 1f;
            if (wv < 0.6f) return 0f;
            if (wv < 0.85f) return 0.6f;
            bool ice = false, land = false; float m = DramaIceMargin;
            for (int k = 0; k < 4; k++)
            {
                var o = k == 0 ? new Vector2(m, 0f) : k == 1 ? new Vector2(-m, 0f) : k == 2 ? new Vector2(0f, m) : new Vector2(0f, -m);
                float n = Wet(q + o);
                if (n < -0.5f) land = true; else if (n < 0.6f) ice = true;
            }
            return ice ? 0.2f : land ? 0.7f : 0.9f;
        }
        /// <summary>The hull may go down here: the hole, clear open water (a bank close by allowed), a slab breaking now.</summary>
        static bool ClearCls(float c) => c >= 0.55f;
        /// <summary>Water may be thrown up / foam may lie here (not on land, not on drawn ice).</summary>
        static bool WetCls(float c) => c >= 0.15f;
        /// <summary>Spawn height over the water line the camera sees: over clear open water just above it; where ice, a skirt or floes are
        /// drawn (the hole holds floes) lifted, so nothing is drawn under the ice.</summary>
        float SurfY(float c) => iceY + (c >= 0.85f && c < 0.95f ? 0.06f : DramaIceLift);
        static float Score(float c) => c < -0.5f ? DramaLandScore : c < 0.1f ? DramaIceScore : c;

        void Axes(DSink s, float yaw, out Vector2 R, out Vector2 F)
        {
            var r3 = Quaternion.AngleAxis(yaw, Vector3.up) * s.right; var f3 = Quaternion.AngleAxis(yaw, Vector3.up) * s.fwd;
            R = new Vector2(r3.x, r3.z); F = new Vector2(f3.x, f3.z);
        }

        /// <summary>The hull's footprint centred at e: the mean score of 15 points (5 along x 3 across, 90 % / 85 % out).</summary>
        float Foot(DSink s, Vector2 e, float yaw)
        {
            Axes(s, yaw, out var R, out var F); float sum = 0f;
            for (int i = -2; i <= 2; i++)
                for (int j = -1; j <= 1; j++)
                    sum += Score(Cls(e + R * (j * 0.85f * s.hw) + F * (i * 0.45f * s.hl)));
            return sum / 15f;
        }

        bool AllClear(DSink s, Vector2 e, float yaw)
        {
            Axes(s, yaw, out var R, out var F);
            for (int i = -2; i <= 2; i++)
                for (int j = -1; j <= 1; j++)
                    if (!ClearCls(Cls(e + R * (j * 0.85f * s.hw) + F * (i * 0.45f * s.hl)))) return false;
            return true;
        }

        /// <summary>The hull's leading end (toward d) is over water it may dip into.</summary>
        bool LeadClear(DSink s, Vector2 e, float yaw, Vector2 d)
        {
            Axes(s, yaw, out var R, out var F); var pp = new Vector2(-d.y, d.x);
            float ext = Mathf.Abs(Vector2.Dot(d, F)) * s.hl + Mathf.Abs(Vector2.Dot(d, R)) * s.hw, wid = Mathf.Abs(Vector2.Dot(pp, F)) * s.hl + Mathf.Abs(Vector2.Dot(pp, R)) * s.hw;
            for (int j = -1; j <= 1; j++) if (!ClearCls(Cls(e + d * (0.85f * ext) + pp * (j * 0.6f * wid)))) return false;
            return true;
        }

        /// <summary>How much a hull ending at e would sit in the place of another sinking hull (0 none).</summary>
        float Crowd(DSink s, Vector2 e)
        {
            float pen = 0f, rs = Mathf.Max(s.hw, 0.5f * s.hl);
            foreach (var o2 in dSinks)
            {
                if (o2 == s || !o2.decided || Time.time - o2.t0 > o2.T + 0.5f) continue;
                float r = rs + Mathf.Max(o2.hw, 0.5f * o2.hl), d = (e - o2.end).magnitude;
                if (d < r) pen += 0.6f * (1f - d / r);
            }
            return pen;
        }

        SlabView FindHole(DSink s)
        {
            SlabView hv = null; float bd = 1e9f;
            foreach (var sv in slabs)
            {
                if (!sv.broken || !sv.polyOk || !w.IceTouches(s.o, sv.s)) continue;
                float d2 = (s.c0 - sv.hc).sqrMagnitude; if (d2 < bd) { bd = d2; hv = sv; }
            }
            return hv;
        }

        const int DirN = 20;
        static float YawAt(float sl) => Mathf.Min(1f, sl / 1.5f + 0.3f);

        void Decide(DSink s, SlabView hv, float t)
        {
            s.decided = true; s.slab = hv; s.tDec = t;
            var c = s.c0;
            var toHole = Vector2.zero;
            if (hv != null) { toHole = hv.hc - c; toHole = toHole.sqrMagnitude > 0.04f ? toHole.normalized : Vector2.zero; }
            uint hs = (uint)s.id * 2654435761u ^ 0x5BD1E995u; float sa = (hs >> 8 & 0xFFFF) / 65536f * 6.2831853f;
            var seed = new Vector2(Mathf.Cos(sa), Mathf.Sin(sa));
            float maxSl = Mathf.Min(DramaMaxSlide, DramaSlidePeak * s.slideDur / 1.5f);               // smoothstep: peak speed 1.5 x the mean
            float yawMax = Mathf.Lerp(DramaYawLight, DramaYawHeavy, Mathf.Clamp01(s.wg / 0.8f));
            float w0 = Foot(s, c, 0f), best = -1e9f, bs = 0f, bw = w0, by = 0f; var bd = seed; bool crowded = false;
            for (int yi = 0; yi < 3; yi++)
            {   // a small swing only (fix round: a 60 t tank does not pirouette)
                float yaw = yi == 0 ? 0f : yi == 1 ? yawMax : -yawMax;
                for (int a = 0; a < DirN; a++)
                {
                    float ang = a * (6.2831853f / DirN); var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    if (toHole.sqrMagnitude > 0.5f && Vector2.Dot(d, toHole) < DramaHoleCone) continue;            // kit l10_sink_no_slide: down into the hole the ice made, never off sideways to other water
                    float ws = -9f, ss = 0f; bool off = Wet(c) > -0.5f;
                    for (int k = 0; k <= 24; k++)
                    {
                        float sl = k * 0.25f; if (sl > maxSl + 1e-3f) break;
                        var e = c + d * sl; float we = Wet(e);
                        if (we < -0.5f && off) break;                                                    // never back onto a bank once off it
                        if (we > -0.5f) off = true;
                        float W = Foot(s, e, yaw * YawAt(sl));
                        if (W > ws + 0.015f) { ws = W; ss = sl; }
                        if (W >= 0.88f) break;                                                           // the shortest slide that is all clear water
                    }
                    if (ss < 0.4f && Wet(c + d * 0.4f) > -0.5f) { float W4 = Foot(s, c + d * 0.4f, yaw * YawAt(0.4f)); if (W4 >= ws - 0.04f) { ss = 0.4f; ws = Mathf.Max(ws, W4); } }   // a hull in the middle still moves a little its way
                    float crowd = Crowd(s, c + d * ss);
                    float score = ws - 0.035f * ss - 0.002f * Mathf.Abs(yaw) + 0.12f * Vector2.Dot(d, toHole) + 0.05f * Vector2.Dot(d, seed) - crowd;
                    if (score > best) { best = score; bd = d; bs = ss; bw = ws; by = yaw * YawAt(ss); crowded = crowd > 0f; }
                }
            }
            if (Crowd(s, c) > 0f && !crowded) DramaCrowdDodges++;
            s.dir = new Vector3(bd.x, 0f, bd.y); s.axis = Vector3.Cross(Vector3.up, s.dir); s.slide = bs; s.wet0 = w0; s.wet1 = bw; s.yaw = by; s.end = c + bd * bs;
            // where along the path the leading end, then the whole hull, is over water it may go into (before that it rides ON the ice)
            bool leadSet = false, allSet = false;
            for (int k = 0; k <= 24; k++)
            {
                float sl = Mathf.Min(k * 0.25f, bs); float f = bs > 0.01f ? sl / bs : 1f; var e = c + bd * sl;
                if (!leadSet && LeadClear(s, e, by * f, bd)) { s.leadClear = sl; leadSet = true; }
                if (AllClear(s, e, by * f)) { s.allClear = sl; allSet = true; if (!leadSet) { s.leadClear = sl; leadSet = true; } break; }
                if (sl >= bs) break;
            }
            if (!allSet) { s.allClear = bs; DramaNoClear++; }
            if (!leadSet) s.leadClear = bs;
            string holeNote = hv == null ? ", no hole found (tiles only)" : toHole.sqrMagnitude < 0.5f ? ", hull over the hole centre (any direction, max " + DramaMaxSlide.ToString("F2") + " m)" : ", hole at " + Mathf.Repeat(Mathf.Atan2(toHole.x, toHole.y) * Mathf.Rad2Deg, 360f).ToString("0") + " deg (no_slide cone " + DramaHoleCone.ToString("F2") + ", max " + DramaMaxSlide.ToString("F2") + " m)";                                             
            DramaLastSlide = bs; DramaLastScale = s.k; DramaLastLeadClear = s.leadClear; DramaLastAllClear = s.allClear;
            float deg = Mathf.Repeat(Mathf.Atan2(bd.x, bd.y) * Mathf.Rad2Deg, 360f);                     // 0 = +z (up the map), 90 = +x
            DramaLast = $"[OpenZ] L10 sink drama: {s.type} #{s.id} tips toward {deg:0} deg ({bd.x:F2}, {bd.y:F2}), slide {bs:F2} m, swing {by:0} deg, footprint score {w0:F2} -> {bw:F2}, lead end clear at {s.leadClear:F2} m, whole hull clear at {s.allClear:F2} m{(allSet ? "" : " (NO clear water in reach)")}, hull {2f * s.hl:F1} x {2f * s.hw:F1} m, fx scale {s.k:F2}, turret {(s.tur ? "frozen" : "not found")}, under at {s.T:F2} s{holeNote}{(Crowd(s, s.end) > 0f ? ", next to another hull" : "")}";
            Debug.Log(DramaLast);
            DramaBurst(s);
            KickFloes(s, 0.9f, true);
        }

        // ------------------------------------------------------------------ the frame (from SinkStepFx, LateUpdate)
        void SinkStepDrama()
        {
            if (dSinks.Count == 0 && chunkLive == 0) return;
            float now = Time.time, dt = Time.deltaTime; bool searched = false;
            UNight();                                                                                      // polish round 2: the water puffs' night floor follows the night grade
            for (int i = dSinks.Count - 1; i >= 0; i--)
            {
                var s = dSinks[i]; float t = now - s.t0;
                bool after = SinkUnder && s.u != null && s.u.gulp && !s.u.done;                           // polish round 2: the bubbles go on after the hull is put away
                if (s.u != null && s.u.hidden) { if (after) UnderAfterOnly(s, t, now); if (!after || s.u.done) dSinks.RemoveAt(i); continue; }
                if (!s.t || !s.v) { if (after) { s.u.hidden = true; continue; } dSinks.RemoveAt(i); continue; }
                if (t > s.T + DramaAfter) { s.v.Hide(); if (after) { s.u.hidden = true; continue; } dSinks.RemoveAt(i); continue; }   // put away deep in the dark water
                if (!s.decided && !searched) { var hv = FindHole(s); if (hv != null || t > 0.25f) { Decide(s, hv, t); searched = true; } }   // at most one search a frame
                Pose(s, t, dt);
                DuringFx(s, t, now);
            }
            StepChunks(dt);
        }

        float SlideNow(DSink s, float t)
        {
            float sp = Mathf.Clamp01((t - s.slideStart) / Mathf.Max(0.1f, s.slideDur)); sp = sp * sp * (3f - 2f * sp);
            float g = s.decided ? (s.tDec > 0.05f ? Mathf.Clamp01((t - s.tDec) / 0.15f) : 1f) : 0f;
            return g * s.slide * sp;
        }

        void Pose(DSink s, float t, float dt)
        {
            float a = Mathf.Clamp01(t / s.L), h = Mathf.Clamp01((t - s.L) / s.H), sl = Mathf.Clamp01((t - s.L - s.H) / s.S), u = Mathf.Clamp01((t - s.L - s.H - s.S) / s.U);
            float ea = 1f - (1f - a) * (1f - a) * (1f - a);                                             // the lurch: sudden, then held
            float sh = h * h * (3f - 2f * h), ss = sl * sl * (3f - 2f * sl), su = u * u * (3f - 2f * u);
            float g = s.decided ? (s.tDec > 0.05f ? Mathf.Clamp01((t - s.tDec) / 0.15f) : 1f) : 0f;   // no snap when the hole came late
            float slideNow = SlideNow(s, t);
            float rock = t > s.L ? Mathf.Sin((t - s.L) * 7.5f + s.ph) * Mathf.Exp(-(t - s.L) * 2.5f) * (1f - ss) : 0f;   // it rocks on the edge
            float tilt = DramaLurchDeg * ea + DramaLurchRebound * Mathf.Sin(Mathf.PI * a) * (1f - h) + (DramaHangDeg - DramaLurchDeg) * sh + rock
                       + (s.tiltMax - DramaHangDeg) * ss + DramaUnderExtraDeg * su;
            float bob = 0.03f * Mathf.Sin(t * 4.2f + s.ph) * ea * (1f - u);
            float down = 0.12f * ea + 0.04f * Mathf.Sin(Mathf.PI * a) + 0.08f * sh + 0.35f * ss + (s.downFull - 0.55f) * Mathf.Pow(u, 1.5f)
                       + Mathf.Clamp01((t - s.T) / Mathf.Max(0.1f, DramaAfter)) * 1.3f - bob;
            if (t < s.L + s.H + s.S + 0.5f * s.U)
            {   // fix round: while its leading end / any part is still over DRAWN ice it rides on top of it (never under an ice mesh)
                float gl = s.decided ? Mathf.Clamp01(1f - (s.leadClear - slideNow) / 0.5f) : 1f;
                float ga = s.decided ? Mathf.Clamp01(1f - (s.allClear - slideNow) / 0.6f) : 1f;
                if (gl < 1f || ga < 1f) DramaGatedFrames++;
                s.glNow = gl;
                tilt = Mathf.Min(tilt, Mathf.Lerp(DramaIceTilt, 90f, gl));
                down = Mathf.Min(down, Mathf.Lerp(DramaIceDown, 99f, ga));
            }
            s.tiltNow = Mathf.MoveTowards(s.tiltNow, g * tilt, DramaTiltRate * dt);
            s.downNow = Mathf.MoveTowards(s.downNow, down, DramaDownRate * dt);
            if (t >= s.T && s.downNow < s.downFull) s.downNow = Mathf.MoveTowards(s.downNow, s.downFull + 1.3f, DramaDownRate * 1.5f * dt);
            float roll = (1.2f * Mathf.Sin(t * 3.1f + s.ph) + 0.6f * Mathf.Sin(t * 5.3f + 2f * s.ph)) * ea * (1f - su);
            var dir = s.decided ? s.dir : s.fwd; var axis = s.decided ? s.axis : s.right;
            float sp = s.slide > 0.01f ? slideNow / s.slide : g;
            var qy = Quaternion.AngleAxis(s.yaw * sp, Vector3.up);                                       // a small swing, eased with the slide
            s.t.rotation = Quaternion.AngleAxis(roll, dir) * Quaternion.AngleAxis(s.tiltNow, axis) * qy * s.r0;
            var off = s.right * s.cx + s.fwd * s.cz;                                                     // it swings round its footprint's middle (as Decide measured)
            s.t.position = s.p0 + dir * slideNow + Vector3.down * s.downNow + (off - qy * off);
            if (s.tur) s.tur.rotation = s.t.rotation * s.turLocal;                                       // fix round: the turret frozen to the hull
        }

        /// <summary>Where the hull's footprint is now, flat (the slide so far).</summary>
        Vector2 CentreNow(DSink s)
        {
            var x = s.t.position + s.t.rotation * Quaternion.Inverse(s.r0) * (s.right * s.cx + s.fwd * s.cz);
            return new Vector2(x.x, x.z);
        }

        /// <summary>Point u01 on the hull's outline (a rounded rectangle grown by `grow` m) at the start yaw, and its outward normal.</summary>
        void Perim(DSink s, Vector2 c, float u01, float grow, out Vector2 p, out Vector2 n)
        {
            float th = u01 * 6.2831853f, cs = Mathf.Cos(th), sn = Mathf.Sin(th);
            float ax = s.hw + grow, az = s.hl + grow;
            float lx = Mathf.Clamp(cs * ax * 1.2f, -ax, ax), lz = Mathf.Clamp(sn * az * 1.2f, -az, az);
            var R = new Vector2(s.right.x, s.right.z); var F = new Vector2(s.fwd.x, s.fwd.z);
            p = c + R * lx + F * lz;
            n = (R * (cs / ax) + F * (sn / az)).normalized;
        }

        static void Emit(OpenZFxPlayer z, string ch, Vector3 p, Vector3 v, float life, float size, Color c, float alpha, float delay)
        {
            if (delay > 0f) z.EmitChannel(ch, p, v, life, size, c, alpha, delay); else z.EmitChannel(ch, p, v, life, size, c, alpha);
        }

        static bool SplashCh(out OpenZFxPlayer z)
        {
            z = OpenZFxPlayer.I;
            return z && z.isActiveAndEnabled && z.HasChannel(OzWaterSplash.Column) && z.HasChannel(OzWaterSplash.Drop) && z.HasChannel(OzWaterSplash.Mist);
        }

        // ------------------------------------------------------------------ beat 1: the slab gives way
        void DramaBurst(DSink s)
        {
            DramaBursts++;
            var c = s.c0; var d2 = new Vector2(s.dir.x, s.dir.z); var pp = new Vector2(-d2.y, d2.x);
            var R = new Vector2(s.right.x, s.right.z); var F = new Vector2(s.fwd.x, s.fwd.z);
            float ext = Mathf.Abs(Vector2.Dot(d2, F)) * s.hl + Mathf.Abs(Vector2.Dot(d2, R)) * s.hw, wid = Mathf.Abs(Vector2.Dot(pp, F)) * s.hl + Mathf.Abs(Vector2.Dot(pp, R)) * s.hw;
            // the burst: a tall column at the water-side edge (just outside the hull, so it is not hidden under it), two at that side's corners
            var tip = c + d2 * (ext + 0.45f);
            float jet = Mathf.Clamp(DramaJetK * s.k, 0.22f, 0.62f), cj = Mathf.Clamp(DramaCornerJetK * s.k, 0.14f, 0.38f);
            OzWaterSplash.Jet(new Vector3(tip.x, SurfY(Cls(tip)), tip.y), jet, 0.02f, WaterWhite);
            for (int side = -1; side <= 1; side += 2)
            {
                var cp = c + d2 * (0.8f * ext) + pp * (side * (wid + 0.35f));
                OzWaterSplash.Jet(new Vector3(cp.x, SurfY(Cls(cp)), cp.y), cj, side < 0 ? 0.08f : 0.16f, WaterWhite);
            }
            // the crown: splashes all round the hull outline, thrown 2-3 m out (not on land: the snow dust takes those)
            int nc = Mathf.Clamp(Mathf.RoundToInt(2f + 9.5f * s.k), 6, 14); float cs = Mathf.Clamp(DramaCrownK * s.k, 0.55f, 1.15f);
            for (int i = 0; i < nc; i++)
            {
                Perim(s, c, (i + 0.5f * Mathf.Repeat(s.ph, 1f)) / nc, 0.5f, out var p, out var n);
                float cl = Cls(p); if (!WetCls(cl) && cl != 0f) continue;                              // land: no water there
                OzWaterSplash.Drops(new Vector3(p.x, SurfY(cl), p.y), cs, s.k >= 0.9f ? 10 : 8, WaterWhite);
            }
            if (SplashCh(out var z))
                for (int i = 0; i < 4; i++)
                {   // mist off the burst, drifting with the wind
                    var at = new Vector3(tip.x, SurfY(1f) + 1.2f * s.qs, tip.y) + new Vector3(pp.x, 0f, pp.y) * Random.Range(-wid, wid);
                    Emit(z, OzWaterSplash.Mist, at, Wind() + Vector3.up * 0.5f + s.dir * 0.6f, Random.Range(1.8f, 2.6f), Random.Range(1.6f, 2.4f) * s.qs,
                         OzWaterSplash.Tint(WaterWhite, OzWaterSplash.MistWhite), OzWaterSplash.MistAlpha * 1.3f, Random.Range(0.05f, 0.25f));
                }
            // the ice: plates of the slab flung from its edge round the hull, tumbling (most 0.2-0.5 m, a few big)
            int nk = Mathf.RoundToInt(Mathf.Lerp(DramaChunksLight, DramaChunksHeavy, s.wg));
            float big = Mathf.Lerp(0.6f, 1.2f, Mathf.Clamp01((s.wg - 0.25f) / 0.55f));
            for (int i = 0; i < nk; i++)
            {
                Perim(s, c, Mathf.Repeat(i * 0.381966f + s.ph, 1f), Random.Range(0.1f, 0.6f), out var p, out var n);
                bool isBig = i % 6 == 0;
                float size = isBig ? Random.Range(0.67f, 1f) * big : Random.Range(0.2f, 0.5f) * Mathf.Min(1f, big / 0.8f);
                float tipK = Mathf.Max(0f, Vector2.Dot(n, d2)), sv = isBig ? 0.6f : 1f;
                var v = new Vector3(n.x, 0f, n.y) * (Random.Range(1.2f, 3.2f) * sv * s.qs) + Vector3.up * (Random.Range(1.8f, 4.0f) * sv * s.qs * (1f + 0.3f * tipK));
                FlingChunk(new Vector3(p.x, SurfY(Cls(p)) - 0.08f, p.y), v, size, isBig ? Random.Range(100f, 260f) : Random.Range(200f, 600f), false, s.slab);
            }
            SnowBurst(s);
        }

        static Vector3 Wind()
        {
            var wd = OzL10Weather.WindDir; var v = new Vector3(wd.x, 0f, wd.y);
            if (v.sqrMagnitude < 1e-4f) v = Vector3.right;
            return v.normalized * Mathf.Clamp(OzL10Weather.WindSpeed * 0.35f, 0.3f, 1.5f);
        }

        /// <summary>Snow dust: a LOW powder sheet born along the hull's outline and the crack lines, pushed out 2-3 m/s, carried by the wind,
        /// under 1.5 m high, fading in about 2 s (the lit wake dust, a slightly blue-grey white: its shaded underside reads on white snow), plus
        /// the snow shaken off the deck down its low side.</summary>
        void SnowBurst(DSink s)
        {
            var z = OpenZFxPlayer.I;
            if (!z || !z.isActiveAndEnabled || !OpenZFxCatalog.WakeChannel || !z.HasChannel(OpenZFxPlayer.WakeChannelName)) return;
            var wind = Wind() * 0.6f; float q = Mathf.Clamp(0.55f + 0.45f * s.k, 0.7f, 1.1f);
            int n = Mathf.RoundToInt(Mathf.Lerp(18f, DramaDustPuffs, Mathf.Clamp01(s.wg / 0.8f)));
            var hv = s.slab;
            for (int i = 0; i < n; i++)
            {
                Vector2 p, nn;
                if (hv != null && hv.polyOk && i % 3 == 2)
                {   // along a crack line of the slab (from the hole's middle out past its points)
                    int j = (i / 3) % PolyN; float f = Random.Range(0.7f, 1.25f);
                    p = Vector2.LerpUnclamped(hv.hc, hv.poly[j], f); nn = (hv.poly[j] - hv.hc).normalized;
                }
                else Perim(s, s.c0, Mathf.Repeat(i / (float)n + 0.03f * Random.value, 1f), Random.Range(0f, 0.35f), out p, out nn);
                float cl = Cls(p);
                float y = cl < -0.5f ? Mathf.Min(GroundY(new Vector3(p.x, 0f, p.y)), iceY + 1.5f) + 0.2f : SurfY(cl) + 0.12f;
                var v = new Vector3(nn.x, 0f, nn.y) * (Random.Range(2.0f, 3.0f) * Mathf.Sqrt(q)) + Vector3.up * Random.Range(0.1f, 0.35f) + wind;
                z.EmitChannel(OpenZFxPlayer.WakeChannelName, new Vector3(p.x, y + Random.Range(0.1f, 0.4f), p.y), v, Random.Range(1.8f, 2.5f), Random.Range(0.67f, 1.4f) * DramaDustSize * q,
                              SnowDust, DramaDustAlpha * Random.Range(0.88f, 1.12f), Random.Range(0f, 0.12f));
                DramaSnowPuffs++;
            }
            var R = new Vector2(s.right.x, s.right.z); var F = new Vector2(s.fwd.x, s.fwd.z);
            int hn = Mathf.RoundToInt(DramaShakePuffs);
            for (int i = 0; i < hn; i++)
            {   // the snow on the deck shaken off at the lurch, sliding down its low side
                var p = s.c0 + R * (Random.Range(-0.7f, 0.7f) * s.hw) + F * (Random.Range(-0.7f, 0.7f) * s.hl);
                var at = new Vector3(p.x, s.p0.y + s.top * Random.Range(0.7f, 0.95f), p.y);
                var v = s.dir * Random.Range(0.9f, 1.6f) + Vector3.down * Random.Range(0.3f, 0.8f) + new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f));
                z.EmitChannel(OpenZFxPlayer.WakeChannelName, at, v, Random.Range(1.1f, 1.6f), Random.Range(0.3f, 0.6f) * q, SnowDust, 0.42f, Random.Range(0.05f, 0.2f));
                DramaSnowPuffs++;
            }
        }

                                                                                                                                          
                                                            
        void KickFloes(DSink s, float amount, bool shove)
        {
            s.kickAmt = Mathf.Max(s.kickEnd > Time.time ? s.kickAmt : 0f, amount); s.kickEnd = Time.time + 0.35f;
            if (shove) s.shoveEnd = Time.time + 0.9f;
        }

        void KickStep(DSink s, float now, float dt)
        {
            var v = s.slab; if (v == null || v.ffx.Count == 0) return;
            bool kick = now < s.kickEnd, shove = now < s.shoveEnd; if (!kick && !shove) return;
            var c = CentreNow(s); float R = s.hl + 3f;
            for (int i = 0; i < v.parts.Count && i < v.ffx.Count; i++)
            {
                var p = v.parts[i]; if (!p.t) continue;
                var fp = p.t.position; var d = new Vector2(fp.x - c.x, fp.z - c.y); float dist = d.magnitude;
                if (dist >= R) continue;
                var f = v.ffx[i]; float k = 1f - dist / R;
                if (kick) f.kick = Mathf.Max(f.kick, Mathf.Min(s.kickAmt * k, f.kick + dt * 4f));
                if (shove && dist < s.hl + 0.8f)
                {
                    var away = dist > 0.01f ? d / dist : new Vector2(-s.dir.x, -s.dir.z);
                    f.push += new Vector3(away.x, 0f, away.y) * (1.4f * k * dt);
                    if (f.push.sqrMagnitude > 1.8f * 1.8f) f.push = f.push.normalized * 1.8f;
                }
            }
        }

        // ------------------------------------------------------------------ beats 2 and 3: going down, under
        void DuringFx(DSink s, float t, float now)
        {
            if (!s.decided) return;
            KickStep(s, now, Time.deltaTime);
            if (SinkUnder && UReady(out _))
            {   // polish round 2 (OzL10IceView.SinkUnder.cs): from the frame the low end goes into the water to the calm after it
                UnderStep(s, t, now);
                PathPlates(s, t, now, CentreNow(s));
                return;
            }
            float sl = Mathf.Clamp01((t - s.L - s.H) / s.S), u = Mathf.Clamp01((t - s.L - s.H - s.S) / s.U);
            var c = CentreNow(s);
            bool ch = SplashCh(out var z);
            var dq = s.t.rotation * Quaternion.Inverse(s.r0); var pos = s.t.position;
            if (ch && t > s.L * 0.5f && t < s.T && now >= s.nextCollar)
            {   // the foam collar on the exact waterline: where the hull's side cuts the water, white puffs boil up and foam lies
                s.nextCollar = now + DramaCollarTick;
                int made = 0, want = Mathf.RoundToInt(DramaCollarPuffs * (s.k >= 0.9f ? 1.2f : 0.85f));
                for (int tries = 0; tries < 16 && made < want; tries++)
                {
                    s.fi = (s.fi + 5) % 16;
                    float th = s.fi / 16f * 6.2831853f, cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                    var o = s.right * (s.cx + Mathf.Clamp(cs * s.hw * 1.2f, -s.hw, s.hw)) + s.fwd * (s.cz + Mathf.Clamp(sn * s.hl * 1.2f, -s.hl, s.hl));
                    var lo = pos + dq * (o + Vector3.up * 0.1f); var hi = pos + dq * (o + Vector3.up * (s.top * 0.8f));
                    if (lo.y > iceY + 0.05f || hi.y < iceY - 0.1f) continue;                              // this part of the hull is not at the water now
                    float f = hi.y - lo.y > 0.05f ? Mathf.Clamp01((iceY - lo.y) / (hi.y - lo.y)) : 0.5f;
                    var x = Vector3.Lerp(lo, hi, f); var p2 = new Vector2(x.x, x.z);
                    float cl = Cls(p2); if (!WetCls(cl)) continue;                                       // never on the bank or the standing ice
                    var outw = new Vector3(x.x - pos.x, 0f, x.z - pos.z); outw = outw.sqrMagnitude > 1e-4f ? outw.normalized : -s.dir;
                    var at = new Vector3(x.x, SurfY(cl), x.z) + outw * 0.15f;
                    Emit(z, OzWaterSplash.Column, at, Vector3.up * Random.Range(1.5f, 3f) + outw * Random.Range(0.3f, 0.9f), Random.Range(0.5f, 0.7f), Random.Range(0.71f, 1.29f) * DramaCollarSize * s.qs,
                         OzWaterSplash.Tint(WaterWhite, OzWaterSplash.BodyWhite + Random.Range(0f, 0.12f)), OzWaterSplash.BodyAlpha, 0f);
                    if (made == 0)
                        Emit(z, OzWaterSplash.Drop, at + Vector3.up * 0.2f, Vector3.up * Random.Range(2f, 3.2f) + outw * Random.Range(0.8f, 1.6f), Random.Range(0.6f, 0.9f), Random.Range(0.08f, 0.16f) * s.qs,
                             OzWaterSplash.Tint(WaterWhite, OzWaterSplash.DropWhite), OzWaterSplash.DropAlpha, 0f);
                    if ((made == 0 || made == 2) && z.HasChannel(OzWaterSplash.FoamChannel))
                        Emit(z, OzWaterSplash.FoamChannel, new Vector3(at.x, iceY + OpenZFxCatalog.RippleLift * 0.6f + (cl >= 0.85f && cl < 0.95f ? 0f : DramaIceLift), at.z), outw * 0.25f, Random.Range(1.4f, 1.9f),
                             Random.Range(0.8f, 1.2f) * DramaCollarFoam * s.qs, OzWaterSplash.Tint(WaterWhite, OzWaterSplash.FoamPatchWhite), 0.6f, 0f);
                    made++; DramaCollarMade++;
                }
                CornerSplashes(s, pos, dq, z);
            }
            if (t > s.L && now >= s.nextBub && t < s.T)
            {   // air bubbles bursting in the water round it
                s.nextBub = now + Random.Range(0.22f, 0.4f);
                var r = Random.insideUnitCircle * (0.6f * s.hw); var p = new Vector2(c.x + r.x, c.y + r.y); float cl = Cls(p);
                if (WetCls(cl)) OzWaterSplash.Drops(new Vector3(p.x, SurfY(cl), p.y), 0.25f, 4, BubbleBlue);
            }
            if (!s.slipSplash && sl > 0f)
            {   // it slips: the low end slaps into the water, the floes rock
                s.slipSplash = true;
                var wEnd = c + new Vector2(s.dir.x, s.dir.z) * (s.hl + 0.3f); float cl = Cls(wEnd);
                if (WetCls(cl)) { OzWaterSplash.Jet(new Vector3(wEnd.x, SurfY(cl), wEnd.y), 0.16f + 0.14f * s.k, 0f, WaterWhite); OzWaterSplash.Drops(new Vector3(wEnd.x, SurfY(cl), wEnd.y), 0.9f * s.k, 12, WaterWhite); }
                KickFloes(s, 0.7f, false);
            }
            if (ch && !s.awash)
            {   // the deck's low edge passes the surface: a sheet of water runs across the deck toward the low side
                var lowDeck = pos + dq * (s.right * s.cx + s.fwd * s.cz + Vector3.up * s.top * 0.85f) + s.dir * (0.8f * s.hl);
                if (lowDeck.y < iceY)
                {
                    s.awash = true;
                    var pp = new Vector3(-s.dir.z, 0f, s.dir.x);
                    for (int i = 0; i < 7; i++)
                    {
                        var at = new Vector3(c.x, iceY + 0.12f, c.y) + s.dir * (Mathf.Lerp(-0.4f, 0.8f, i / 6f) * s.hl) + pp * (Random.Range(-0.6f, 0.6f) * s.hw);
                        Emit(z, OzWaterSplash.Column, at, s.dir * Random.Range(1.2f, 2f) + Vector3.up * Random.Range(0.8f, 1.5f), Random.Range(0.5f, 0.7f), Random.Range(0.6f, 0.9f) * s.qs,
                             OzWaterSplash.Tint(WaterWhite, OzWaterSplash.BodyWhite), OzWaterSplash.BodyAlpha, i * 0.06f);
                    }
                    KickFloes(s, 0.5f, false);
                }
            }
            if (!s.gulp && u >= 0.85f)
            {   // the water closes over it: the gulp (as before)
                s.gulp = true;
                var cw = new Vector3(c.x, SurfY(Cls(c)), c.y);
                OzWaterSplash.Jet(cw, 0.14f + 0.12f * s.wg, 0f, WaterWhite);
                Snd2("l10_ford_gurgle", "l10_ice_bubbles", cw, 1f, 1f, 0.75f);
            }
            if (ch && s.boils < s.boilN && t >= s.T - 0.05f)
            {   // under: from the frame it is gone, bubble domes of mixed size burst at random in a hull-sized patch, strongest first
                if (!s.boilFoam) { s.boilFoam = true; BoilFoam(s, c, z); }
                var R = new Vector2(s.right.x, s.right.z); var F = new Vector2(s.fwd.x, s.fwd.z);
                int guard = 0;
                while (s.boils < s.boilN && t >= s.T - 0.05f + DramaBoilSeconds * Mathf.Pow(s.boils / (float)s.boilN, 1.3f) && guard++ < 6)
                {
                    float k = 1f - 0.55f * s.boils / (float)s.boilN;
                    var p = c + R * (Random.Range(-0.85f, 0.85f) * s.hw) + F * (Random.Range(-0.85f, 0.85f) * s.hl);
                    float cl = Cls(p); var at = new Vector3(p.x, SurfY(cl), p.y);
                    float size = Random.Range(0.3f, 1.4f) * k * s.qs;
                    Emit(z, OzWaterSplash.Column, at, Vector3.up * Random.Range(0.8f, 1.8f) * Mathf.Sqrt(k), Random.Range(0.55f, 0.9f), size,
                         OzWaterSplash.Tint(WaterWhite, OzWaterSplash.BodyWhite + 0.08f), OzWaterSplash.BodyAlpha, 0f);
                    for (int j = 0; j < 3; j++)
                        Emit(z, OzWaterSplash.Drop, at + Vector3.up * 0.15f, Vector3.up * Random.Range(1.5f, 3f) * k + Random.insideUnitSphere * 1.2f, Random.Range(0.5f, 0.8f), Random.Range(0.07f, 0.14f) * s.qs,
                             OzWaterSplash.Tint(WaterWhite, OzWaterSplash.DropWhite), OzWaterSplash.DropAlpha, Random.Range(0f, 0.05f));
                    s.boils++; DramaBoilDomesMade++;
                }
            }
            if (!s.last && t >= s.T + 2.2f)
            {   // the last gurgle (as before)
                s.last = true;
                var cw = new Vector3(c.x, SurfY(Cls(c)), c.y);
                OzWaterSplash.Drops(cw, 0.35f, 5, BubbleBlue);
                Snd2("l10_ford_gurgle", "l10_ice_bubbles", cw, 0.8f, 0.8f, 0.6f);
            }
            PathPlates(s, t, now, c);
        }

        /// <summary>Where the hull rides over drawn ice, plates break off under its leading end and are pushed aside (both going-under looks).</summary>
        void PathPlates(DSink s, float t, float now, Vector2 c)
        {
            if (t > s.L && t < s.L + s.H + s.S + 0.5f * s.U && s.plates < DramaPathPlates && now >= s.nextPlate)
            {   // where the hull rides over drawn ice, plates break off under its leading end and are pushed aside
                s.nextPlate = now + 0.12f;
                var d2 = new Vector2(s.dir.x, s.dir.z); var pp = new Vector2(-d2.y, d2.x);
                var lead = c + d2 * (s.hl * 0.9f) + pp * (Random.Range(-0.8f, 0.8f) * s.hw);
                if (Cls(lead) == 0f)
                {
                    float side = Random.value < 0.5f ? -1f : 1f; float size = Mathf.Lerp(0.6f, 1.6f, Mathf.Clamp01(s.wg / 0.8f)) * Random.Range(0.7f, 1f);
                    FlingChunk(new Vector3(lead.x, iceY + DramaIceLift, lead.y), (new Vector3(pp.x, 0f, pp.y) * side * Random.Range(0.6f, 1.2f) + s.dir * 0.5f) + Vector3.up * 0.6f, size, 40f, true, s.slab);
                    Chips(new Vector3(lead.x, iceY + DramaIceLift, lead.y), 4, 0.24f);
                    s.plates++; DramaPlates++;
                }
            }
        }

        /// <summary>A splash where a deck corner goes under (each corner once).</summary>
        void CornerSplashes(DSink s, Vector3 pos, Quaternion dq, OpenZFxPlayer z)
        {
            if (s.corners == 15) return;
            for (int k = 0; k < 4; k++)
            {
                if ((s.corners & (1 << k)) != 0) continue;
                var o = s.right * (s.cx + ((k & 1) == 0 ? -s.hw : s.hw)) + s.fwd * (s.cz + ((k & 2) == 0 ? -s.hl : s.hl)) + Vector3.up * (s.top * 0.6f);
                var x = pos + dq * o; if (x.y > iceY - 0.05f) continue;
                s.corners |= 1 << k;
                var p = new Vector2(x.x, x.z); float cl = Cls(p); if (!WetCls(cl)) continue;
                OzWaterSplash.Drops(new Vector3(x.x, SurfY(cl), x.z), Mathf.Clamp(0.9f * s.k, 0.5f, 1.1f), 8, WaterWhite);
                DramaCornerSplashes++;
            }
        }

        /// <summary>A ragged foam patch: overlapping foam that spreads to about the hull's length + 2 m and breaks up over 3 s.</summary>
        void BoilFoam(DSink s, Vector2 c, OpenZFxPlayer z)
        {
            if (!z.HasChannel(OzWaterSplash.FoamChannel)) return;
            var R = new Vector2(s.right.x, s.right.z); var F = new Vector2(s.fwd.x, s.fwd.z);
            int n = s.k >= 0.9f ? 5 : 3;
            for (int i = 0; i < n; i++)
            {
                var p = c + R * (Random.Range(-0.6f, 0.6f) * s.hw) + F * (Random.Range(-0.6f, 0.6f) * s.hl); float cl = Cls(p);
                var d = p - c; d = d.sqrMagnitude > 0.01f ? d.normalized : Random.insideUnitCircle.normalized;
                z.EmitChannel(OzWaterSplash.FoamChannel, new Vector3(p.x, iceY + OpenZFxCatalog.RippleLift * 0.6f + (cl >= 0.85f && cl < 0.95f ? 0f : DramaIceLift), p.y), new Vector3(d.x, 0f, d.y) * Random.Range(0.25f, 0.5f),
                              Random.Range(2.6f, 3.2f), Random.Range(0.75f, 1.25f) * DramaBoilFoam * s.qs, OzWaterSplash.Tint(WaterWhite, OzWaterSplash.FoamPatchWhite), 0.6f, i * 0.12f);
            }
        }

        // ------------------------------------------------------------------ ice plates: a pool of small floes (the floes' own ice shading)
        const int ChunkPool = 96;
        sealed class Chunk { public Transform t; public Vector3 p, vel, axis; public Quaternion flat; public float spin, size, age, rest, sinkAt, surf, floatFor; public int state, bounces; public bool surfKnown, landWet; }
        Chunk[] chunks; int chunkNext, chunkLive;
        static Mesh[] chunkMesh;
        const int ChunkMeshes = 8;

        /// <summary>Fix round: thin irregular plates (about 1 m across at scale 1, 0.2-0.3 thick: the slab's own snow-topped ice), not prisms.</summary>
        bool MakeChunks()
        {
            if (chunks != null) return true;
            if (!matFloe) return false;
            if (chunkMesh == null || chunkMesh.Length != ChunkMeshes || !chunkMesh[0]) chunkMesh = new Mesh[ChunkMeshes];
            uint h = 0x2545F491u;
            float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFFFF) / 16777216f; }
            for (int m = 0; m < ChunkMeshes; m++)
            {
                if (chunkMesh[m]) continue;
                int n = 4 + m % 4; var pts = new Vector2[n]; float a0 = R() * 6.283f, stretch = 0.7f + 0.5f * R();
                for (int i = 0; i < n; i++)
                {   // a broken plate: uneven corners, some wedge-like (stretched)
                    float a = a0 + (i + (R() - 0.5f) * 0.7f) * 6.2831853f / n;
                    pts[i] = new Vector2(Mathf.Cos(a) * stretch, Mathf.Sin(a) / stretch) * (0.32f + 0.2f * R());
                }
                float thick = 0.2f + 0.1f * R();
                var mesh = Prism(pts, thick); mesh.name = "L10SinkPlate"; mesh.hideFlags = HideFlags.DontSave;
                var vs = mesh.vertices; for (int i = 0; i < vs.Length; i++) vs[i].y += thick * 0.5f;           // pivot in the middle: it tumbles about its own centre
                mesh.vertices = vs; mesh.RecalculateBounds();
                chunkMesh[m] = mesh;
            }
            var root = new GameObject("L10SinkChunks").transform; root.SetParent(transform, false);
            chunks = new Chunk[ChunkPool];
            for (int i = 0; i < ChunkPool; i++)
            {
                var go = new GameObject("SinkChunk"); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = chunkMesh[i % ChunkMeshes];
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = matFloe;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
                go.SetActive(false);
                chunks[i] = new Chunk { t = go.transform };
            }
            return true;
        }

        /// <summary>One plate: `size` is its width across (m). lying = it starts on the ice (a plate broken off under the hull).</summary>
        void FlingChunk(Vector3 at, Vector3 vel, float size, float spin, bool lying, SlabView sv, float floatFor = -1f)
        {
            if (!MakeChunks()) { Chips(at, 3, 0.2f); return; }
            Chunk c = null;
            for (int k = 0; k < chunks.Length && c == null; k++)
            {   // a free chunk only; a live one is never taken away mid-flight; pool full = this one is not flung
                var f = chunks[chunkNext]; chunkNext = (chunkNext + 1) % chunks.Length;
                if (f.state == 0 && f.t) c = f;
            }
            if (c == null) { Chips(at, 2, 0.2f); return; }
            chunkLive++;
            c.p = at; c.vel = vel; c.size = size; c.axis = Random.onUnitSphere; c.spin = spin * (Random.value < 0.5f ? -1f : 1f);
            c.age = 0f; c.rest = 0f; c.bounces = 0; c.surfKnown = false; c.floatFor = floatFor;
            c.flat = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Quaternion.AngleAxis(Random.Range(-10f, 10f), Random.onUnitSphere);
            var mr = c.t.GetComponent<MeshRenderer>(); if (mr) mr.sharedMaterial = sv != null && sv.floeMat ? sv.floeMat : matFloe;   // the very floes' material (their white top, aqua broken edge)
            if (lying) { c.state = 3; c.surf = at.y; c.landWet = false; c.sinkAt = Random.Range(2.2f, 3.2f); c.surfKnown = true; c.t.SetPositionAndRotation(at, c.flat); }
            else { c.state = 1; c.t.SetPositionAndRotation(at, Random.rotationUniform); }
            c.t.localScale = Vector3.one * size;
            if (!c.t.gameObject.activeSelf) c.t.gameObject.SetActive(true);
            DramaChunksFlung++;
        }

        void ChunkOff(Chunk c) { c.state = 0; c.t.gameObject.SetActive(false); chunkLive--; }

        void StepChunks(float dt)
        {
            if (chunkLive <= 0 || chunks == null) { chunkLive = Mathf.Max(0, chunkLive); return; }
            for (int i = 0; i < chunks.Length; i++)
            {
                var c = chunks[i]; if (c.state == 0) continue;
                if (!c.t) { c.state = 0; chunkLive--; continue; }
                c.age += dt; float scale = c.size * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(c.age / 0.08f));
                if (c.age > 6f) { ChunkOff(c); continue; }                                                // nothing remains after 6 s
                if (c.state == 1)
                {   // flying, tumbling
                    c.vel.y -= 9.81f * dt; c.vel *= 1f - 0.25f * dt; c.p += c.vel * dt;
                    c.t.rotation = Quaternion.AngleAxis(c.spin * dt, c.axis) * c.t.rotation;
                    if (!c.surfKnown && c.vel.y < 0f)
                    {   // where it comes down (once): water, the ice or the bank
                        float hgt = Mathf.Max(0f, c.p.y - iceY), tf = (-c.vel.y + Mathf.Sqrt(c.vel.y * c.vel.y + 19.62f * hgt)) / 9.81f;
                        var land = new Vector3(c.p.x + c.vel.x * tf, c.p.y, c.p.z + c.vel.z * tf);
                        float cl = Cls(new Vector2(land.x, land.z));
                        c.landWet = cl >= 0.55f;
                        float gy = cl < -0.5f ? GroundY(land) : iceY; if (gy > iceY + 0.8f) gy = iceY + 0.25f;   // a hit far above the bank is a unit or a prop, not the snow
                        c.surf = cl < -0.5f ? gy : c.landWet ? iceY : iceY + 0.05f;
                        c.surfKnown = true;
                    }
                    if (c.surfKnown && c.vel.y < 0f && c.p.y - c.size * 0.12f <= c.surf)
                    {
                        if (c.landWet)
                        {   // into the water: a small splash, it floats a moment
                            c.state = 2; c.p.y = c.surf - c.size * 0.04f; c.sinkAt = c.floatFor > 0f ? c.floatFor : Random.Range(0.4f, 1.2f);   // polish round 2: the chips after the gulp bob 2.5-4.5 s
                            c.vel = new Vector3(c.vel.x * 0.15f, 0f, c.vel.z * 0.15f); c.spin *= 0.1f;
                            OzWaterSplash.Drops(new Vector3(c.p.x, iceY + 0.08f, c.p.z), 0.12f + 0.3f * c.size, 3, WaterWhite);
                        }
                        else
                        {   // on the ice or the snow: a puff of snow, it slides on a little and settles flat
                            c.state = 3; c.p.y = c.surf + c.size * 0.1f; c.sinkAt = Random.Range(2.0f, 3.0f);
                            c.vel = new Vector3(c.vel.x, 0f, c.vel.z); float hs = c.vel.magnitude; if (hs > 1.6f) c.vel *= 1.6f / hs;   // slides 0.3-0.8 m
                            var z = OpenZFxPlayer.I;
                            if (c.size > 0.25f && z && z.isActiveAndEnabled && OpenZFxCatalog.WakeChannel && z.HasChannel(OpenZFxPlayer.WakeChannelName))
                                z.EmitChannel(OpenZFxPlayer.WakeChannelName, c.p + Vector3.up * 0.1f, Vector3.up * 0.3f + c.vel * 0.3f, 1.2f, 0.35f + 0.5f * c.size, SnowDust, 0.38f);
                        }
                    }
                }
                else if (c.state == 2)
                {   // afloat, then it goes down into the dark water (the floe shading fades it under the water line)
                    c.rest += dt; c.vel *= Mathf.Max(0f, 1f - 1.5f * dt); c.p += c.vel * dt;
                    if (c.rest > c.sinkAt) c.p.y -= dt * (0.25f + 0.6f * (c.rest - c.sinkAt));
                    else c.p.y = c.surf - c.size * 0.04f + 0.02f * Mathf.Sin(c.age * 5f + i);
                    c.t.rotation = Quaternion.Slerp(c.t.rotation, c.flat, 1f - Mathf.Exp(-6f * dt));
                    scale *= 1f - Mathf.Clamp01((iceY - 0.1f - c.p.y) / 0.6f);                              // it shrinks away into the depth: gone, not popped
                    if (c.p.y < iceY - 0.7f) { ChunkOff(c); continue; }
                }
                else
                {   // on the ice or the snow: it slides to a stop, lies flat, then melts into the snow (shrinks, sinks a little), never pops
                    c.rest += dt;
                    float hs = c.vel.magnitude;
                    if (hs > 0.01f) { c.p += c.vel * dt; c.vel = c.vel * Mathf.Max(0f, hs - 2.2f * dt) / hs; }
                    c.t.rotation = Quaternion.Slerp(c.t.rotation, c.flat, 1f - Mathf.Exp(-10f * dt));
                    if (c.rest > c.sinkAt)
                    {
                        float mk = 1f - Mathf.Clamp01((c.rest - c.sinkAt) / 0.6f); scale *= mk; c.p.y -= dt * 0.12f;
                        if (mk <= 0f) { ChunkOff(c); continue; }
                    }
                }
                c.t.position = c.p; c.t.localScale = Vector3.one * scale;
            }
        }
    }
}

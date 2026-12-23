using System.Collections.Generic;
using System.Reflection;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                              
                                                                                                                                                
                                                                                                                                            
                                                                                                                                              
                                                                                                                                     
                                                                                                                                         
                                                                                                                                              
                                                                                                                                            
                                                                           
                                                                                                                                              
                                                                                                                                              
                                                                                                                                          
                                                           
                                                                                                                                  
                                                                                                                                           
                                                                                                                                       
                                                                                           
                                                                                                                   
                                                                                                                                 
                                                                                                  
                  
    public sealed partial class OzL10IceView
    {
        /// <summary>THE switch of kit l10_ford_fx. true = the new fords; false = every look, sound and number exactly as before the kit.
        /// Read once when the level's ice view starts.</summary>
        public static bool FordFx = true;
        /// <summary>The dark plate cure: how much of what the camera sees under the ice is replaced by one even pale bed (0 = as before).</summary>
        public static float FordBedShare = 0.92f;
        /// <summary>Crack front (share of the stamp) at hairline and cracked; the run's rate (1/s of what is left) and its slowest speed.</summary>
        public static float FrontHairline = 0.34f, FrontCracked = 0.70f, RunRate = 3.2f, RunMin = 0.12f;
                                                                                                                                                        
                                                                                                                                              
                                                                                                                                          
                                                                                                                                             
                                                                      
        public static float FxOpenFor = 60f, FxClosedAt = 118f, FxFloesGoneAt = 120f, FxSkinMetres = 3.4f;
        /// <summary>Floe and chip thickness (m).</summary>
        public static float FxFloeThick = 0.7f, FxChipThick = 0.22f;
                                                                                                                                      
                                                                                                                                             
                                                                                                                                             
                                                                                                                                           
                                                                                                                                            
                                                                                                                                         
                                                                                                                                            
                                                                                                                                        
                                                                                                                
        public static float FxHoleFill = 0.96f, FxFloeShrink = 0.72f, FxFloeBob = 1.8f, FxFloeRock = 2.0f, FxFloeRise = 0.14f;
        public static bool FxSinkToHole = true;
                                                                                                                                        
                                                                                                                                                    
                                                                                                                                             
                                                                                                                                        
                                                                                                                                            
                                                                                                                                          
        public static bool FxWell = true;                                                                                                                                                                                                                                                                                                                                                                                                                          
        public static float FxWellAlpha = 0.9f, FxWellDark = 1.0f;
                                                                                                                                                   
                                                                                                                                                
                                                                                                                                                 
                                                                                                                                         
                                                                                            
                                                                                                                                             
                                                                                                                                  
                                                                                                                                                    
                                                                      
                                                                                                                     
                                                  
        public static bool FxNoPlate = true;
        /// <summary>The sinking (s): the hull hangs on the ice (light .. Mammoth), then slides under; its steepest tilt (deg).</summary>
        public static float FxHangLight = 0.6f, FxHangHeavy = 1.3f, FxUnderLight = 1.8f, FxUnderHeavy = 2.8f, FxTiltLight = 50f, FxTiltHeavy = 40f;
                                                                                                                           
        public static int FxCracks, FxSteps, FxHits, FxBizonBreaks, FxTableUploads;

        bool fx; bool tableDirty; float hitPollAt;
        bool fxNoPlate;   // FxNoPlate as read at the level start (the shader flag _OzL10FordFx.z is set once, there)
        Material fxLampG, fxLampA, fxLampR;
        static readonly Color ChipWhite = new Color(0.9f, 0.95f, 0.98f), WaterWhite = new Color(0.8f, 0.88f, 0.92f), BubbleBlue = new Color(0.7f, 0.82f, 0.88f);

        sealed partial class SlabView
        {
            public bool hasCrack; public Vector2 load; public float ang, size, ang2, size2, front, frontTo, op, fresh, wetFx, nextStep, nextRun, inset;
            public int crackN, cset, hitsSeen = -1, wells; public uint rs = 1;
            public Material floeMat; public Transform pusher; public float pushSound; public bool slushSaid;
            public Transform well; public Material wellMat; public float wellR;   // FIX3: the dark open water in the hole
            public readonly List<FloeFx> ffx = new List<FloeFx>();
        }
        sealed class FloeFx { public Vector3 push; public float kick; public bool inner, small; }

        sealed class SinkFx
        {
            public Transform t; public UnitView v; public Vector3 p0, fwd, right; public Quaternion r0;
            public float t0, depth, dur, hang, pitch, weight, sign, nextBub, deep = 2.2f; public bool under, last;
            public ZObject o; public bool looked, toHole; public Vector3 dir, axis, flat; public float underT, tiltMax;                           
        }
        readonly List<SinkFx> fxSinkers = new List<SinkFx>();

        // ------------------------------------------------------------------ the rules' newer fields, read by name (kit l10_polish_ice; absent today)
        static FieldInfo fHits, fHitObj, fHitLoad, fBizonBroke; static bool fLooked;
                                                                                                                                                  
                                                                                                                                               
                                                                                                                                                       
        static int fxCritTop = 3000, fxHitMax = 11000;
        static void LookFields()
        {
            int top = 0;
            for (int s = ZWorld.IceFull; s >= 1; s--) if (ZWorld.IceStageOf(s) == 3) { top = s; break; }
            fxCritTop = top > 0 ? top : ZWorld.IceFull / 4;
            if (fLooked) return; fLooked = true;
            var t = typeof(ZWorld.IceSlab);
            fHits = t.GetField("Hits"); fHitObj = t.GetField("LastHitObj"); fHitLoad = t.GetField("LastHitLoad"); fBizonBroke = t.GetField("BrokenByBizon");
            var hm = typeof(ZWorld).GetField("IceHitMammoth", BindingFlags.Public | BindingFlags.Static);
            if (hm != null) { try { fxHitMax = Mathf.Max(1, System.Convert.ToInt32(hm.GetValue(null))); } catch { } }
        }
        static float Danger(ZWorld.IceSlab s) => 1f - Mathf.Clamp01(s.Strength / (float)fxCritTop);
        static bool FieldBool(FieldInfo f, object o)
        {
            if (f == null) return false;
            try { return (bool)f.GetValue(o); } catch { return false; }
        }
        static int FieldInt(FieldInfo f, object o, int def)
        {
            if (f == null) return def;
            try { return System.Convert.ToInt32(f.GetValue(o)); } catch { return def; }
        }

        static float Rs(SlabView v) { v.rs ^= v.rs << 13; v.rs ^= v.rs >> 17; v.rs ^= v.rs << 5; return (v.rs & 0xFFFFFF) / 16777216f; }

        /// <summary>How heavy a vehicle reads, 0..1 (view only: splash size, sink time, sound pitch).</summary>
        static float Weight(string type) =>
            type == ZBigTanks.Mammoth ? 1f : type == ZBigTanks.Heavy || type == ZBigTanks.Bizon ? 0.8f : type == ZBigTanks.Light ? 0.25f : type == "jeep" ? 0.1f : 0.5f;
        static bool Tank(string type) => type == ZBigTanks.Light || type == "medium" || type == ZBigTanks.Heavy || type == ZBigTanks.Mammoth;

        static void Snd(string id, Vector3 at, float vol, float pitch)
        {
            var ad = AudioDirector.I; if (ad && AudioDirector.Has(id)) ad.Play(id, at, -1, vol, pitch);
        }
        /// <summary>A sound made for this kit when its event row exists, else the game's clip that fits best today.</summary>
        static void Snd2(string made, string today, Vector3 at, float vol, float pitch, float pitchToday)
        {
            var ad = AudioDirector.I; if (!ad) return;
            if (AudioDirector.Has(made)) ad.Play(made, at, -1, vol, pitch);
            else if (AudioDirector.Has(today)) ad.Play(today, at, -1, vol, pitchToday);
        }
        void Chips(Vector3 at, int n, float s) => OzWaterSplash.Drops(new Vector3(at.x, iceY + 0.05f, at.z), Mathf.Min(s, 0.28f), n, ChipWhite);   // under 0.3: no foam patch on dry ice
        Vector3 LoadW(SlabView v) => v.hasCrack ? new Vector3(v.load.x, iceY, v.load.y) : v.centre;

                                                                                                                                                    
                                          
        void MakeFxLamps()
        {
            var sh = Resources.Load<Shader>(Res + "OzL10FordLamp"); if (!sh) sh = Shader.Find("OpenZ/L10FordLamp");
            if (!sh) { Debug.LogWarning("[OpenZ] L10 ford fx: lamp shader missing, lamps as before"); return; }
            fxLampG = new Material(sh) { name = "L10FordLampG" }; fxLampG.SetColor("_Color", new Color(0.2f, 1.6f, 0.4f, 1f));
            fxLampA = new Material(sh) { name = "L10FordLampA" }; fxLampA.SetColor("_Color", new Color(1.8f, 0.9f, 0.1f, 1f));
            fxLampR = new Material(sh) { name = "L10FordLampR" }; fxLampR.SetColor("_Color", new Color(2.0f, 0.2f, 0.1f, 1f));
        }

        // ------------------------------------------------------------------ the frame
        void UpdateFx()
        {
            float dt = Time.deltaTime, now = Time.time; bool anyCritical = false; Vector3 critAt = Vector3.zero; float danger = 0f;
            bool poll = fHits != null && now >= hitPollAt; if (poll) hitPollAt = now + 0.1f;
            foreach (var v in slabs)
            {
                var s = v.s;
                if (s.Broken && !v.broken) BreakNowFx(v);
                else if (!s.Broken && v.broken) RefreezeNowFx(v);
                if (s.Broken) { BrokenStepFx(v, dt, now); continue; }
                if (s.Stage != v.stage)
                {
                    bool worse = s.Stage > v.stage; int was = v.stage; v.stage = s.Stage;
                    if (worse && v.stage >= 1 && v.stage <= 3)
                    {
                        if (!v.hasCrack) StartCrack(v, null);
                        v.frontTo = Mathf.Max(v.frontTo, v.stage == 1 ? FrontHairline : v.stage == 2 ? FrontCracked : 1f);
                        StageSoundFx(v, was);
                    }
                }
                if (poll)
                {
                    int h = FieldInt(fHits, s, 0);
                    if (v.hitsSeen < 0) v.hitsSeen = h; else if (h != v.hitsSeen) { bool more = h > v.hitsSeen; v.hitsSeen = h; if (more) HitFx(v); }
                }
                StepCrack(v, dt, now);
                if (v.stage >= 3)
                {
                    anyCritical = true; critAt = LoadW(v);
                    danger = Mathf.Max(danger, Danger(s));
                }
            }
            GroanFx(anyCritical, critAt, danger);
            LampStep();
            if (dirty) UploadFx();
            if (tableDirty) { tableDirty = false; table.SetPixels(tableCols); table.Apply(false, false); FxTableUploads++; }
        }

        /// <summary>The per-tile picture: R hole, G thin new ice, B the slab carries cracks (their state is in the slab table), A unused.</summary>
        void UploadFx()
        {
            dirty = false;
            for (int i = 0; i < px.Length; i++) px[i] = default;
            foreach (var v in slabs)
            {
                Color32 c;
                if (v.broken)
                {
                    float t = (ZWorld.IceRefreezeTicks - v.s.RefreezeTicks) * 0.01f;
                    if (t < FxClosedAt) c = new Color32(255, (byte)(t < FxOpenFor ? 0 : 46), 255, 0);          // open; then closing under a skin of thin ice (0.18)
                    else c = new Color32(0, (byte)(255f * Mathf.Lerp(0.3f, fxNoPlate ? 0.9f : 0.5f, Mathf.Clamp01((t - FxClosedAt) / Mathf.Max(1f, 120f - FxClosedAt)))), 255, 0);   // NO PLATE: the young ice has all but thickened into the lane's ice when the rules let a vehicle on (120 s)
                }
                else c = new Color32(0, (byte)(v.refade > 0f ? 255f * Mathf.Lerp(1f, fxNoPlate ? 0.9f : 0.5f, v.refade) : 0f), (byte)(v.hasCrack ? 255 : 0), 0);
                foreach (int tile in v.s.Tiles) px[tile] = c;
            }
            tiles.SetPixels32(px); tiles.Apply(false, false);
        }

        void WriteRows(SlabView v)
        {
            int i = v.s.Index; if (i >= 64 || tableCols == null || tableCols.Length < 64 * 10) return;
            tableCols[64 * 7 + i] = new Color(v.load.x, v.load.y, v.ang, v.size);
            tableCols[64 * 8 + i] = new Color(v.front, v.op, v.fresh, v.wetFx);
            tableCols[64 * 9 + i] = new Color(v.cset, v.ang2, v.size2, v.inset);
            tableDirty = true;
        }

        // ------------------------------------------------------------------ the cracks
        /// <summary>The vehicle whose weight is on the slab (the rules' last hitter when kit l10_polish_ice names it), null = none.</summary>
        ZObject LoadOf(SlabView v)
        {
            ZObject best = null; int hitObj = FieldInt(fHitObj, v.s, -1);
            foreach (var o in w.Objects)
            {
                if (o.Kind != ZKind.Vehicle || o.Destroyed || o.Type == "jeep" || !w.IceTouches(o, v.s)) continue;
                if (o.Id == hitObj) return o;
                if (best == null) best = o;
            }
            return best;
        }

        /// <summary>A new crack star on a slab that had none: its load point (the vehicle on it, a blast just now, else `at`, else the slab
        /// centre), its seeded turn, stamp set and fine branches. The seed mixes the slab, its breaks and its cracks so far: never the same twice.</summary>
        void StartCrack(SlabView v, Vector3? at)
        {
            v.hasCrack = true; v.crackN++; FxCracks++;
            v.rs = (uint)(v.s.Id * 2654435761u) ^ (uint)((v.s.Breaks + 1) * 40503u) ^ (uint)(v.crackN * 2246822519u) ^ 0x9E3779B9u; if (v.rs == 0) v.rs = 1;
            Vector3 lp = v.centre;
            if (at.HasValue) lp = at.Value;
            else
            {
                var src = LoadOf(v);
                if (src != null) lp = game.CenterWorld(src);
                else if (OzL10IceBlast.LastAt(out var bp, 0.6f) && OnSlab(v, new Vector2(bp.x, bp.z))) lp = bp;
            }
            float hx = v.sizeX * 0.5f, hz = v.sizeZ * 0.5f;
            lp.x = hx > 0.4f ? Mathf.Clamp(lp.x, v.centre.x - hx + 0.3f, v.centre.x + hx - 0.3f) : v.centre.x;
            lp.z = hz > 0.4f ? Mathf.Clamp(lp.z, v.centre.z - hz + 0.3f, v.centre.z + hz - 0.3f) : v.centre.z;
            v.load = new Vector2(lp.x, lp.z);
            float far = 0f;
            for (int k = 0; k < 4; k++)
            {
                var corner = new Vector2(v.centre.x + (k % 2 == 0 ? -hx : hx), v.centre.z + (k < 2 ? -hz : hz));
                far = Mathf.Max(far, (corner - v.load).magnitude);
            }
            v.size = Mathf.Max(6f, far * 2f);                                   // the stamp's lines reach its corners: the star can reach the slab's far corner
            v.ang = Rs(v) * 6.2831853f; v.cset = Mathf.Min(2, (int)(Rs(v) * 3f));
            v.ang2 = Rs(v) * 6.2831853f; v.size2 = v.size * (0.5f + 0.2f * Rs(v));
            v.front = 0.02f; v.frontTo = 0f; v.op = 1f; v.fresh = 1f; v.wetFx = 0f; v.nextRun = 0f; v.nextStep = 0f; v.inset = 0f;
            dirty = true; WriteRows(v);
        }

        void StepCrack(SlabView v, float dt, float now)
        {
            if (v.refade > 0f)
            {   // after the rules' refreeze: the young ice thickens into the lane's own ice over 6 s
                float r0 = v.refade; v.refade = Mathf.MoveTowards(v.refade, 0f, dt / 6f);
                if ((int)(r0 * 20f) != (int)(v.refade * 20f) || v.refade <= 0f) dirty = true;
            }
            if (!v.hasCrack) return;
            float f0 = v.front, o0 = v.op, fr0 = v.fresh, w0 = v.wetFx; bool ran = false;
            if (v.stage >= 3)
            {   // critical: the star creeps on in jerks while the weight stays; each jerk ticks and throws chips, faster as the slab gives out
                if (now >= v.nextStep && v.front >= 1f && LoadOf(v) == null) v.nextStep = now + 1f;                                                                                                                                                         
                else if (now >= v.nextStep)
                {
                    float dz = Danger(v.s);
                    v.front = Mathf.Min(1f, v.front + 0.04f + 0.07f * Rs(v)); v.frontTo = Mathf.Max(v.frontTo, v.front); v.fresh = 1f; ran = true;
                    v.nextStep = now + Mathf.Lerp(0.5f, 0.14f, dz) * (0.7f + 0.6f * Rs(v));
                    StepTick(v, dz);
                }
            }
            else if (v.front < v.frontTo)
            {   // the run: fast out of the load point, slowing as it reaches its length
                v.front = Mathf.MoveTowards(v.front, v.frontTo, Mathf.Max(RunMin, (v.frontTo - v.front) * RunRate) * dt); v.fresh = 1f; ran = true;
                if (now >= v.nextRun && v.frontTo - v.front > 0.06f) { v.nextRun = now + 0.11f + 0.09f * Rs(v); RunTick(v); }
            }
            if (!ran) v.fresh = Mathf.MoveTowards(v.fresh, 0f, dt * 1.4f);
            float opTo = v.stage >= 2 ? 1f : v.stage == 1 ? 0.85f : 0f;                                   // healed: the scars close slowly
            v.op = Mathf.MoveTowards(v.op, opTo, dt * (opTo > v.op ? 6f : 0.22f));
            v.wetFx = Mathf.MoveTowards(v.wetFx, v.stage >= 3 ? 1f : 0f, dt * (v.stage >= 3 ? 1.6f : 0.4f));
            if (v.stage == 0 && v.op <= 0f) { v.hasCrack = false; v.front = v.frontTo = 0f; dirty = true; }
            if (f0 != v.front || o0 != v.op || fr0 != v.fresh || w0 != v.wetFx) WriteRows(v);
        }

        /// <summary>A point on the running front, in a seeded direction from the load point, kept on the slab.</summary>
        Vector3 FrontPoint(SlabView v)
        {
            float a = Rs(v) * 6.2831853f, r = v.front * v.size * 0.5f * (0.6f + 0.4f * Rs(v));
            var q = v.load + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            float hx = v.sizeX * 0.5f, hz = v.sizeZ * 0.5f;
            q.x = Mathf.Clamp(q.x, v.centre.x - hx, v.centre.x + hx); q.y = Mathf.Clamp(q.y, v.centre.z - hz, v.centre.z + hz);
            return new Vector3(q.x, iceY, q.y);
        }

        void StageSoundFx(SlabView v, int was)
        {
            StageSounds++;
            var at = LoadW(v);
            if (v.stage == 1)
            {   // hairline: one thin running fracture
                Snd2("l10_ford_run", "l10_ice_creak", at, 0.9f, 1f, 1.15f);
                Chips(at, 4, 0.2f);
            }
            else if (v.stage == 2)
            {   // cracked: the sharp crack, its low tail, chips and snow dust off the ice
                Snd("l10_ice_crack", at, 1f, 1f);
                Snd("l10_ice_creak", at, 0.7f, 0.8f);
                Chips(at, 8, 0.28f); Chips(at + new Vector3(0.5f, 0f, 0.3f), 5, 0.22f);
            }
            else
            {   // critical: a deeper crack and the slab's strain
                Snd("l10_ice_crack", at, 1f, 0.82f);
                Snd2("l10_ford_strain", "l10_ice_creak", at, 1f, 1f, 0.7f);
                Chips(at, 10, 0.28f);
                if (was < 2) Chips(at + new Vector3(-0.4f, 0f, 0.5f), 6, 0.24f);
            }
        }

        /// <summary>While the cracks run: the high zing of a fracture racing through the ice, and chips at the front.</summary>
        void RunTick(SlabView v)
        {
            var p = FrontPoint(v);
            Snd2("l10_ford_run", "l10_ice_ping", p, 0.55f, 0.9f + 0.3f * Rs(v), 1.25f + 0.5f * Rs(v));
            Chips(p, 2, 0.12f);
        }

        /// <summary>One jerk of a critical slab: tick, every third a sharper crack, chips; near the end water wells up at the crack.</summary>
        void StepTick(SlabView v, float danger)
        {
            FxSteps++;
            var p = FrontPoint(v);
            Snd("l10_ice_creak", p, 0.6f + 0.4f * danger, 1.1f + 0.3f * Rs(v));
            if (FxSteps % 3 == 2) Snd("l10_ice_crack", p, 0.55f + 0.3f * danger, 1.25f);
            Chips(p, 3 + (int)(4f * danger), 0.2f);
            if (danger > 0.5f) OzWaterSplash.Drops(new Vector3(p.x, iceY + 0.03f, p.z), 0.3f, 3, WaterWhite);
        }

        /// <summary>Kit l10_polish_ice: another vehicle drove onto the slab and the stage did not change: a crack by its weight, the star grows.</summary>
        void HitFx(SlabView v)
        {
            if (!v.hasCrack || v.broken) return;
            FxHits++;
            float k = Mathf.Clamp01(FieldInt(fHitLoad, v.s, fxHitMax / 2) / (float)fxHitMax);
            var src = LoadOf(v); var at = src != null ? game.CenterWorld(src) : LoadW(v);
            Snd("l10_ice_crack", at, 0.6f + 0.4f * k, 1.1f - 0.25f * k);
            v.frontTo = Mathf.Min(1f, Mathf.Max(v.frontTo, v.front) + 0.08f);
            Chips(at, 4 + (int)(4f * k), 0.24f);
        }

        void GroanFx(bool on, Vector3 at, float danger)
        {
            var ad = AudioDirector.I; if (!ad || !AudioDirector.Has("l10_ice_groan")) return;
            float vol = 0.85f + 0.35f * danger, pitch = 0.9f + 0.25f * danger;                             // it tightens as the slab gives out
            if (on && !groanOn) { ad.StartLoop("l10ice:groan", "l10_ice_groan", at, null, vol, pitch); groanOn = true; }
            else if (on) ad.SetLoop("l10ice:groan", vol, pitch, at);
            else if (groanOn) { ad.StopLoop("l10ice:groan", 0.8f); groanOn = false; }
        }

        // ------------------------------------------------------------------ the break
        void BreakNowFx(SlabView v)
        {
            v.broken = true; v.brokeAt = Time.time; v.stage = 4; dirty = true; Breaks++;
            v.hull = false; v.sinkAt = LoadW(v); v.pusher = null; v.wells = 0; v.slushSaid = false; v.pushSound = 0f;
            ZObject biz = null; float heavy = 0f;
            foreach (var o in w.Objects)
            {
                if (o.Kind != ZKind.Vehicle || !w.IceTouches(o, v.s)) continue;
                if (o.IceSunk) { if (!v.hull) { v.hull = true; v.sinkAt = game.CenterWorld(o); } heavy = Mathf.Max(heavy, Weight(o.Type)); }
                else if (!o.Destroyed && o.Type == ZBigTanks.Bizon) biz = o;
            }
                                                                                                                                                           
            bool bizBroke = fBizonBroke != null ? FieldBool(fBizonBroke, v.s) : !v.hull;
            if (bizBroke && biz != null && game.Views.TryGetValue(biz.Id, out var bv) && bv)
            {   // the Bizon broke it and swims on: the hole opens round its hull, the floes are shoved aside (BrokenStepFx)
                v.pusher = bv.transform; if (!v.hull) { v.sinkAt = game.CenterWorld(biz); heavy = 0.5f; } FxBizonBreaks++;   // a vehicle sinking with it keeps the hole round its hull
            }
            if (!v.hasCrack) StartCrack(v, v.sinkAt);
            v.front = v.frontTo = 1f; v.op = 1f; v.fresh = 1f; v.wetFx = 1f; v.inset = 0f;                 // the star is whole at the break and stays round the hole
            v.ffx.Clear();
            if (matFloe)
            {
                if (v.floeMat) Destroy(v.floeMat);
                v.floeMat = new Material(matFloe) { name = "L10IceFloe_" + v.s.Id };
                MakePoly(v); MakeFloes(v);
                foreach (var p in v.parts)
                {
                    string n = p.t ? p.t.name : "";
                    v.ffx.Add(new FloeFx { inner = n == "FloeInner", small = n == "Chip" });
                }
                MakeWell(v);   // FIX3: after the parts list (the well is no floe part)
            }
            else { v.polyOk = false; UploadPoly(v); SpawnPieces(v); }
            WriteRows(v);

            var c = v.polyOk ? new Vector3(v.hc.x, iceY + 0.1f, v.hc.y) : v.sinkAt + Vector3.up * 0.1f;
            Snd("l10_ice_bang", v.centre, 1f, v.hull ? Mathf.Lerp(1f, 0.8f, heavy) : 0.92f);
            Snd("l10_ice_crack", c, 0.9f, 0.7f);                                                           // the slab splitting along its cracks
            Snd("l10_ice_splash", c, v.hull ? 1f : 0.65f, v.hull ? Mathf.Lerp(1.05f, 0.85f, heavy) : 1f);
            if (v.pusher) Snd2("l10_ford_bizon", "l10_ice_clink", c, 1f, 1f, 0.75f);
            float k = v.hull ? Mathf.Lerp(0.75f, 1.2f, heavy) : v.pusher ? 0.45f : 0.4f;
            OzWaterSplash.Jet(c, k, 0.05f, WaterWhite);
            OzWaterSplash.Jet(c + Vector3.right * 0.4f, k * 0.45f, 0.3f, WaterWhite);
            if (v.polyOk)
                for (int j = 0; j < PolyN; j++)
                {   // spray thrown up all round the broken edge, and the snow jumping off the ice just outside it
                    var e = Vector2.Lerp(v.hc, v.poly[j], 0.85f);
                    OzWaterSplash.Drops(new Vector3(e.x, iceY + 0.05f, e.y), v.hull ? 1.0f : 0.6f, 12, WaterWhite);
                    var o2 = Vector2.LerpUnclamped(v.hc, v.poly[j], 1.3f);
                    if (j % 2 == 0 && OnSlab(v, o2)) Chips(new Vector3(o2.x, iceY, o2.y), 6, 0.26f);
                }
            else OzWaterSplash.Drops(v.centre, 1.1f, 30, WaterWhite);
        }

        /// <summary>FIX3: the hole's dark open water: one flat fan over the hole polygon 1.2 cm over the water sheet, under the floes, drawn by
        /// the floe shader in its _Well mode after the water (queue), no depth write. A child of the floes' object (goes with them).</summary>
        void MakeWell(SlabView v)
        {
            if (v.wellMat) { Destroy(v.wellMat); v.wellMat = null; }
            v.well = null;
            if (!FxWell || !v.polyOk || !v.pieces || !v.floeMat) return;
            var vs = new Vector3[PolyN + 1]; var us = new Vector2[PolyN + 1]; var ns = new Vector3[PolyN + 1]; var tri = new int[PolyN * 3];
            vs[0] = Vector3.zero; float rs = 0f;
            for (int j = 0; j < PolyN; j++)
            {
                var d = v.poly[j] - v.hc; rs += d.magnitude;
                vs[1 + j] = new Vector3(d.x, 0f, d.y) * 0.98f;
            }
            // uv.x 0: the shader's cheap face path, then _Well replaces it. uv.y = the well's own opacity: 1 everywhere as before, or
            // (NO PLATE) 1 at the middle to 0 at the outline: the shader fades the outer third, so the dark water has no straight rim
            for (int j = 0; j <= PolyN; j++) { ns[j] = Vector3.up; us[j] = new Vector2(0f, fxNoPlate && j > 0 ? 0f : 1f); }
            bool ccw = 0f < Area(v.poly);
            for (int j = 0; j < PolyN; j++) { int a = 1 + j, b = 1 + (j + 1) % PolyN; tri[3 * j] = 0; tri[3 * j + 1] = ccw ? b : a; tri[3 * j + 2] = ccw ? a : b; }
            var m = new Mesh { name = "L10IceFloe" }; m.vertices = vs; m.normals = ns; m.uv = us; m.triangles = tri; m.RecalculateBounds();
            var t = new GameObject("Well").transform; t.SetParent(v.pieces.transform, false); t.position = new Vector3(v.hc.x, iceY + 0.012f, v.hc.y);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = t.gameObject.AddComponent<MeshRenderer>();
            v.wellMat = new Material(v.floeMat) { name = "L10IceWell_" + v.s.Id };
            v.wellMat.SetFloat("_Well", 1f); v.wellMat.SetFloat("_WellK", 0f); v.wellMat.SetFloat("_WellDark", FxWellDark);
            v.wellMat.renderQueue = Mathf.Max(3001, iceSrc ? iceSrc.renderQueue + 1 : 3001);
            mr.sharedMaterial = v.wellMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
            v.well = t; v.wellR = rs / PolyN;
        }

        void BrokenStepFx(SlabView v, float dt, float now)
        {
            float tr = (ZWorld.IceRefreezeTicks - v.s.RefreezeTicks) * 0.01f;   // rules seconds since the break
            float tv = now - v.brokeAt;
            if ((int)(tr * 2f) != (int)((tr - dt) * 2f)) dirty = true;         // the tile values, twice a second
            // the hole closes from its edge (every frame while it does), the star round it fades as the new ice thickens
            float cl = Mathf.Clamp01((tr - FxOpenFor) / Mathf.Max(1f, FxClosedAt - FxOpenFor));
            float inset = cl * cl * (3f - 2f * cl) * FxSkinMetres;
            float op = 1f - Mathf.Clamp01((tr - Mathf.Min(FxClosedAt, 88f)) / 30f);                                                                                                                          
            float wet = Mathf.Clamp01(1f - (tr - 20f) / 30f);
            float fresh = Mathf.MoveTowards(v.fresh, 0f, dt * 0.8f);
            if (inset != v.inset || op != v.op || wet != v.wetFx || fresh != v.fresh) { v.inset = inset; v.op = op; v.wetFx = wet; v.fresh = fresh; WriteRows(v); }
            if (v.well && v.wellMat)
            {   // FIX3: the dark water shrinks with the refreeze front (the skin grows inset metres in from the outline) and fades as it closes
                float k = Mathf.Clamp01(1f - inset / Mathf.Max(0.3f, v.wellR));
                v.well.localScale = new Vector3(Mathf.Max(0.02f, k), 1f, Mathf.Max(0.02f, k));
                v.wellMat.SetFloat("_WellK", FxWellAlpha * Mathf.Clamp01(Mathf.Min(1f, tv * 4f)) * (1f - cl * cl * (3f - 2f * cl)));
                if (cl >= 1f && v.well.gameObject.activeSelf) v.well.gameObject.SetActive(false);
            }
            if (!v.slushSaid && tr >= FxOpenFor) { v.slushSaid = true; Snd2("l10_ford_slush", "l10_ice_creak", v.centre, 0.5f, 1f, 0.7f); }
            if (tr >= 62f && tr - dt * 1.5f < 62f || tr >= 74f && tr - dt * 1.5f < 74f || tr >= FxClosedAt && tr - dt * 1.5f < FxClosedAt)
                Snd("l10_ice_ping", v.centre, 0.5f, 0.9f + 0.2f * Rs(v));                                   // the new ice sings as it sets
            if (!v.pieces) return;
            if (v.ffx.Count == 0) { BrokenStep(v); return; }                                               // no floe shader: the slab set as before

            // water wells up in the seams during the first second
            if (v.wells < 3 && tv > 0.25f + 0.35f * v.wells && v.polyOk)
            {
                var e = Vector2.Lerp(v.hc, v.poly[(v.wells * 3 + 1) % PolyN], 0.5f);
                OzWaterSplash.Drops(new Vector3(e.x, iceY + 0.03f, e.y), 0.4f, 5, WaterWhite); v.wells++;
            }
            float weld = Mathf.Clamp01((tr - (FxOpenFor + 5f)) / Mathf.Max(1f, FxClosedAt - FxOpenFor - 5f)), live = 1f - weld;   // frozen in as the skin closes
            float fade = 1f - Mathf.Clamp01((tr - 98f) / Mathf.Max(1f, FxFloesGoneAt - 98f));
            if (v.floeMat) v.floeMat.SetFloat("_Alpha", 0.96f * fade);                                    // they melt into the new ice: no sinking away, no pop
            if (fade <= 0f) { if (v.pieces.activeSelf) v.pieces.SetActive(false); return; }
            bool push = false; Vector3 pp = Vector3.zero;
            if (v.pusher)
            {
                if (!v.pusher.gameObject.activeInHierarchy) v.pusher = null;
                else
                {
                    pp = v.pusher.position; var d = pp - v.centre; d.y = 0f;
                    float reach = Mathf.Max(v.sizeX, v.sizeZ) * 0.5f + 3f; push = d.sqrMagnitude < reach * reach;
                }
            }
            float settle = 1f - Mathf.Exp(-3.2f * tv) * Mathf.Cos(5.5f * tv);                             // tips in, overshoots, rocks back, settles
            float drift = Mathf.Clamp01(tv / 6f);
            float back = v.hull ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tv - 3.5f) / 6f)) * live : 0f;  // the inner floes drift back over the sunk hull
            bool shoved = false;
            for (int i = 0; i < v.parts.Count && i < v.ffx.Count; i++)
            {
                var p = v.parts[i]; if (!p.t) continue; var f = v.ffx[i];
                float bob = p.bobA * FxFloeBob * (2.4f * Mathf.Exp(-tv / 2.5f) + 0.7f) * live * Mathf.Sin(tv * 6.283f / p.bobT + p.ph);
                float rock = FxFloeRock * (3.5f * Mathf.Exp(-tv / 3f) + 1.1f) * live * Mathf.Sin(tv * 6.283f / (p.bobT * 1.37f) + p.ph * 1.7f);   // degrees
                var dr = p.drift * drift;
                if (f.inner && back > 0f) dr = Vector3.Lerp(dr, p.drift * -0.7f, back);
                if (push)
                {
                    var d = p.t.position - pp; d.y = 0f; float dist = d.magnitude; const float R = 2.7f;
                    if (dist < R)
                    {
                        var n = dist > 0.01f ? d / dist : Vector3.right;
                        f.push += n * ((R - dist) * 3.5f * dt); f.kick = Mathf.Min(1f, f.kick + dt * 4f); shoved = true;
                        if (f.push.sqrMagnitude > 2.2f * 2.2f) f.push = f.push.normalized * 2.2f;
                    }
                }
                f.kick = Mathf.MoveTowards(f.kick, 0f, dt * 0.5f);
                dr += f.push;
                float deg = Mathf.Clamp(p.tiltDeg * settle + rock + f.kick * 9f, -MaxTiltDeg, MaxTiltDeg);
                p.t.localRotation = Quaternion.AngleAxis(deg, p.tilt) * Quaternion.AngleAxis(p.spin * drift, Vector3.up) * p.r0;
                p.t.localPosition = p.p0 + dr + Vector3.up * (-p.drop * Mathf.Clamp01(tv / 0.35f) + bob);
            }
            if (shoved && now >= v.pushSound)
            {   // the Bizon's own: ice crunching against its hull, spray off the bow
                v.pushSound = now + 0.33f;
                Snd2("l10_ford_bizon", "l10_ice_clink", pp, 0.8f, 0.9f + 0.2f * Rs(v), 0.7f + 0.2f * Rs(v));
                if (Rs(v) < 0.5f) Snd("l10_ice_creak", pp, 0.6f, 0.7f);
                var fw = v.pusher.forward; fw.y = 0f;
                OzWaterSplash.Drops(new Vector3(pp.x, iceY + 0.05f, pp.z) + fw.normalized * 1.5f, 0.45f, 5, WaterWhite);
            }
            if (tv > 1.0f && tv < 7f && now - v.lastClink > 0.9f) { v.lastClink = now; Snd("l10_ice_clink", v.centre, 0.7f * Mathf.Exp(-tv / 4f), 0.9f + 0.2f * Rs(v)); }
        }

        void RefreezeNowFx(SlabView v)
        {
            v.broken = false; v.stage = 0; dirty = true; Refreezes++;
            KillPieces(v); v.ffx.Clear(); v.pusher = null;
            if (v.floeMat) { Destroy(v.floeMat); v.floeMat = null; }
            v.hasCrack = false; v.front = v.frontTo = 0f; v.op = 0f; v.wetFx = 0f; v.fresh = 0f; v.refade = 1f;
            WriteRows(v);
            Snd("l10_ice_ping", v.centre, 0.8f, 1f);
        }

        // ------------------------------------------------------------------ the sinking hull, by vehicle kind
        void StartSinkFx(ZObject o, UnitView v, Vector3 p)
        {
            if (SinkDrama && StartSinkDrama(o, v, p)) return;                                                                                                                                
            float wg = Weight(o.Type);
            var t = v.transform; var fwd = t.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            float sign = -1f;                                                    // tanks go tail first: the turret and the gun are the last above the water
            if (!Tank(o.Type))
            {   // the others tip toward the hole they stand over
                sign = 1f;
                int si = w.IceSlabIndex(Mathf.FloorToInt(p.x * 0.5f), Mathf.FloorToInt(-p.z * 0.5f));
                if (si >= 0 && si < slabs.Count && slabs[si].polyOk)
                {
                    var to = new Vector3(slabs[si].hc.x - p.x, 0f, slabs[si].hc.y - p.z);
                    if (to.sqrMagnitude > 0.04f && Vector3.Dot(to, fwd) < 0f) sign = -1f;
                }
            }
            var s = new SinkFx
            {
                t = t, v = v, p0 = t.position, r0 = t.rotation, fwd = fwd, right = Vector3.Cross(Vector3.up, fwd), t0 = Time.time, weight = wg, sign = sign,
                depth = Mathf.Lerp(2.8f, 4.6f, wg), dur = Mathf.Lerp(2.3f, 4.3f, wg), hang = Mathf.Lerp(0.35f, 0.9f, wg), pitch = Mathf.Lerp(30f, 20f, wg),
                o = o,
            };
            if (FxSinkToHole)
            {                                                                                                                          
                // break is drawn after this call)
                s.hang = Mathf.Lerp(FxHangLight, FxHangHeavy, wg); s.underT = Mathf.Lerp(FxUnderLight, FxUnderHeavy, wg); s.dur = 0.35f + s.hang + s.underT;
                s.tiltMax = Mathf.Lerp(FxTiltLight, FxTiltHeavy, wg);
                s.dir = sign < 0f ? -fwd : fwd; s.axis = Vector3.Cross(Vector3.up, s.dir); s.flat = Vector3.zero;
            }
                                                                                                                                                 
            // view was put away 3.2 s later with the tip only a little under: the last part down is now as deep as the hull's farthest drawn point
            // from its pivot (any turn) + 0.4 m, so nothing can be above the water when the view goes (measured once, at the start)
            float reach = 0f;
            foreach (var r in v.GetComponentsInChildren<Renderer>())
            {
                if (!r || !r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                var b = r.bounds; reach = Mathf.Max(reach, Vector3.Distance(b.center, s.p0) + b.extents.magnitude);
            }
            s.deep = Mathf.Max(2.2f, Mathf.Min(reach, 12f) + 0.4f - s.depth);
            v.HoldForDeath(s.dur + 3.6f);
            fxSinkers.Add(s);
            Snd2("l10_ford_plunge", "l10_ice_sink", p, 1f, 1f, 1.05f - 0.3f * wg);
            OzWaterSplash.Drops(p + Vector3.up * 0.2f, 0.8f + 0.5f * wg, 26, WaterWhite);                  // the spray ring round the hull (the column: BreakNowFx)
        }

        void SinkStepFx()
        {
            SinkStepDrama();   // kit l10_sink_drama: its own hulls and ice chunks (nothing when none)
            float now = Time.time;
            for (int i = fxSinkers.Count - 1; i >= 0; i--)
            {
                var s = fxSinkers[i]; float t = now - s.t0;
                if (!s.t || !s.v) { fxSinkers.RemoveAt(i); continue; }
                if (t > s.dur + 3.2f) { s.v.Hide(); fxSinkers.RemoveAt(i); continue; }                    // put away deep in the dark water, never at the surface
                if (FxSinkToHole && s.underT > 0f)
                {                                                                                                                   
                    if (!s.looked && s.o != null)
                    {
                        SlabView hv = null; float bd = 1e9f; var p2 = new Vector2(s.p0.x, s.p0.z);
                        foreach (var sv in slabs)
                        {
                            if (!sv.broken || !sv.polyOk || !w.IceTouches(s.o, sv.s)) continue;
                            float d2 = (p2 - sv.hc).sqrMagnitude; if (d2 < bd) { bd = d2; hv = sv; }
                        }
                        if (hv != null || t > 0.3f) s.looked = true;
                        if (hv != null)
                        {
                            s.flat = new Vector3(hv.hc.x - s.p0.x, 0f, hv.hc.y - s.p0.z); s.toHole = true;
                            if (s.flat.sqrMagnitude > 0.25f) { s.dir = s.flat.normalized; s.axis = Vector3.Cross(Vector3.up, s.dir); }
                        }
                    }
                    float a1 = Mathf.Clamp01(t / 0.35f), h1 = Mathf.Clamp01((t - 0.35f) / s.hang), u1 = Mathf.Clamp01((t - 0.35f - s.hang) / s.underT);
                    float sa1 = a1 * a1 * (3f - 2f * a1), sh1 = h1 * h1 * (3f - 2f * h1), su1 = u1 * u1 * (3f - 2f * u1);
                    float deeper1 = Mathf.Clamp01((t - s.dur) / 3.2f) * s.deep;
                    float down1 = 0.18f * sa1 + 0.32f * sh1 + (s.depth - 0.5f) * Mathf.Pow(u1, 2.2f) + deeper1;      // the ice gives, it hangs and settles, then slow and faster
                    float tilt1 = s.tiltMax * (0.08f * sa1 + 0.22f * sh1 + 0.70f * su1);                             // toward the hole: that end goes first
                    float roll1 = (4f * Mathf.Sin(t * 2.9f) + 2f * Mathf.Sin(t * 4.7f + 1f)) * a1 * (1f - u1);
                    var move1 = s.flat * (0.30f * sh1 + 0.70f * su1) + s.dir * (0.7f * u1 * u1);                     // into the hole, then on down its own slope
                    s.t.rotation = Quaternion.AngleAxis(roll1, s.dir) * Quaternion.AngleAxis(tilt1, s.axis) * s.r0;
                    s.t.position = s.p0 + Vector3.down * down1 + move1;
                    var at1 = new Vector3(s.p0.x + move1.x, iceY + 0.02f, s.p0.z + move1.z);
                    if (!s.under && u1 >= 0.93f)
                    {   // the water closes over it: a gulp, a low dome of water, the big bubbles
                        s.under = true; s.nextBub = now + 0.15f;
                        OzWaterSplash.Jet(at1, 0.16f + 0.14f * s.weight, 0f, WaterWhite);
                        OzWaterSplash.Drops(at1, 0.9f + 0.5f * s.weight, 12, WaterWhite);
                        Snd2("l10_ford_gurgle", "l10_ice_bubbles", at1, 1f, 1f, 0.75f);
                    }
                    if (!s.last && t >= s.dur + 2.2f)
                    {
                        s.last = true;
                        OzWaterSplash.Drops(at1, 0.5f, 6, BubbleBlue);
                        Snd2("l10_ford_gurgle", "l10_ice_bubbles", at1, 0.8f, 0.8f, 0.6f);
                    }
                    if (now >= s.nextBub && t > 0.3f)
                    {   // welling water and foam while it hangs, bubbles thickening as it slides, a thinning trail after
                        float gap1 = !s.under ? Mathf.Lerp(0.22f, 0.07f, u1) : Mathf.Lerp(0.14f, 0.6f, Mathf.Clamp01((t - s.dur) / 3f));
                        s.nextBub = now + gap1;
                        var q1 = Random.insideUnitSphere * (0.6f + 0.8f * s.weight); q1.y = 0f;
                        OzWaterSplash.Drops(at1 + q1, !s.under && u1 < 0.05f ? 0.3f : 0.14f, !s.under ? 3 : 2, BubbleBlue);
                    }
                    continue;
                }
                float a = Mathf.Clamp01(t / 0.3f), h = Mathf.Clamp01((t - 0.3f) / s.hang), u = Mathf.Clamp01((t - 0.3f - s.hang) / Mathf.Max(0.5f, s.dur - 0.3f - s.hang));
                float sa = a * a * (3f - 2f * a), sh = h * h * (3f - 2f * h), su = u * u * (3f - 2f * u);
                float deeper = Mathf.Clamp01((t - s.dur) / 3.2f) * s.deep;                                // it keeps going down after it is under (skeptic: as deep as its reach)
                float down = 0.22f * sa + 0.38f * h * h + (s.depth - 0.6f) * Mathf.Pow(u, 2.4f) + deeper;   // the ice gives, it hangs, then slow and faster
                float pitch = s.sign * s.pitch * (0.25f * sa + 0.35f * sh + 0.9f * su);
                float roll = 5f * Mathf.Sin(t * 2.9f) * a * (1f - u);
                var along = s.fwd * (s.sign * 0.9f * u * u);
                s.t.rotation = Quaternion.AngleAxis(roll, s.fwd) * Quaternion.AngleAxis(pitch, s.right) * s.r0;
                s.t.position = s.p0 + Vector3.down * down + along;
                var at = new Vector3(s.p0.x + along.x, iceY + 0.02f, s.p0.z + along.z);
                if (!s.under && u >= 0.97f)
                {   // the water closes over it: a gulp, a low dome of water, the big bubbles
                    s.under = true; s.nextBub = now + 0.15f;
                    OzWaterSplash.Jet(at, 0.16f + 0.14f * s.weight, 0f, WaterWhite);
                    OzWaterSplash.Drops(at, 0.9f + 0.5f * s.weight, 12, WaterWhite);
                    Snd2("l10_ford_gurgle", "l10_ice_bubbles", at, 1f, 1f, 0.75f);
                }
                if (!s.last && t >= s.dur + 2.2f)
                {   // the last gurgle
                    s.last = true;
                    OzWaterSplash.Drops(at, 0.5f, 6, BubbleBlue);
                    Snd2("l10_ford_gurgle", "l10_ice_bubbles", at, 0.8f, 0.8f, 0.6f);
                }
                if (now >= s.nextBub && t > 0.3f)
                {   // welling water and foam while it hangs, bubbles thickening as it slides, a thinning trail after
                    float gap = !s.under ? Mathf.Lerp(0.26f, 0.08f, u) : Mathf.Lerp(0.16f, 0.6f, Mathf.Clamp01((t - s.dur) / 3f));
                    s.nextBub = now + gap;
                    var q = Random.insideUnitSphere * (0.6f + 0.8f * s.weight); q.y = 0f;
                    OzWaterSplash.Drops(at + q, !s.under && u < 0.05f ? 0.3f : 0.14f, !s.under ? 3 : 2, BubbleBlue);
                }
            }
        }
    }
}

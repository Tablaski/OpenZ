using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                             
                                                                                                                                              
                                     
                            
                                                                                                                                            
                                                                                                                                              
                                                                   
                                                                                                                                              
                                                                                                                                          
                                                                                     
                                                                                                                                         
                                                                                                                
               
                                                                                                                                           
                                                                                                                                      
                                                                                                         
                  
    public partial class RepairBayView
    {
        public static bool HoloOn = true;
        /// <summary>A mote every MoteEvery s (x 0.7..1.3), its size (m), the wash's tint and strength, its fade (s), the light's period (s),
        /// the tink's and the ring's level.</summary>
        public static float MoteEvery = 0.028f, MoteSize = 0.42f, WashTint = 0.16f, WashGain = 0.25f, FadeOut = 0.5f, LightEvery = 0.5f, TinkVol = 0.09f, RingVol = 0.12f;
        public const int MaxMotes = 80;
                                                                                                                                                 
                                                                                                                                         
                                                                                                                                            
                                                                                                                                             
                                                                                                                                          
                                                                                                                               
        public static bool WashRim = true;
        public static float WashAlpha = 0.2f, WashFlash = 0.3f, WashNight = 0.3f, LightGain = 0.8f;
        /// <summary>Round 3: the share of motes that are hologram voxels (the rest hot embers) and how far a voxel leans to the pale (the
        /// bridge's 0.35 read as pale paper confetti up close; 0.1 keeps it construction orange).</summary>
        public static float MoteHoloShare = 0.5f, MotePale = 0.1f;
                                                                                                                                               
                                                                                                                                            
                                                                                                                                        
                                                                                                                                            
                                                                                                                                           
                                                                                                                                            
                                                       
        public static bool SparkMotes = true;
                                                                                                                                  
        // average, was 0.15-0.2), 22 a second (was 15), at most 40 in the air (was 30), no white core (CoreMix 0, was 0.35) and intensity
        // 2.2 (was 4, which the tonemapper clipped to yellow-white), so the head stays OzBridgeRestore's orange (1, 0.62, 0.2).
        public static float SparkEvery = 1f / 22f, SparkWidthMin = 0.24f, SparkWidthMax = 0.28f, SparkTrail = 0.07f, SparkTrailMax = 0.55f, SparkIntensity = 2.2f,
                            SparkTaper = 0.6f, SparkCoreMix = 0f, SparkNight = 0.5f, SparkLandGlow = 0.26f, SparkLandAlpha = 0.35f;
        public const int MaxSparks = 40;
        public static int SparkMaterialFails;
        static readonly int PaleMixId = Shader.PropertyToID("_PaleMix");
                                              
        public static int HoloJobs, Motes, MotesLanded, WashFrames, WashDraws, Tinks, Rings, HoloLights, HoloOffscreenFrames;

        /// <summary>The crane's two beam emitters (station frame: x east, z north, y up, m): under the gantry beam either side of the hook.</summary>
        static readonly Vector3 BeamWest = new Vector3(-1.5f, 4.8f, 1.6f), BeamEast = new Vector3(1.6f, 4.8f, 1.6f);
        static readonly Color Glow = new Color(1f * 2.4f, 0.5f * 2.4f, 0.12f * 2.4f, 1f), OrangeLight = new Color(1f, 0.55f, 0.18f);
        static readonly string[] TinkClips = { "sd_lamp_glass_a", "sd_lamp_glass_b" }, RingClips = { "br_restore_ring_a" };

        sealed class Mote
        {
            public Transform t; public MeshRenderer r; public bool busy, holo; public int st;
            public Vector3 from, to, spin; public Quaternion rot; public float t0, len, arc, flick, size, glowT;
        }
        sealed class Holo
        {
            public int st, veh = -1; public bool active, seen, rung, apron; public float gain, hitAt = -9f, nextMote, nextLight, nextTink, progress;
            public UnitView v; public Transform root; public Renderer body, hookR; public Bounds hull;
            public readonly List<MeshFilter> mfs = new List<MeshFilter>(); public readonly List<Renderer> rs = new List<Renderer>();
        }
        readonly Dictionary<int, Holo> holos = new Dictionary<int, Holo>();
        readonly List<Mote> motes = new List<Mote>();
        readonly List<int> holoDone = new List<int>();
        static readonly List<MeshFilter> tmpMf = new List<MeshFilter>(128);
        MaterialPropertyBlock holoMpb;
        static Mesh moteCube;

        static Mesh MoteCube()
        {
            if (moteCube) return moteCube;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            moteCube = go.GetComponent<MeshFilter>().sharedMesh;
            var col = go.GetComponent<Collider>(); if (col) DestroyImmediate(col);
            Destroy(go);
            return moteCube;
        }

        /// <summary>Update, per working station: its job (bound to the vehicle on the pad), new motes while it is on screen.</summary>
        void HoloStep(ZObject st, ZObject u, UnitView v, float now)
        {
            if (!HoloOn) return;
            var mats = OzBridgeRestore.Materials(); if (mats == null) return;
            var g = ZGame.I; if (g == null) return;
            if (!holos.TryGetValue(st.Id, out var h)) { h = new Holo { st = st.Id }; holos[st.Id] = h; }
            if (h.veh != u.Id || !h.v)
            {
                h.veh = u.Id; h.v = v; h.rung = false; h.mfs.Clear(); h.rs.Clear(); HoloJobs++;
                tmpMf.Clear(); v.GetComponentsInChildren(false, tmpMf);
                foreach (var mf in tmpMf)
                {
                    if (!mf.sharedMesh || mf.name.StartsWith("OZ_")) continue;
                    var r = mf.GetComponent<MeshRenderer>(); if (!r || !r.enabled) continue;
                    var m = r.sharedMaterial; if (m && m.renderQueue >= 3000) continue;
                    h.mfs.Add(mf); h.rs.Add(r);
                }
                h.root = null; h.body = null; h.hookR = null;
                if (g.StaticViews.TryGetValue(st.Id, out var go) && go)
                {
                    h.root = go.transform; int best = 0;
                    foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (!f.sharedMesh) continue;
                        if (f.name == "anim_hook") { h.hookR = f.GetComponent<Renderer>(); continue; }
                        if (f.name.StartsWith("anim_") || f.name.StartsWith("OZ_")) continue;
                        if (f.sharedMesh.vertexCount > best) { best = f.sharedMesh.vertexCount; h.body = f.GetComponent<Renderer>(); }
                    }
                }
                h.nextMote = now + 0.15f; h.nextLight = now + 0.2f;
            }
            h.active = true; h.progress = Mathf.Max(0f, st.RepairPadProgress); h.apron = ZObject.RepairApronFor(u);
            HullOf(h);
            h.seen = (h.body && h.body.isVisible) || (h.rs.Count > 0 && h.rs[0] && h.rs[0].isVisible);
            if (!h.seen) { HoloOffscreenFrames++; h.nextMote = now; return; }
            if (h.nextMote < now - 0.3f) h.nextMote = now;
            if (SparkMotes) while (now >= h.nextMote) { h.nextMote += SparkEvery * Random.Range(0.8f, 1.2f); SpawnSpark(h, now); }    // round 4: the bridge's sparks on one arc
            else while (now >= h.nextMote) { h.nextMote += (WashRim ? MoteEvery : 0.05f) * Random.Range(0.7f, 1.3f); Spawn(h, mats, now); }   // round 2 (WashRim off): 0.05 s
            if (now >= h.nextLight)
            {
                h.nextLight = now + LightEvery;
                float day = SparkMotes ? 1f - Mathf.Clamp01(NightGrade.NightK) : 1f;                                          // round 4: no added light at night
                var fx = FxManager.I; if (fx && day > 0.05f) { fx.AddLight(h.hull.center + Vector3.up * (h.hull.extents.y + 0.8f), OrangeLight, 1.2f * (WashRim ? LightGain : 1f) * day, 5f, LightEvery * 1.15f, 0.12f, false); HoloLights++; }
            }
        }

        /// <summary>Update: the station stopped working (healed, called off, lost): the wash fades, the ring when the vehicle is whole.</summary>
        void HoloIdle(int stId, float now)
        {
            if (!holos.TryGetValue(stId, out var h) || !h.active) return;
            h.active = false;
            if (!h.rung && h.v && (h.progress >= 0.98f || (h.v.Obj != null && !h.v.Obj.Destroyed && h.v.Obj.Health >= h.v.Obj.MaxHealth)))                                                                                    
            {
                h.rung = true; h.hitAt = now; Rings++;
                var au = CombatAudio.I; if (au) au.PlayPitched("bay_holo_ring", h.hull.center, RingVol, 0f, h.veh, 1.1f, RingClips);
            }
        }

        /// <summary>Update: every 20 % of the repair (the green pulse), a short warm flash on the wash.</summary>
        void HoloHit(int stId, float now) { if (holos.TryGetValue(stId, out var h)) h.hitAt = now; }

        static void HullOf(Holo h)
        {
            bool any = false; var b = new Bounds();
            for (int i = 0; i < h.rs.Count; i++) { var r = h.rs[i]; if (!r || !r.enabled) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any && h.v) b = new Bounds(h.v.transform.position + Vector3.up, new Vector3(2f, 1.5f, 3f));
            h.hull = b;
        }

        Vector3 Emitter(Holo h)
        {
            float pick = Random.value;
            if (pick < 0.5f && h.hookR && !OzStationCrane.Away(h.st)) { var hb = h.hookR.bounds; return new Vector3(hb.center.x, hb.min.y + 0.05f, hb.center.z); }
            var f = pick < 0.75f ? BeamWest : BeamEast;
            return h.root ? h.root.TransformPoint(new Vector3(-f.x, f.y, -f.z)) : h.hull.center + Vector3.up * 4f;
        }

        /// <summary>A landing spot on the hull: its top (45 %) or the flank facing the camera, like the weld spots (PickSpot), from the
        /// listed renderers' bounds (no search of the vehicle).</summary>
        Vector3 HullSpot(Holo h)
        {
            var b = h.hull; var c = b.center; var e = b.extents;
            var cam = Camera.main; Vector3 tc = cam ? cam.transform.position - c : Vector3.back; tc.y = 0f;
            float sx = tc.x >= 0f ? 1f : -1f, sz = tc.z >= 0f ? 1f : -1f; bool sideX = Mathf.Abs(tc.x) > Mathf.Abs(tc.z);
            if (Random.value < 0.45f) return new Vector3(c.x + e.x * Random.Range(-0.7f, 0.7f), b.max.y - 0.03f, c.z + e.z * Random.Range(-0.75f, 0.75f));
            float y = b.min.y + e.y * 2f * Random.Range(0.35f, 0.8f);
            return sideX ? new Vector3(c.x + sx * e.x * 0.9f, y, c.z + e.z * Random.Range(-0.7f, 0.7f)) : new Vector3(c.x + e.x * Random.Range(-0.7f, 0.7f), y, c.z + sz * e.z * 0.9f);
        }

        void Spawn(Holo h, Material[] mats, float now)
        {
            Mote m = null;
            for (int i = 0; i < motes.Count; i++) if (!motes[i].busy) { m = motes[i]; break; }
            if (m == null)
            {
                if (motes.Count >= (WashRim ? MaxMotes : 48)) return;                                        // round 2 (WashRim off): 48
                var go = new GameObject("OZ_RepairMote"); go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = MoteCube();
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                m = new Mote { t = go.transform, r = r }; motes.Add(m);
            }
            m.holo = Random.value < (WashRim ? MoteHoloShare : 0.68f);
            m.r.sharedMaterial = m.holo ? mats[0] : mats[1];
            m.st = h.st; m.from = Emitter(h); m.to = HullSpot(h);
            float dist = Vector3.Distance(m.from, m.to);
            m.len = Mathf.Clamp(0.45f + 0.06f * dist, 0.5f, 1.1f) * Random.Range(0.9f, 1.1f);
            m.arc = Random.Range(0.25f, 0.7f) + 0.05f * dist;
            if (WashRim && h.apron) { m.len = Mathf.Clamp(0.6f + 0.09f * dist, 0.8f, 1.5f) * Random.Range(0.9f, 1.1f); m.arc = Random.Range(0.9f, 1.5f) + 0.12f * dist; }   // round 3: the visible arc from the crane out to the apron
            m.size = (WashRim ? MoteSize : 0.3f) * Random.Range(0.75f, 1.25f) * (m.holo ? 1f : 0.7f);            // round 2 (WashRim off): 0.3 m
            m.spin = Random.onUnitSphere * Random.Range(90f, 260f); m.rot = Random.rotation; m.flick = Random.value * 6.283f;
            m.t0 = now; m.glowT = 0f; m.busy = true;
            m.t.SetPositionAndRotation(m.from, m.rot); m.t.localScale = Vector3.one * m.size * 0.45f;
            m.r.enabled = true; Motes++;
        }

        void LateUpdate()
        {
            float now = Time.time, dt = Time.deltaTime;
            var mats = OzBridgeRestore.Materials();
            holoMpb ??= new MaterialPropertyBlock();
            // the wash on each hull
            holoDone.Clear();
            foreach (var kv in holos)
            {
                var h = kv.Value;
                h.gain = Mathf.MoveTowards(h.gain, h.active && HoloOn ? 1f : 0f, dt / (h.active ? 0.35f : Mathf.Max(0.05f, FadeOut)));
                if (!h.v || (!h.active && h.gain <= 0f)) { holoDone.Add(kv.Key); continue; }
                if (!h.active) { HullOf(h); h.seen = h.rs.Count > 0 && h.rs[0] && h.rs[0].isVisible; }
                if (mats == null || !h.seen || h.gain <= 0.001f) continue;
                if (WashRim) DrawRim(h, mats[0], now); else DrawWash(h, mats[1], now);
                WashFrames++;
            }
            foreach (var id in holoDone) holos.Remove(id);
            // the motes
            if (mats != null) StepMotes(now, dt);
            if (sparkN > 0) StepSparks(now);
        }

        // ------------------------------------------------------------------ round 4: the sparks (one dynamic mesh, one draw, no garbage per frame)
        struct Spark { public int st; public Vector3 from, mid, to; public float t0, len, w; }
        readonly Spark[] sparks = new Spark[MaxSparks];
        int sparkN;
        Mesh sparkMesh; Material sparkMat;
        readonly List<Vector3> sv = new List<Vector3>(MaxSparks * 4), sn = new List<Vector3>(MaxSparks * 4);
        readonly List<Color> sc = new List<Color>(MaxSparks * 4);
        readonly List<Vector4> su = new List<Vector4>(MaxSparks * 4);
        readonly List<int> si = new List<int>(MaxSparks * 6);
        static readonly Color SparkLinear = new Color(1f, 0.62f, 0.2f).linear;                                                  // OzBridgeRestore's Spark colour (1, 0.62, 0.2)
        static readonly Color SparkGlint = new Color(1f * 1.6f, 0.62f * 1.6f, 0.2f * 1.6f, 1f);

        bool SparkReady()
        {
            if (sparkMat && sparkMesh) return true;
            if (SparkMaterialFails > 3) return false;
            var fxp = OpenZFxPlayer.I; if (!fxp) return false;
            var m = fxp.CloneChannelMaterial("wv2_spark");
            if (!m || !m.HasProperty("_StreakTaper")) { SparkMaterialFails++; if (m) Destroy(m); return false; }
            m.name = "OZ_RepairSpark"; m.hideFlags = HideFlags.DontSave;
            m.SetFloat("_StreakTaper", SparkTaper); m.SetFloat("_StreakBlur", 0f); m.SetFloat("_UseVertexColor", 1f);
            m.SetFloat("_Intensity", SparkIntensity); m.SetFloat("_CoreMix", SparkCoreMix);
            sparkMat = m;
            sparkMesh = new Mesh { name = "OZ_RepairSparks", hideFlags = HideFlags.DontSave }; sparkMesh.MarkDynamic();
            return true;
        }

        /// <summary>The crane's one emitter: the hook's tip while the hook is home and its box reads sane, else the middle under the beam.</summary>
        Vector3 SparkEmitter(Holo h)
        {
            Vector3 beam = h.root ? h.root.TransformPoint(new Vector3(-(BeamWest.x + BeamEast.x) * 0.5f, BeamWest.y, -BeamWest.z)) : h.hull.center + Vector3.up * 4f;
            if (h.hookR && !OzStationCrane.Away(h.st) && h.root)
            {
                var hb = h.hookR.bounds; var tip = new Vector3(hb.center.x, hb.min.y + 0.05f, hb.center.z);
                float up = tip.y - h.root.position.y; var flat = tip - beam; flat.y = 0f;
                if (up > 1.2f && up < 7f && flat.sqrMagnitude < 9f) return tip;                                                                                                                 
            }
            return beam;
        }

        void SpawnSpark(Holo h, float now)
        {
            if (sparkN >= MaxSparks || !SparkReady()) return;
            var from = SparkEmitter(h) + Random.insideUnitSphere * 0.08f;
            var b = h.hull; var c = b.center; var e = b.extents;
            var to = new Vector3(c.x + e.x * Random.Range(-0.45f, 0.45f), b.max.y - 0.02f, c.z + e.z * Random.Range(-0.5f, 0.5f));   // ON the hull's top
            float dist = Vector3.Distance(from, to);
            var mid = (from + to) * 0.5f + Vector3.up * (0.5f + 0.1f * dist);                                                     // one arc: the same lift for every spark
            sparks[sparkN++] = new Spark { st = h.st, from = from, mid = mid, to = to, t0 = now, len = Mathf.Clamp(0.55f + 0.07f * dist, 0.7f, 1.4f) * Random.Range(0.95f, 1.05f), w = Random.Range(SparkWidthMin, SparkWidthMax) };
            Motes++;
        }

        void StepSparks(float now)
        {
            var cam = Camera.main; if (!cam || !SparkReady()) { sparkN = 0; return; }
            var fx = OpenZFxPlayer.I;
            float night = Mathf.Lerp(1f, SparkNight, Mathf.Clamp01(NightGrade.NightK));
            var cp = cam.transform.position;
            sv.Clear(); sn.Clear(); sc.Clear(); su.Clear(); si.Clear();
            Vector3 lo = new Vector3(1e9f, 1e9f, 1e9f), hi = -lo;
            for (int i = 0; i < sparkN; i++)
            {
                var s = sparks[i];
                float k = (now - s.t0) / Mathf.Max(0.05f, s.len);
                if (k >= 1f)
                {   // sinks into the hull: a small glint, the tink
                    MotesLanded++;
                    if (fx && fx.ChannelRoom("wv2_glow")) fx.EmitChannel("wv2_glow", s.to, Vector3.zero, 0.2f, SparkLandGlow, SparkGlint, SparkLandAlpha * night);
                    if (holos.TryGetValue(s.st, out var h) && now >= h.nextTink && h.active)
                    {
                        h.nextTink = now + Random.Range(0.28f, 0.5f); Tinks++;
                        var au = CombatAudio.I; if (au) au.PlayPitched("bay_holo_tink", s.to, TinkVol, 0f, h.veh, Random.Range(1.15f, 1.4f), TinkClips);
                    }
                    sparks[i] = sparks[--sparkN]; i--; continue;
                }
                float ek = 1f - (1f - k) * (1f - k);                                                                              // leaves quick, slows as it sinks in
                float u = 1f - ek;
                var pos = u * u * s.from + 2f * u * ek * s.mid + ek * ek * s.to;
                var tan = 2f * u * (s.mid - s.from) + 2f * ek * (s.to - s.mid);                                                  // d pos / d ek
                float speed = tan.magnitude * 2f * (1f - k) / Mathf.Max(0.05f, s.len);                                           // m/s
                var view = pos - cp; float vl = view.magnitude; if (vl < 1e-3f) continue; view /= vl;
                var dir = tan - view * Vector3.Dot(tan, view);
                if (dir.sqrMagnitude < 1e-6f) dir = cam.transform.up; dir.Normalize();
                var side = Vector3.Cross(dir, view).normalized;
                float sink = k > 0.82f ? Mathf.Lerp(1f, 0.55f, (k - 0.82f) / 0.18f) : 1f;
                float w = s.w * sink;
                float len = Mathf.Clamp(speed * SparkTrail, w, Mathf.Max(w, SparkTrailMax));
                float a = Mathf.Clamp01(k / 0.1f) * (k > 0.82f ? Mathf.Lerp(1f, 0f, (k - 0.82f) / 0.18f) : 1f) * night;
                if (!OzMotion.Reduced && Random.value < 0.06f) a *= Random.Range(0.45f, 0.75f);                                // the hologram's glitch flicker, softer
                var front = pos + dir * (w * 0.5f); var back = front - dir * len; var sw = side * (w * 0.5f);
                int v0 = sv.Count;
                sv.Add(front + sw); sv.Add(front - sw); sv.Add(back - sw); sv.Add(back + sw);
                su.Add(new Vector4(0f, 1f, k, 0f)); su.Add(new Vector4(0f, 0f, k, 0f)); su.Add(new Vector4(1f, 0f, k, 0f)); su.Add(new Vector4(1f, 1f, k, 0f));
                var col = new Color(SparkLinear.r, SparkLinear.g, SparkLinear.b, a);
                for (int q = 0; q < 4; q++) { sc.Add(col); sn.Add(-view); }
                si.Add(v0); si.Add(v0 + 1); si.Add(v0 + 2); si.Add(v0); si.Add(v0 + 2); si.Add(v0 + 3);
                lo = Vector3.Min(lo, Vector3.Min(front, back)); hi = Vector3.Max(hi, Vector3.Max(front, back));
            }
            if (sv.Count == 0) return;
            sparkMesh.Clear();
            sparkMesh.SetVertices(sv); sparkMesh.SetNormals(sn); sparkMesh.SetColors(sc); sparkMesh.SetUVs(0, su); sparkMesh.SetTriangles(si, 0, false);
            var bb = new Bounds(); bb.SetMinMax(lo - Vector3.one, hi + Vector3.one); sparkMesh.bounds = bb;
            Graphics.DrawMesh(sparkMesh, Matrix4x4.identity, sparkMat, 0, null, 0, null, ShadowCastingMode.Off, false);
        }

        void DrawWash(Holo h, Material energy, float now)
        {
            var v = h.v; var b = h.hull;
            var ax = v.transform.forward; ax.y = 0f; if (ax.sqrMagnitude < 1e-4f) ax = Vector3.forward; ax.Normalize();
            var axB = Vector3.Cross(Vector3.up, ax);
            float half = Mathf.Max(0.5f, Mathf.Abs(ax.x) * b.extents.x + Mathf.Abs(ax.z) * b.extents.z);
            float front = Mathf.Lerp(0.08f, 1.04f, Mathf.Clamp01(h.active ? h.progress : 1f));
            float hit = Mathf.Clamp01(1f - (now - h.hitAt) / 0.35f) * 0.5f;
            holoMpb.Clear();
            holoMpb.SetFloat(OzBridgeRestore.AlphaId, 1f); holoMpb.SetFloat(OzBridgeRestore.HitId, hit);
            holoMpb.SetFloat(OzBridgeRestore.GainId, Mathf.Clamp01(h.gain * WashGain)); holoMpb.SetFloat(OzBridgeRestore.ClockId, now);
            holoMpb.SetVector(OzBridgeRestore.CutId, new Vector4(-1e4f, 1e4f, -1e4f, 1e4f));
            holoMpb.SetVector(OzBridgeRestore.AxisId, new Vector4(ax.x, 0f, ax.z, half)); holoMpb.SetVector(OzBridgeRestore.AxisBId, new Vector4(axB.x, 0f, axB.z, 0f));
            holoMpb.SetVector(OzBridgeRestore.CentreId, b.center);
            holoMpb.SetVector(OzBridgeRestore.FrontId, new Vector4(front, 0.09f, WashTint, h.active ? 1f : 0.4f));
            for (int i = 0; i < h.mfs.Count; i++)
            {
                var mf = h.mfs[i]; var r = h.rs[i];
                if (!mf || !r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var mesh = mf.sharedMesh; if (!mesh) continue;
                var m = mf.transform.localToWorldMatrix; int layer = mf.gameObject.layer;
                for (int s = 0; s < mesh.subMeshCount; s++) { Graphics.DrawMesh(mesh, m, energy, layer, null, s, holoMpb, ShadowCastingMode.Off, false); WashDraws++; }
            }
        }

        /// <summary>Round 3: the hull's hologram rim. The bridge's HOLOGRAM look (mode 0) at WashAlpha: a faint fill (0.10 x alpha face on), a
        /// faint 1 m grid, a thin view rim on the silhouette and a slow scan line along the hull; no cut-plane edges. A short flash (0.3 s)
        /// at every 20 %; at night only WashNight of it, so the hull never lights up.</summary>
        void DrawRim(Holo h, Material holo, float now)
        {
            var v = h.v; var b = h.hull;
            var ax = v.transform.forward; ax.y = 0f; if (ax.sqrMagnitude < 1e-4f) ax = Vector3.forward; ax.Normalize();
            var axB = Vector3.Cross(Vector3.up, ax);
            float half = Mathf.Max(0.5f, Mathf.Abs(ax.x) * b.extents.x + Mathf.Abs(ax.z) * b.extents.z);
            float flash = Mathf.Clamp01(1f - (now - h.hitAt) / 0.3f);
            float night = Mathf.Lerp(1f, WashNight, Mathf.Clamp01(NightGrade.NightK));
            float a = Mathf.Clamp01(h.gain) * (WashAlpha + WashFlash * flash) * night;
            if (a <= 0.002f) return;
            holoMpb.Clear();
            holoMpb.SetFloat(OzBridgeRestore.AlphaId, a); holoMpb.SetFloat(OzBridgeRestore.HitId, flash * 0.6f);
            holoMpb.SetFloat(OzBridgeRestore.GainId, 1f); holoMpb.SetFloat(OzBridgeRestore.ClockId, now);
            holoMpb.SetVector(OzBridgeRestore.CutId, new Vector4(-1e4f, 1e4f, -1e4f, 1e4f));
            holoMpb.SetVector(OzBridgeRestore.AxisId, new Vector4(ax.x, 0f, ax.z, half)); holoMpb.SetVector(OzBridgeRestore.AxisBId, new Vector4(axB.x, 0f, axB.z, 0f));
            holoMpb.SetVector(OzBridgeRestore.CentreId, b.center);
            for (int i = 0; i < h.mfs.Count; i++)
            {
                var mf = h.mfs[i]; var r = h.rs[i];
                if (!mf || !r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var mesh = mf.sharedMesh; if (!mesh) continue;
                var m = mf.transform.localToWorldMatrix; int layer = mf.gameObject.layer;
                for (int s = 0; s < mesh.subMeshCount; s++) { Graphics.DrawMesh(mesh, m, holo, layer, null, s, holoMpb, ShadowCastingMode.Off, false); WashDraws++; }
            }
        }

        void StepMotes(float now, float dt)
        {
            var fx = OpenZFxPlayer.I; bool reduced = OzMotion.Reduced;
            for (int i = 0; i < motes.Count; i++)
            {
                var m = motes[i]; if (!m.busy) continue;
                float k = (now - m.t0) / Mathf.Max(0.05f, m.len);
                if (k >= 1f)
                {
                    m.busy = false; m.r.enabled = false; MotesLanded++;
                    if (fx && fx.ChannelRoom("wv2_glow")) fx.EmitChannel("wv2_glow", m.to, Vector3.zero, 0.25f, m.size * (WashRim ? 1.1f : 1.2f), Glow, WashRim ? 0.75f : 0.6f);
                    if (holos.TryGetValue(m.st, out var h) && now >= h.nextTink && h.active)
                    {
                        h.nextTink = now + Random.Range(0.28f, 0.5f); Tinks++;
                        var au = CombatAudio.I; if (au) au.PlayPitched("bay_holo_tink", m.to, TinkVol, 0f, h.veh, Random.Range(1.15f, 1.4f), TinkClips);
                    }
                    continue;
                }
                float e = 1f - (1f - k) * (1f - k);                                                       // leaves quick, sinks in softly
                var mid = (m.from + m.to) * 0.5f + Vector3.up * m.arc;
                var pos = (1f - e) * (1f - e) * m.from + 2f * (1f - e) * e * mid + e * e * m.to;
                m.rot = Quaternion.Euler(m.spin * dt) * m.rot;
                float grow = Mathf.Clamp01(k / 0.25f), sink = k > 0.8f ? Mathf.Lerp(1f, 0.35f, (k - 0.8f) / 0.2f) : 1f;
                m.t.SetPositionAndRotation(pos, m.rot); m.t.localScale = Vector3.one * m.size * Mathf.Lerp(0.45f, 1f, grow) * sink;
                float a = Mathf.Clamp01(k / 0.12f);
                if (!reduced && Random.value < 0.08f) a *= Random.Range(0.35f, 0.7f);                    // the hologram's glitch flicker
                holoMpb.Clear();
                holoMpb.SetFloat(OzBridgeRestore.ClockId, now); holoMpb.SetVector(OzBridgeRestore.CentreId, pos);
                holoMpb.SetVector(OzBridgeRestore.AxisId, new Vector4(1f, 0f, 0f, 0.5f)); holoMpb.SetVector(OzBridgeRestore.AxisBId, new Vector4(0f, 0f, 1f, 0f));
                if (m.holo)
                {   // a hologram voxel: neon edges on its own faces (the cut planes at the cube's sides)
                    holoMpb.SetFloat(OzBridgeRestore.AlphaId, (WashRim ? 1f : 0.9f) * a); holoMpb.SetFloat(OzBridgeRestore.HitId, (WashRim ? 0.5f : 0.3f) + 0.25f * (0.5f + 0.5f * Mathf.Sin(now * 23f + m.flick)));
                    holoMpb.SetVector(OzBridgeRestore.CutId, new Vector4(-0.5f, 0.5f, -0.5f, 0.5f)); holoMpb.SetFloat(OzBridgeRestore.GainId, 1f);
                    if (WashRim) holoMpb.SetFloat(PaleMixId, MotePale);
                }
                else
                {   // a hot energy ember
                    holoMpb.SetFloat(OzBridgeRestore.AlphaId, 1f); holoMpb.SetFloat(OzBridgeRestore.HitId, 0.7f * (0.88f + 0.12f * Mathf.Sin(now * 31f + m.flick)));
                    holoMpb.SetVector(OzBridgeRestore.CutId, new Vector4(-1e4f, 1e4f, -1e4f, 1e4f)); holoMpb.SetFloat(OzBridgeRestore.GainId, a);
                    holoMpb.SetVector(OzBridgeRestore.FrontId, new Vector4(1.04f, 0.1f, 1f, 0f));
                }
                m.r.SetPropertyBlock(holoMpb);
                if (fx && (m.glowT -= dt) <= 0f)
                {
                    m.glowT = WashRim ? 0.05f : 0.06f;
                    if (Random.value < (WashRim ? 0.65f : 0.4f) && fx.ChannelRoom("wv2_glow")) fx.EmitChannel("wv2_glow", pos, Vector3.zero, 0.22f, m.size * 0.9f, Glow, 0.4f);
                }
            }
        }
    }
}

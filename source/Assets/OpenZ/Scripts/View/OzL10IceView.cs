using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                    
                                                                                                                        
                                                                                                                                                
                                                                                                                                                
                                                                                                 
                                                                                                                                                 
                                                                                                                                                
                                                                                                                                           
                                          
                                                                                                                                             
                                                           
                                                                                                                                                  
                                                           
                                                                                                                                               
                                         
                                                                                                                                                   
                                                                                                                                                     
                  
    [DefaultExecutionOrder(900)]
    public sealed partial class OzL10IceView : MonoBehaviour
    {
        public static bool On = true;
        public static OzL10IceView I { get; private set; }
        public static int Sinks, Breaks, Refreezes, StageSounds, LampClicks;
        public static float IceTop => I ? I.iceY : -0.2f;   // 1.6 kit l10_owner28: the ice top (OzL10IceBlast)
        const string Res = "OpenZ/FX/Winter/Ice/";

        sealed partial class SlabView
        {
            public ZWorld.IceSlab s;
            public int stage, set, turns; public bool broken; public float growth, growthTo, wet, wetTo, refade;
            public Vector3 centre; public float sizeX, sizeZ;
            public GameObject pieces; public readonly List<(Transform t, Vector3 p0, Quaternion r0, Vector3 tilt, float tiltDeg, float drop, float bobA, float bobT, Vector3 drift, float spin, float ph)> parts = new List<(Transform, Vector3, Quaternion, Vector3, float, float, float, float, Vector3, float, float)>();
            public float brokeAt; public Vector3 sinkAt; public bool hull; public float lastClink;
            public Vector2 hc; public readonly Vector2[] poly = new Vector2[PolyN]; public bool polyOk;   // round 3: the hole (crack-star polygon)
        }

                                                                                                                                              
        // its pieces are floes cut from that polygon, drawn by the game's ice shading (OzL10IceFloe.shader: see-through, sky sheen, blue-green
        // thickness rim, faded under the water line), tilted at most 35 degrees; small floes in the seams; a bigger splash. Switch Round3
        // (false = the round 2 slab set and square hole).
        public static bool Round3 = true;
        public const int PolyN = 9;
        public const float MaxTiltDeg = 35f;
        Material matFloe;

        /// <summary>For OzL10IceWalk: true = slab si's water is open at p (inside its hole while open water or slush, the first 100 s);
        /// exact false = the whole slab counts. No view or no polygon: the whole broken slab is open.</summary>
        public static bool Open(int si, Vector3 p, bool exact)
        {
            if (!I || si < 0 || si >= I.slabs.Count) return true;
            var v = I.slabs[si];
            if (!v.broken) return true;
            float tr = (ZWorld.IceRefreezeTicks - v.s.RefreezeTicks) * 0.01f;
            if (tr >= (I.fx ? FxClosedAt : 100f)) return false;                               // thin new ice: it holds a robot (kit l10_ford_fx: when the hole has closed)
            if (!exact || !Round3 || !v.polyOk) return true;
            return InPoly(v, new Vector2(p.x, p.z));
        }

        static bool InPoly(SlabView v, Vector2 q)
        {
            for (int j = 0; j < PolyN; j++)
            {
                Vector2 a = v.poly[j], b = v.poly[(j + 1) % PolyN];
                if (Side(v.hc, a, q) >= 0f && Side(a, b, q) >= 0f && Side(b, v.hc, q) >= 0f) return true;
            }
            return false;
        }
        static float Side(Vector2 a, Vector2 b, Vector2 q) => (b.x - a.x) * (q.y - a.y) - (b.y - a.y) * (q.x - a.x);

        sealed class Sinker { public Transform t; public UnitView v; public Vector3 p0; public Quaternion r0; public Vector3 fwd; public float t0, depth; }

        sealed class Lamp { public Renderer r; public List<int> slabs = new List<int>(); public int col = -1; public Vector3 pos; }

        ZGame game; ZWorld w;
        readonly List<SlabView> slabs = new List<SlabView>();
        readonly List<Sinker> sinkers = new List<Sinker>();
        readonly List<Lamp> lamps = new List<Lamp>();
        Texture2D tiles, idx; Texture2D table; Color32[] px; bool dirty = true; float iceY = -0.2f; Color[] tableCols; Material iceSrc;
        Material matTop, matSide, matBottom, matPole, matLampG, matLampA, matLampR, matLampOff;
        bool groanOn;

        void Start()
        {
            game = ZGame.I; w = game ? game.World : null;
            if (!On || w == null || !w.IceLive) { Debug.Log("[OpenZ] L10 ice view: off (rule DV213 " + (ZWorld.IceDeviation ? "on" : "off") + ")"); Destroy(this); return; }
            I = this;
            FindIceY();
            int W = w.Map.width, H = w.Map.height;
            tiles = new Texture2D(W, H, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "OzL10IceTiles" };
            idx = new Texture2D(W, H, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "OzL10IceSlabIdx" };
            fx = FordFx; int rows = fx ? 16 : 8;   // kit l10_ford_fx: rows 7-9 carry the running cracks and the refreeze front
            table = new Texture2D(64, rows, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "OzL10IceSlabT" };   // row 0 slab table; rows 1-6 (round 3, 8 rows) the hole polygon
            px = new Color32[W * H];
            var ip = new Color32[W * H]; var tp = new Color[64 * rows]; tableCols = tp;
            foreach (var s in w.IceSlabs)
            {
                var v = new SlabView { s = s, set = s.Id % 3, turns = (s.Id / 3) % 4 };
                var a = ZGame.PxToWorld(s.TX0 * 16, s.TY0 * 16); var b = ZGame.PxToWorld((s.TX1 + 1) * 16, (s.TY1 + 1) * 16);
                v.centre = new Vector3((a.x + b.x) * 0.5f, iceY, (a.z + b.z) * 0.5f); v.sizeX = Mathf.Abs(b.x - a.x); v.sizeZ = Mathf.Abs(b.z - a.z);
                foreach (int t in s.Tiles) ip[t] = new Color32((byte)(s.Index + 1), 0, 0, 255);
                if (s.Index < 64) tp[s.Index] = new Color(v.centre.x, v.centre.z, Mathf.Max(v.sizeX, v.sizeZ, 6f), v.set * 4 + v.turns);
                slabs.Add(v);
            }
            idx.SetPixels32(ip); idx.Apply(false, false);
            table.SetPixels(tp); table.Apply(false, false);
            Shader.SetGlobalTexture("_OzL10IceTiles", tiles); Shader.SetGlobalTexture("_OzL10IceSlabIdx", idx); Shader.SetGlobalTexture("_OzL10IceSlabT", table);
            stampHold = StampHold;
            int stamps = BindStamps();                                                                                         
            Shader.SetGlobalVector("_OzFordGrid",new Vector4(W,H,0,0));
            Shader.SetGlobalFloat("_OzL10IceSlabsOn", 1f);
            fxNoPlate = fx && FxNoPlate;                                                                                              
            Shader.SetGlobalVector("_OzL10FordFx", fx ? new Vector4(1f, FordBedShare, fxNoPlate ? 1f : 0f, 0f) : Vector4.zero);   // kit l10_ford_fx: the one switch, read by OzL10Ice.hlsl
            LookFields();
            if(game.level=="L09") OzL10IceSticks.TryAttach();
            MakeMaterials(); MakeLamps();
            if (fx) MakeFxLamps();   // kit l10_ford_fx: lamp bulbs that need no shader keyword (the exe keeps their light)
            Debug.Log($"[OpenZ] L10 ice view: {slabs.Count} slabs, {lamps.Count} marker lamps, {stamps} crack stamps{(stampHold ? " (held)" : "")}, ice at y {iceY:F2}");
        }

                                                                                                                                           
                                                                                                                                      
                                                                                                                                             
                                                                                                                                      
                                                                                                                                          
                                                                                                                                         
                                                                                                                                        
                                                                                                                                         
                                                                                                                           
        public static bool StampHold = true;
        public static int StampRebinds;
        static readonly Texture2D[] stampTex = new Texture2D[3];
        static readonly string[] stampProp = { "_OzL10IceStampA", "_OzL10IceStampB", "_OzL10IceStampC" };
        static readonly string[] stampSet = { "A", "B", "C" };
        bool stampHold; float stampCheckAt;
        int BindStamps()
        {
            int n = 0;
            for (int i = 0; i < 3; i++)
            {
                var tex = Resources.Load<Texture2D>(Res + "T_IceCrack_Set" + stampSet[i] + "_Stage3");
                stampTex[i] = stampHold ? tex : null;
                if (tex) { Shader.SetGlobalTexture(stampProp[i], tex); n++; }
            }
            Shader.SetGlobalFloat("_OzL10IceStampsOk", !stampHold || n == 3 ? 1f : 0f);
            return n;
        }
        void StampStep()
        {
            if (!stampHold || Time.unscaledTime < stampCheckAt) return;
            stampCheckAt = Time.unscaledTime + 1f;
            if (stampTex[0] && stampTex[1] && stampTex[2]) return;
            StampRebinds++; int n = BindStamps();
            Debug.LogWarning($"[OpenZ] L10 ice view: a crack stamp was unloaded; loaded and bound again ({n} of 3, time {StampRebinds})");
        }

        void OnDestroy()
        {
            if (I == this) { I = null; Shader.SetGlobalFloat("_OzL10IceSlabsOn", 0f); Shader.SetGlobalVector("_OzL10FordFx", Vector4.zero); Shader.SetGlobalFloat("_OzL10IceStampsOk", 0f); for (int i = 0; i < 3; i++) stampTex[i] = null; }
            foreach (var v in slabs) { if (v.floeMat) Destroy(v.floeMat); if (v.wellMat) Destroy(v.wellMat); }   // FIX3: + the hole's well
            SinkClearOff();
            if(jimSurface)Destroy(jimSurface);
            if(jimMask)Destroy(jimMask);
            if(jimMesh)Destroy(jimMesh);   // 1.6 kit l10_sink_clear (N37): no sinking place left over for the next level (OzL10IceView.SinkClear.cs)
            if (groanOn && AudioDirector.I) AudioDirector.I.StopLoop("l10ice:groan", 0.3f);
        }

        void FindIceY()
        {
            if(game.level=="L09"){BuildIceRun();return;}
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.sharedMaterial && r.sharedMaterial.name.StartsWith("M_L10_IceWater")) { iceY = r.bounds.max.y; iceSrc = r.sharedMaterial; return; }
        }

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");
        static Material Mat(string name, Color c, float smooth, Color emit = default)
        {
            var m = new Material(Lit) { name = name };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
            if (emit.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            return m;
        }

        void MakeMaterials()
        {
            matTop = Mat("L10IceSlabTop", new Color(0.91f, 0.945f, 0.96f), 0.55f);
            matSide = Mat("L10IceSlabSide", new Color(0.44f, 0.82f, 0.86f), 0.85f);
            matBottom = Mat("L10IceSlabBottom", new Color(0.24f, 0.56f, 0.63f), 0.6f);
            matPole = Mat("L10IcePole", new Color(0.16f, 0.17f, 0.18f), 0.3f);
            matLampG = Mat("L10IceLampG", new Color(0.2f, 0.9f, 0.35f), 0.8f, new Color(0.2f, 1.6f, 0.4f));
            matLampA = Mat("L10IceLampA", new Color(1f, 0.65f, 0.1f), 0.8f, new Color(1.8f, 0.9f, 0.1f));
            matLampR = Mat("L10IceLampR", new Color(1f, 0.15f, 0.1f), 0.8f, new Color(2.0f, 0.2f, 0.1f));
            matLampOff = Mat("L10IceLampOff", new Color(0.25f, 0.08f, 0.07f), 0.8f);
            // round 3: the floes' material: the game's ice shading (OzL10Ice.hlsl) with the level ice's own pictures
            var fs = Resources.Load<Shader>(Res + "OzL10IceFloe"); if (!fs) fs = Shader.Find("OpenZ/L10IceFloe");
            if (fs)
            {
                matFloe = new Material(fs) { name = "L10IceFloe" };
                if (iceSrc) foreach (var n in new[] { "_L10IceMask", "_L10IceNormal", "_L10IceWide", "_L10IceFine", "_L10IceClarity", "_L10IceFrost" })
                        if (iceSrc.HasProperty(n) && matFloe.HasProperty(n)) matFloe.SetTexture(n, iceSrc.GetTexture(n));
                matFloe.SetFloat("_IceY", iceY);
            }
            else Debug.LogWarning("[OpenZ] L10 ice view: floe shader missing, round 2 slab look");
        }

        // ------------------------------------------------------------------ marker poles: one at each end of every crossing (slabs that touch = one crossing)
        void MakeLamps()
        {
            int W = w.Map.width, n = slabs.Count; var grp = new int[n]; for (int i = 0; i < n; i++) grp[i] = i;
            int Find(int a) { while (grp[a] != a) a = grp[a] = grp[grp[a]]; return a; }
            for (int i = 0; i < n; i++)
                foreach (int t in slabs[i].s.Tiles)
                    for (int d = 0; d < 4; d++)
                    {
                        int tx = t % W + (d == 0 ? 1 : d == 1 ? -1 : 0), ty = t / W + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        int o = w.IceSlabIndex(tx, ty); if (o >= 0 && o != i) grp[Find(o)] = Find(i);
                    }
            var root = new GameObject("L10IceMarkers").transform; root.SetParent(transform, false);
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++) { int g = Find(i); if (!groups.TryGetValue(g, out var l)) groups[g] = l = new List<int>(); l.Add(i); }
            if (StickFewOn) { StickMakeFew(root, groups); return; }                                                                                                                              
            foreach (var l in groups.Values)
            {
                var tilesOf = new List<int>(); foreach (int i in l) tilesOf.AddRange(slabs[i].s.Tiles);
                // the two ends: the tiles farthest apart, then the nearest land tile beyond each
                int a = tilesOf[0], b = tilesOf[0]; float best = -1;
                foreach (int p in tilesOf) foreach (int q in tilesOf) { float dx = p % W - q % W, dy = p / W - q / W, dd = dx * dx + dy * dy; if (dd > best) { best = dd; a = p; b = q; } }
                foreach (var (e, other) in new[] { (a, b), (b, a) })
                {
                    Vector2 dir = new Vector2(e % W - other % W, e / W - other / W); if (dir.sqrMagnitude < 0.01f) dir = Vector2.up; dir.Normalize();
                    Vector2 side = new Vector2(-dir.y, dir.x);
                    Vector2 land = new Vector2(e % W + 0.5f, e / W + 0.5f);
                    for (int k = 1; k <= 4; k++) { var c = new Vector2(e % W + 0.5f, e / W + 0.5f) + dir * k; if (w.Map.ClassAt((int)c.x, (int)c.y) != ZClass.Water) { land = c; break; } }
                    land += side * 1.6f;   // beside the lane, never on it
                    var pos = ZGame.PxToWorld(land.x * 16, land.y * 16);
                    pos.y = GroundY(pos);
                    var lamp = new Lamp { pos = pos }; lamp.slabs.AddRange(l);
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(pole.GetComponent<Collider>());
                    pole.name = "L10IcePole"; pole.transform.SetParent(root, false); pole.transform.position = pos + Vector3.up * 1.1f; pole.transform.localScale = new Vector3(0.09f, 1.1f, 0.09f);
                    pole.GetComponent<Renderer>().sharedMaterial = matPole;
                    var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(band.GetComponent<Collider>());
                    band.transform.SetParent(pole.transform, false); band.transform.localPosition = new Vector3(0, 0.55f, 0); band.transform.localScale = new Vector3(1.2f, 0.06f, 1.2f);
                    band.GetComponent<Renderer>().sharedMaterial = matLampR;   // a red reflector band, lit only by its lamp colour at night (emission)
                    var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(bulb.GetComponent<Collider>());
                    bulb.name = "L10IceLamp"; bulb.transform.SetParent(root, false); bulb.transform.position = pos + Vector3.up * 2.32f; bulb.transform.localScale = Vector3.one * 0.26f;
                    lamp.r = bulb.GetComponent<Renderer>(); lamp.r.sharedMaterial = matLampG; lamp.col = 0;
                    lamps.Add(lamp);
                }
            }
        }

        float GroundY(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out var hit, 120f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return iceY + 0.2f;
        }

        // ------------------------------------------------------------------ the frame
        void Update()
        {
            if (w == null || game == null || game.World != w) { Destroy(gameObject); return; }
            StampStep();                                                   
            if (fx) { UpdateFx(); return; }   // kit l10_ford_fx (OzL10IceView.FordFx.cs); below: the frame as before the kit
            float dt = Time.deltaTime; bool anyCritical = false; Vector3 critAt = Vector3.zero;
            foreach (var v in slabs)
            {
                var s = v.s;
                if (s.Broken && !v.broken) BreakNow(v);
                else if (!s.Broken && v.broken) RefreezeNow(v);
                if (!s.Broken && s.Stage != v.stage)
                {
                    bool worse = s.Stage > v.stage; v.stage = s.Stage;
                    v.growthTo = v.stage == 0 ? 0f : v.stage == 1 ? 0.3f : v.stage == 2 ? 0.6f : 1f; v.wetTo = v.stage >= 3 ? 1f : 0f;
                    if (worse) StageSound(v);
                }
                if (!s.Broken && v.stage >= 3) { anyCritical = true; critAt = v.centre; }
                float g0 = v.growth, w0 = v.wet;
                v.growth = Mathf.MoveTowards(v.growth, v.growthTo, dt * (v.growthTo > v.growth ? 2.5f : 0.15f));   // cracks grow in 0.4 s, heal slowly
                v.wet = Mathf.MoveTowards(v.wet, v.wetTo, dt * 1.5f);
                if (g0 != v.growth || w0 != v.wet) dirty = true;
                if (v.broken) BrokenStep(v);
            }
            Groan(anyCritical, critAt);
            LampStep();
            if (dirty) Upload();
        }

        void LateUpdate() { if (w == null) return; if (fx) SinkStepFx(); else SinkStep(); SinkClearStep(); }   // after the unit views (order 900): the sinking hull is placed last

        void Upload()
        {
            dirty = false; int W = w.Map.width;
            for (int i = 0; i < px.Length; i++) px[i] = default;
            foreach (var v in slabs)
            {
                float t = v.broken ? (ZWorld.IceRefreezeTicks - v.s.RefreezeTicks) * 0.01f : 0f;
                float hole = 0f, thin = 0f;
                if (v.broken) { if (t < 60f) hole = 1f; else if (t < 100f) thin = Mathf.Lerp(0.16f, 0.21f, (t - 60f) / 40f); else thin = Mathf.Lerp(0.3f, 0.45f, (t - 100f) / 20f); }
                float bk = !v.broken ? v.growth : !Round3 ? 0f : hole > 0f ? 1f : Mathf.Clamp01(1f - (t - 60f) / 50f);   // round 3: the crack star stays round the hole, fading as it freezes
                var c = new Color32((byte)(hole * 255), (byte)(thin * 255), (byte)(bk * 255), (byte)(v.broken ? 0 : v.wet * 255));
                foreach (int tile in v.s.Tiles) px[tile] = c;
            }
            tiles.SetPixels32(px); tiles.Apply(false, false);
        }

        // ------------------------------------------------------------------ sounds of the stages
        void StageSound(SlabView v)
        {
            var ad = AudioDirector.I; if (!ad) return; StageSounds++;
            string id = v.stage == 1 ? "l10_ice_creak" : v.stage == 2 ? "l10_ice_crack" : v.stage == 3 ? "l10_ice_crack" : null;
            if (id != null && AudioDirector.Has(id)) ad.Play(id, v.centre, -1, v.stage == 3 ? 1.0f : 0.85f, v.stage == 3 ? 0.85f : 1f);
            if (v.stage >= 2) OzWaterSplash.Drops(v.centre + Vector3.up * 0.05f, 0.25f, v.stage == 2 ? 6 : 10, new Color(0.9f, 0.95f, 0.98f));   // ice chips jump
        }

        void Groan(bool on, Vector3 at)
        {
            var ad = AudioDirector.I; if (!ad || !AudioDirector.Has("l10_ice_groan")) return;
            if (on && !groanOn) { ad.StartLoop("l10ice:groan", "l10_ice_groan", at, null, 1f, 1f); groanOn = true; }
            else if (on) ad.SetLoop("l10ice:groan", 1f, 1f, at);
            else if (groanOn) { ad.StopLoop("l10ice:groan", 0.8f); groanOn = false; }
        }

        // ------------------------------------------------------------------ the break
        void BreakNow(SlabView v)
        {
            v.broken = true; v.brokeAt = Time.time; v.stage = 4; v.growth = v.growthTo = 0f; v.wet = v.wetTo = 0f; dirty = true; Breaks++;
            v.hull = false; v.sinkAt = v.centre;
            foreach (var o in w.Objects)
                if (o.IceSunk && o.Kind == ZKind.Vehicle && w.IceTouches(o, v.s)) { v.hull = true; v.sinkAt = game.CenterWorld(o); break; }
            if (Round3 && matFloe) { MakePoly(v); MakeFloes(v); } else { v.polyOk = false; UploadPoly(v); SpawnPieces(v); }
            var ad = AudioDirector.I;
            if (ad)
            {
                if (AudioDirector.Has("l10_ice_bang")) ad.Play("l10_ice_bang", v.centre, -1, 1f, 1f);
                if (AudioDirector.Has("l10_ice_splash")) ad.Play("l10_ice_splash", v.sinkAt, -1, v.hull ? 1f : 0.6f, 1f);
                if (AudioDirector.Has("l10_ice_bubbles")) ad.Play("l10_ice_bubbles", v.centre, -1, 0.8f, 1f);
            }
            var water = new Color(0.8f, 0.88f, 0.92f);   // white water: the splash over dark arctic water
            if (Round3 && v.polyOk)
            {   // round 3: a bigger splash: the column, a second burst, and spray thrown up all round the broken edge
                var at = new Vector3(v.hc.x, iceY + 0.1f, v.hc.y);
                OzWaterSplash.Jet(at, v.hull ? 0.95f : 0.5f, 0.05f, water);
                OzWaterSplash.Jet(at + Vector3.right * 0.4f, v.hull ? 0.45f : 0.25f, 0.35f, water);
                for (int j = 0; j < PolyN; j++)
                {
                    var e = Vector2.Lerp(v.hc, v.poly[j], 0.85f);
                    OzWaterSplash.Drops(new Vector3(e.x, iceY + 0.05f, e.y), v.hull ? 1.0f : 0.6f, 12, water);
                }
            }
            else
            {
                OzWaterSplash.Jet(v.sinkAt + Vector3.up * 0.1f, v.hull ? 0.7f : 0.3f, 0.1f, water);
                OzWaterSplash.Drops(v.centre, 1.1f, 30, water);
            }
        }

        // ------------------------------------------------------------------ round 3: the hole polygon and its floes
        uint ph;
        float PRnd() { ph ^= ph << 13; ph ^= ph >> 17; ph ^= ph << 5; return (ph & 0xFFFFFF) / 16777216f; }

        bool OnSlab(SlabView v, Vector2 q) => w.IceSlabIndex(Mathf.FloorToInt(q.x * 0.5f), Mathf.FloorToInt(-q.y * 0.5f)) == v.s.Index;

        /// <summary>The hole: PolyN vertices round the load (the sinking hull, else the slab centre), star-shaped, each 60-92 % of the way
        /// to the slab's inscribed ellipse (kept 0.3 m inside it and on the slab's own tiles), at jittered angles: an irregular crack-star outline.</summary>
        void MakePoly(SlabView v)
        {
            ph = (uint)(v.s.Id * 2654435761u) ^ (uint)((v.s.Breaks + 1) * 40503u) ^ 0x9E3779B9u; if (ph == 0) ph = 1;
            bool big = fx && FxHoleFill > 0f;                                                                                                 
            float hx = v.sizeX * 0.5f, hz = v.sizeZ * 0.5f, keep = big ? 0.9f : 1.2f;
            var c = new Vector2(v.sinkAt.x, v.sinkAt.z);
            c.x = hx > keep ? Mathf.Clamp(c.x, v.centre.x - hx + keep, v.centre.x + hx - keep) : v.centre.x;
            c.y = hz > keep ? Mathf.Clamp(c.y, v.centre.z - hz + keep, v.centre.z + hz - keep) : v.centre.z;
            v.hc = c;
            float a0 = PRnd() * 6.2831853f, step = 6.2831853f / PolyN;
            for (int j = 0; j < PolyN; j++)
            {
                float a = a0 + (j + (PRnd() - 0.5f) * 0.55f) * step; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float tx = d.x > 1e-4f ? (v.centre.x + hx - c.x) / d.x : d.x < -1e-4f ? (v.centre.x - hx - c.x) / d.x : 1e9f;
                float tz = d.y > 1e-4f ? (v.centre.z + hz - c.y) / d.y : d.y < -1e-4f ? (v.centre.z - hz - c.y) / d.y : 1e9f;
                float lim = Mathf.Max(0.5f, Mathf.Min(tx, tz) - (big ? 0.2f : 0.3f));
                float ex = Mathf.Max(0.6f, hx - 0.3f), ez = Mathf.Max(0.6f, hz - 0.3f);   // touch-up: inside the slab's ellipse, so the star never fills the box corners
                if (!big) lim = Mathf.Min(lim, 1f / Mathf.Sqrt(d.x * d.x / (ex * ex) + d.y * d.y / (ez * ez)));
                float r = big ? lim * Mathf.Lerp(FxHoleFill - 0.16f, FxHoleFill, PRnd()) : lim * (0.6f + 0.32f * PRnd());
                if (big && fxNoPlate)
                {                                                                                                                            
                    // young ice that closes it read as a tile-edged plate). Now: the slab's ellipse 12 % oversized, cut by the box, each point
                    // 78-100 % of that: the corners are cut round, no two points share a tile line, and a hull still goes down into it.
                    float exo = Mathf.Max(0.6f, hx * 1.12f), ezo = Mathf.Max(0.6f, hz * 1.12f);
                    float rE = 1f / Mathf.Sqrt(d.x * d.x / (exo * exo) + d.y * d.y / (ezo * ezo));
                    r = Mathf.Min(lim, rE) * Mathf.Clamp01(FxHoleFill / 0.96f) * (0.78f + 0.22f * (r / Mathf.Max(lim, 1e-3f) - (FxHoleFill - 0.16f)) / 0.16f);
                }
                while (r > 0.6f && !OnSlab(v, c + d * r)) r -= 0.15f;                            // never over a tile of another slab or the shore
                v.poly[j] = c + d * r;
            }
            v.polyOk = true; UploadPoly(v);
        }

        void UploadPoly(SlabView v)
        {
            int i = v.s.Index; if (i >= 64 || tableCols == null) return;
            tableCols[64 + i] = new Color(v.hc.x, v.hc.y, v.polyOk ? 1f : 0f, 0f);
            for (int j = 0; j < 10; j++)
            {
                var q = j < PolyN ? v.poly[j] : v.poly[0];
                int row = 2 + j / 2, col = 64 * row + i; var cc = tableCols[col];
                if (j % 2 == 0) { cc.r = q.x; cc.g = q.y; } else { cc.b = q.x; cc.a = q.y; }
                tableCols[col] = cc;
            }
            table.SetPixels(tableCols); table.Apply(false, false);
        }

        /// <summary>The broken ice: three inner floes round the hull (the split line 38-55 % out, jagged), one outer floe per polygon edge, all
        /// shrunk 20 % for the gaps of open water; small floes in the seams and at the star's points. Each a prism 0.4 m (small 0.18 m) thick.</summary>
        void MakeFloes(SlabView v)
        {
            KillPieces(v);
            var go = new GameObject("L10IceFloes_" + v.s.Id); go.transform.SetParent(transform, false); go.transform.position = Vector3.zero;
            v.pieces = go; v.parts.Clear();
            var c = v.hc; var split = new Vector2[PolyN];
            for (int j = 0; j < PolyN; j++) split[j] = Vector2.Lerp(c, v.poly[j], 0.38f + 0.17f * PRnd());
            float top = iceY + (fx ? FxFloeRise : 0.06f);                                                                                                                                           
            var pts = new List<Vector2>();
            // outer floes: the polygon edge outside, the jagged split line inside
            for (int j = 0; j < PolyN; j++)
            {
                int k = (j + 1) % PolyN; pts.Clear();
                var mid = Vector2.Lerp(split[j], split[k], 0.4f + 0.2f * PRnd()); mid = Vector2.Lerp(c, mid, 0.9f + 0.2f * PRnd());
                pts.Add(v.poly[j]); pts.Add(v.poly[k]); pts.Add(split[k]); pts.Add(mid); pts.Add(split[j]);
                AddFloe(v, pts, top, fx ? FxFloeThick : 0.4f, false);
            }
            // inner floes: three, each over three sectors, round a little open centre where the hull goes down
            var inner = Vector2.Lerp(c, (v.poly[0] + v.poly[3] + v.poly[6]) / 3f, 0.3f);
            for (int g = 0; g < 3; g++)
            {
                pts.Clear(); pts.Add(Vector2.Lerp(inner, c, 0.5f + 0.3f * PRnd()));
                for (int s = 0; s <= 3; s++) pts.Add(split[(g * 3 + s) % PolyN]);
                AddFloe(v, pts, top, fx ? FxFloeThick : 0.4f, true);
            }
            // small floes in the seams (between outer floes, between outer and inner) and at the star's points
            for (int j = 0; j < PolyN; j++)
            {
                SmallFloe(v, Vector2.Lerp(v.poly[j], split[j], 0.35f + 0.3f * PRnd()), top, 0.16f + 0.14f * PRnd());
                if (PRnd() < 0.6f) SmallFloe(v, Vector2.Lerp(split[j], split[(j + 1) % PolyN], 0.5f), top, 0.12f + 0.12f * PRnd());
                if (PRnd() < 0.5f) SmallFloe(v, Vector2.Lerp(c, v.poly[j], 0.93f), top, 0.10f + 0.08f * PRnd());
            }
        }

        void SmallFloe(SlabView v, Vector2 at, float top, float r)
        {
            var pts = new List<Vector2>(); int n = 5 + (int)(PRnd() * 2f); float a0 = PRnd() * 6.283f;
            for (int i = 0; i < n; i++) { float a = a0 + (i + (PRnd() - 0.5f) * 0.5f) * 6.283f / n; pts.Add(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * (0.7f + 0.5f * PRnd())); }
            AddFloe(v, pts, top - 0.03f, fx ? FxChipThick : 0.18f, false, true);
        }

        void AddFloe(SlabView v, List<Vector2> poly, float top, float thick, bool innerPiece, bool small = false)
        {
            var cen = Vector2.zero; foreach (var q in poly) cen += q; cen /= poly.Count;
            float shrink = small ? 1f : fx ? FxFloeShrink : 0.8f;                                                                                 
            var loc = new Vector2[poly.Count]; for (int i = 0; i < poly.Count; i++) loc[i] = (poly[i] - cen) * shrink;
            var mesh = Prism(loc, thick);
            var t = new GameObject(small ? "Chip" : innerPiece ? "FloeInner" : "Floe").transform;
            t.SetParent(v.pieces.transform, false); t.position = new Vector3(cen.x, top, cen.y);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = t.gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterial = fx && v.floeMat ? v.floeMat : matFloe;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
            var away3 = new Vector3(cen.x - v.hc.x, 0f, cen.y - v.hc.y); if (away3.sqrMagnitude < 1e-4f) away3 = Vector3.right; away3.Normalize();
            var axis = Vector3.Cross(Vector3.up, away3).normalized;                               // the inner edge dips into the hole
            float deg = small ? 3f + 8f * PRnd() : innerPiece ? (v.hull ? 27f + 8f * PRnd() : 16f + 10f * PRnd()) : 5f + 11f * PRnd();
            deg = Mathf.Min(deg, MaxTiltDeg);
            float drop = small ? 0.04f + 0.05f * PRnd() : innerPiece ? (v.hull ? 0.35f + 0.2f * PRnd() : 0.12f + 0.08f * PRnd()) : 0.03f + 0.06f * PRnd();
            if (fx) drop *= innerPiece ? 0.3f : 0.4f;                                            
            var drift = small ? new Vector3(PRnd() - 0.5f, 0f, PRnd() - 0.5f) * 0.4f : away3 * (innerPiece ? 0.25f + 0.2f * PRnd() : 0.02f + 0.04f * PRnd());
            v.parts.Add((t, t.localPosition, t.localRotation, -axis, deg, drop, (small ? 0.05f : 0.035f) * (0.7f + 0.6f * PRnd()), 1.6f + 0.8f * PRnd(), drift, (PRnd() - 0.5f) * (small ? 40f : 12f), PRnd() * 6.28f));
        }

        /// <summary>A flat-shaded prism: top at y 0 (uv.x 1), bottom at -thick, broken faces between (uv.x 0, uv.y 0 bottom .. 1 top).</summary>
        static Mesh Prism(Vector2[] p, float thick)
        {
            int n = p.Length; var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var tri = new List<int>();
            // top and bottom fans round the middle
            vs.Add(Vector3.zero); ns.Add(Vector3.up); us.Add(new Vector2(1f, 1f));
            for (int i = 0; i < n; i++) { vs.Add(new Vector3(p[i].x, 0f, p[i].y)); ns.Add(Vector3.up); us.Add(new Vector2(1f, 1f)); }
            bool ccw = 0f < Area(p);
            for (int i = 0; i < n; i++) { int a = 1 + i, b = 1 + (i + 1) % n; if (ccw) { tri.Add(0); tri.Add(b); tri.Add(a); } else { tri.Add(0); tri.Add(a); tri.Add(b); } }
            int bo = vs.Count; vs.Add(new Vector3(0f, -thick, 0f)); ns.Add(Vector3.down); us.Add(new Vector2(0f, 0f));
            for (int i = 0; i < n; i++) { vs.Add(new Vector3(p[i].x, -thick, p[i].y)); ns.Add(Vector3.down); us.Add(new Vector2(0f, 0f)); }
            for (int i = 0; i < n; i++) { int a = bo + 1 + i, b = bo + 1 + (i + 1) % n; if (ccw) { tri.Add(bo); tri.Add(a); tri.Add(b); } else { tri.Add(bo); tri.Add(b); tri.Add(a); } }
            for (int i = 0; i < n; i++)
            {
                var a = p[i]; var b = p[(i + 1) % n]; var e = b - a; var nn = ccw ? new Vector3(e.y, 0f, -e.x).normalized : new Vector3(-e.y, 0f, e.x).normalized;
                int s = vs.Count;
                vs.Add(new Vector3(a.x, 0f, a.y)); vs.Add(new Vector3(b.x, 0f, b.y)); vs.Add(new Vector3(b.x, -thick, b.y)); vs.Add(new Vector3(a.x, -thick, a.y));
                for (int k = 0; k < 4; k++) ns.Add(nn);
                us.Add(new Vector2(0f, 1f)); us.Add(new Vector2(0f, 1f)); us.Add(new Vector2(0f, 0f)); us.Add(new Vector2(0f, 0f));
                if (ccw) { tri.Add(s); tri.Add(s + 1); tri.Add(s + 2); tri.Add(s); tri.Add(s + 2); tri.Add(s + 3); }
                else { tri.Add(s); tri.Add(s + 2); tri.Add(s + 1); tri.Add(s); tri.Add(s + 3); tri.Add(s + 2); }
            }
            var m = new Mesh { name = "L10IceFloe" }; m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, us); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }
        static void KillPieces(SlabView v)
        {   // round 3: the floes' meshes are made here, so they go with them
            if (!v.pieces) return;
            foreach (var f in v.pieces.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh && f.sharedMesh.name == "L10IceFloe") Destroy(f.sharedMesh);
            Destroy(v.pieces); v.pieces = null;
        }
        static float Area(Vector2[] p) { float s = 0f; for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; s += a.x * b.y - b.x * a.y; } return s; }

        void SpawnPieces(SlabView v)
        {
            KillPieces(v);
            var src = Resources.Load<GameObject>(Res + "Slabs/L10_IceSlab_Set" + "ABC"[v.set]);
            if (!src) return;
            var go = Instantiate(src, transform); go.name = "L10IceSlabBreak_" + v.s.Id;
            go.transform.position = v.centre; go.transform.rotation = Quaternion.Euler(0f, 90f * v.turns, 0f);
            float sx = Mathf.Clamp((v.turns % 2 == 0 ? v.sizeX : v.sizeZ) / 6f, 0.5f, 1.6f), sz = Mathf.Clamp((v.turns % 2 == 0 ? v.sizeZ : v.sizeX) / 6f, 0.5f, 1.6f);
            go.transform.localScale = new Vector3(sx, 1f, sz);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) { string n = mats[i] ? mats[i].name : ""; mats[i] = n.Contains("Side") ? matSide : n.Contains("Bottom") ? matBottom : matTop; }
                r.sharedMaterials = mats; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            v.pieces = go; v.parts.Clear();
            uint h = (uint)(v.s.Id * 2654435761u);
            float Rnd() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFFFF) / 16777216f; }
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t == go.transform || !t.GetComponent<Renderer>()) continue;
                var wp = t.position; var away = wp - v.sinkAt; away.y = 0f; if (away.sqrMagnitude < 1e-4f) away = Vector3.right; away.Normalize();
                bool under = v.hull && (wp - v.sinkAt).sqrMagnitude < 2.4f * 2.4f;
                var axis = Vector3.Cross(Vector3.up, away).normalized;   // tilt about the axis across the way out: the inner edge dips into the hole
                float deg = under ? 25f + 10f * Rnd() : 10f + 12f * Rnd();
                v.parts.Add((t, t.localPosition, t.localRotation, -axis, deg, 0.05f + 0.1f * Rnd() + (under ? 0.3f : 0f), 0.08f * (0.7f + 0.6f * Rnd()), 1.6f + 0.8f * Rnd(), away * (0.6f + 0.7f * Rnd()), (Rnd() - 0.5f) * 20f, Rnd() * 6.28f));
            }
        }

        void BrokenStep(SlabView v)
        {
            float tr = (ZWorld.IceRefreezeTicks - v.s.RefreezeTicks) * 0.01f;   // rules seconds since the break
            float tv = Time.time - v.brokeAt;
            if (tr >= 60f && tr - Time.deltaTime * 1.5f < 60f || tr >= 100f && tr - Time.deltaTime * 1.5f < 100f) dirty = true;
            if ((int)(tr * 2f) != (int)((tr - Time.deltaTime) * 2f)) dirty = true;   // the refreeze steps, twice a second
            if (!v.pieces) return;
            var ad = AudioDirector.I;
            float frozen = Mathf.Clamp01((tr - 95f) / 5f), sinkAway = Mathf.Clamp01((tr - 110f) / 8f);
            var invParent = Quaternion.Inverse(v.pieces.transform.rotation);
            foreach (var p in v.parts)
            {
                if (!p.t) continue;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tv / 0.5f));
                float decay = Mathf.Exp(-tv / 6f) * (1f - frozen);
                float bob = p.bobA * decay * Mathf.Sin(tv * 6.283f / p.bobT + p.ph);
                float drift = Mathf.Clamp01(tv / 6f);
                var localAxis = invParent * p.tilt;
                p.t.localRotation = Quaternion.AngleAxis(p.tiltDeg * k, localAxis) * Quaternion.AngleAxis(p.spin * drift, Vector3.up) * p.r0;
                var off = invParent * (p.drift * drift);
                off.x /= Mathf.Max(0.01f, v.pieces.transform.localScale.x); off.z /= Mathf.Max(0.01f, v.pieces.transform.localScale.z);
                p.t.localPosition = p.p0 + off + Vector3.up * (-p.drop * k + bob - 0.9f * sinkAway);
            }
            if (ad && tv > 1.0f && tv < 7f && Time.time - v.lastClink > 0.9f && AudioDirector.Has("l10_ice_clink")) { v.lastClink = Time.time; ad.Play("l10_ice_clink", v.centre, -1, 0.7f * Mathf.Exp(-tv / 4f), 0.9f + 0.2f * Mathf.PerlinNoise(tv, v.s.Id)); }
            if (sinkAway >= 1f && v.pieces.activeSelf) v.pieces.SetActive(false);
        }

        void RefreezeNow(SlabView v)
        {
            v.broken = false; v.stage = 0; dirty = true; Refreezes++;
            KillPieces(v);
            var ad = AudioDirector.I; if (ad && AudioDirector.Has("l10_ice_ping")) ad.Play("l10_ice_ping", v.centre, -1, 0.8f, 1f);
        }

        // ------------------------------------------------------------------ the sinking hull (CombatView.Death -> TakesDeath)
        /// <summary>A vehicle the ice took: no explosion and no wreck; it sinks here. False: not ours (any other death).</summary>
        public static bool TakesDeath(ZObject o, UnitView v, Vector3 p)
        {
            if (o == null || !o.IceSunk || !On || !I || !v) return false;
            I.StartSink(o, v, p);
            return true;
        }

        void StartSink(ZObject o, UnitView v, Vector3 p)
        {
            Sinks++;
            if (fx) { StartSinkFx(o, v, p); return; }   // kit l10_ford_fx: the sinking by vehicle kind
            v.HoldForDeath(7f);
            var t = v.transform; var fwd = t.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            sinkers.Add(new Sinker { t = t, v = v, p0 = t.position, r0 = t.rotation, fwd = fwd, t0 = Time.time, depth = o.Type == ZBigTanks.Mammoth ? 4.5f : 3.2f });
            var ad = AudioDirector.I; if (ad && AudioDirector.Has("l10_ice_sink")) ad.Play("l10_ice_sink", p, -1, 1f, o.Type == ZBigTanks.Mammoth || o.Type == ZBigTanks.Heavy ? 0.85f : 1f);
            OzWaterSplash.Drops(p + Vector3.up * 0.2f, o.Type == ZBigTanks.Mammoth ? 1.3f : o.Type == ZBigTanks.Heavy ? 1.1f : 0.8f, 26, new Color(0.8f, 0.88f, 0.92f));   // spray ring round the hull (the column: BreakNow)
        }

        void SinkStep()
        {
            for (int i = sinkers.Count - 1; i >= 0; i--)
            {
                var s = sinkers[i]; float t = Time.time - s.t0;
                if (!s.t || !s.v) { sinkers.RemoveAt(i); continue; }
                if (t > 6.5f) { s.v.Hide(); sinkers.RemoveAt(i); continue; }
                float k = Mathf.Clamp01(t / 2.2f), fall = k * k * (3f - 2f * k);
                var right = Vector3.Cross(Vector3.up, s.fwd);
                float pitch = 25f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.9f)), roll = 6f * Mathf.Sin(t * 3.1f) * (1f - k);
                s.t.rotation = Quaternion.AngleAxis(roll, s.fwd) * Quaternion.AngleAxis(pitch, right) * s.r0;
                s.t.position = s.p0 + Vector3.down * (0.25f * Mathf.Clamp01(t / 0.1f) + s.depth * fall) + s.fwd * (0.8f * fall);
                if (t > 2.2f && t < 6f && Random.value < Time.deltaTime * 6f) OzWaterSplash.Drops(new Vector3(s.p0.x, iceY + 0.02f, s.p0.z) + Random.insideUnitSphere * 0.8f, 0.12f, 2, new Color(0.7f, 0.82f, 0.88f));   // bubbles
            }
        }

        // ------------------------------------------------------------------ lamps
        void LampStep()
        {
            var ad = AudioDirector.I;
            bool blink = (Time.time % 0.8f) < 0.45f;
            foreach (var l in lamps)
            {
                int worst = 0; foreach (int i in l.slabs) { var s = slabs[i].s; int st = s.Broken ? 4 : s.Stage; if (st > worst) worst = st; }
                int col = fx ? (worst == 0 ? 0 : worst <= 2 ? 1 : 2) : worst <= 1 ? 0 : worst == 2 ? 1 : 2;   // kit l10_ford_fx: a hairline slab is amber too (it breaks under the next vehicle)
                if (col != l.col) { l.col = col; LampClicks++; if (ad && AudioDirector.Has("l10_ice_lamp")) ad.Play("l10_ice_lamp", l.pos + Vector3.up * 2.3f, -1, 1f, 1f); }
                var m = col == 0 ? (fxLampG ? fxLampG : matLampG) : col == 1 ? (fxLampA ? fxLampA : matLampA) : (blink ? (fxLampR ? fxLampR : matLampR) : matLampOff);
                if (l.r && l.r.sharedMaterial != m) l.r.sharedMaterial = m;
            }
        }
    }
}

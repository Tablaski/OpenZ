                                                                                                                                      
                                                                                                                                    
                                                                 
  
                                                                                                                                   
                                                                                                                                   
                                                                                                                                   
                                                                                                                            
  
                                                                                                                               
                                                                                                                                
                                                                                                                            
                                                                                                                                
                                                                                                                              
                                                                         
  
                                                                                                                                 
                                                                                                                
                                                                                                                                        
                                                                                                                                 
                                                                                                        
                                                                                                                                     
                                                                                                          
using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    [DefaultExecutionOrder(31970)] // after OzFpsFeel updates the body fade (31950)   // after UnitView 60, UnitAim 62 and WeaponHold 80: the hull and the turret stand where this frame draws them
    public sealed partial class OzSnowCaps : MonoBehaviour
    {
        /// <summary>The one switch.</summary>
        public static bool On = true;

                                                                      
                                                                                                                                                                                
        public static float FullSeconds = 150f;
        /// <summary>The cap grows this many times faster in the full storm (OzL10Weather.W = 1): 60 s to the full cap, one storm (60-90 s) caps a parked vehicle.</summary>
        public static float StormFactor = 2.5f;
        /// <summary>Seconds of driving or turning from the full cap to bare.</summary>
        public static float ShakeSeconds = 5f;
                                                                                                                                           
                                                                                                                                            
                                                                                                                                               
        public static bool ShedWhileMoving = false;
                                                                                                                                           
        public static float MovingCapMax; static float movMax;
        /// <summary>Share of the full cap one shot of the vehicle knocks off (at most one knock a step), and one hit it takes.</summary>
        public static float FireKnock = 0.22f, HitKnock = 0.30f;
                                                                                                                                               
                                                                                                                                             
                                                                                                               
        public static float NeutralStart = 0f;
        /// <summary>Standing = the drawn vehicle moves less than this (m/s) and turns less than this (deg/s).</summary>
        public static float MoveMps = 0.25f, TurnDegPerSec = 16f;
        /// <summary>A puff grows from nothing to its full size over this share of the cap amount.</summary>
        public static float GrowBand = 0.30f;
        /// <summary>A puff's height over its radius at full size (a low mound, not a ball).</summary>
        public static float HeightK = 0.5f;
        /// <summary>The state step (s). Drawing runs every frame for snowed vehicles only.</summary>
        public const float Tick = 0.25f;
                                                                                                             
        public static float ForceAmount = -1f;
                                                                                                                                       
                                                                                                                                               
                                                                                                                                             
                                                                                                                                            
                                                                                                                                          
                                                                                                                                       
        public static bool Drifts = true;
        /// <summary>Drift thickness in the middle = footprint diagonal x DriftThickK, within DriftMinM..DriftMaxM (m); full thickness is reached
        /// DriftCoreM (m) in from a patch's edge; a flat patch under DriftMinPatchM2 (m2) carries none (a periscope top, a lamp housing).</summary>
        public static float DriftThickK = 0.02f, DriftMinM = 0.05f, DriftMaxM = 0.12f, DriftCoreM = 0.25f, DriftMinPatchM2 = 0.16f;
        /// <summary>The steepest surface that holds a drift: rise per metre (1 = 45 deg: a domed turret roof holds it, a glacis does not).</summary>
        public static float DriftSlope = 1.0f;
        public static int DriftsDrawn;

        // ---- checks
        public static int CapsNow, SnowedNow, PuffsDrawn, ClumpsNow, DrawCalls, TypesBuilt, TypesWithout;
        public static string LastWhy = "";
        public static string Report() => "snow caps " + (On ? "on" : "OFF") + " (" + LastWhy + "): vehicles " + CapsNow + ", snowed " + SnowedNow + ", puffs drawn " + PuffsDrawn
            + " in " + DrawCalls + " calls, clumps " + ClumpsNow + ", vehicle types with spots " + TypesBuilt + ", without " + TypesWithout;

        public const string MatPath = "OpenZ/FX/Winter/Snow/M_SnowPuff";   // the material keeps the shader and its instancing variant in builds

        sealed class Cap
        {
            public UnitView view; public ZObject obj;
            public float amount, lastYaw, lastFire; public Vector3 lastPos, vel; public int lastHp, seen; public bool started, active, tried;
            public MaterialPropertyBlock lensBlock;
            public Matrix4x4[][] lensPuffs;
            public SpotSet set; public Transform[] parts; public Matrix4x4[] partM; public Renderer main;
        }
        struct Clump { public Vector3 p, v; public float r, age, yaw; }

        readonly Dictionary<int, Cap> caps = new Dictionary<int, Cap>();
        readonly List<Cap> active = new List<Cap>();
        readonly List<int> gone = new List<int>();
        readonly Clump[] clumps = new Clump[64]; int clumpN;
        readonly Matrix4x4[] buf = new Matrix4x4[1023]; int bufN;
        ZWorld world; bool snowHere, failed; float tickAcc; int stepNo, layer;
        Mesh puff; Material mat;
        MaterialPropertyBlock[] driftProps;                                                                                     
        const float ClumpLife = 0.8f, ClumpGravity = 7f;

        // ------------------------------------------------------------------ boot
        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (OzProofBuild.On)                                                                                                                                              
            {
                try
                {
                    var a = Environment.GetCommandLineArgs();
                    for (int i = 0; i + 1 < a.Length; i++)
                    {
                        if (string.Equals(a[i], "-ozsnowcaps", StringComparison.OrdinalIgnoreCase)) On = a[i + 1].Trim() != "0";
                        if (string.Equals(a[i], "-ozsnowcapsamount", StringComparison.OrdinalIgnoreCase) && float.TryParse(a[i + 1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) ForceAmount = f;
                    }
                }
                catch { }
            }
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => Attach(); }
            Attach();
        }

        static void Attach()
        {
            if (!On || !ZGame.I) return;                                                              // off, or no game in this scene (the menu): nothing is made
            if (FindFirstObjectByType<OzSnowCaps>()) return;
            new GameObject("OzSnowCaps").AddComponent<OzSnowCaps>();
        }

        /// <summary>The level running now is a snow-biome level: its row in the biome table, else the biome its map names (planet arctic / ice / snow / winter).</summary>
        public static bool SnowLevel(ZGame g) => g && g.World != null
            && OzFogBiomeLooks.BiomeOf(g.level, g.World.Map != null ? g.World.Map.planet : null) == OzFogBiomeLooks.Arctic;

        // ------------------------------------------------------------------ the frame
        void LateUpdate()
        {
            var g = ZGame.I;
            if (!On || failed || !g || g.World == null) return;
            if (!ReferenceEquals(g.World, world))                                                      // a new match (also one started in the same scene)
            {
                world = g.World; caps.Clear(); active.Clear(); clumpN = 0; tickAcc = 0f; stepNo = 0;
                snowHere = SnowLevel(g);
                LastWhy = snowHere ? "snow biome, level " + g.level : "not a snow level (" + g.level + ")";
                if (snowHere) Debug.Log("[OzSnowCaps] live on " + g.level + ": full cap after " + FullSeconds.ToString("0") + " s standing, storm x" + StormFactor.ToString("0.0") + ", bare after " + ShakeSeconds.ToString("0") + " s driving");
            }
            // 1.6 kit ue16_arctic_backdrop: + the Unit editor's Arctic floor (OzUeArctic.CapsHere: false in every level). On a level that is not of the snow
            // biome no vehicle ever has a cap, so the clean-up below does nothing there; it takes the caps away when that floor is left.
            if (!snowHere && !OzUeArctic.CapsHere) { if (active.Count > 0) { caps.Clear(); active.Clear(); clumpN = 0; } return; }                                                                     // every other biome: three tests a frame, nothing else
            if (!SystemInfo.supportsInstancing) { failed = true; LastWhy = "no GPU instancing (batch run without graphics)"; return; }   // RenderMeshInstanced would throw (the HarbourDetails / OzLavaDomes note)
            try
            {
                float dt = g.paused ? 0f : Time.deltaTime;
                tickAcc += dt;
                if (tickAcc >= Tick) { Step(g, tickAcc); tickAcc = 0f; }
                Draw(dt);
            }
            catch (Exception e) { failed = true; LastWhy = "stopped: " + e.Message; Debug.LogWarning("[OzSnowCaps] stopped for this match (no caps drawn): " + e); }
        }

        // ------------------------------------------------------------------ the state, 4 times a second
        void Step(ZGame g, float dt)
        {
            var views = g.LiveViewValues;
            float storm = Mathf.Clamp01(OzL10Weather.W);                                               // 0 when the level has no weather object
            float grow = dt / Mathf.Max(1f, FullSeconds) * (1f + (StormFactor - 1f) * storm), shake = dt / Mathf.Max(0.2f, ShakeSeconds);
            stepNo++; int builds = 0, n = 0;
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i]; if (!v) continue;
                var o = v.Obj;
                if (o == null || o.Kind != ZKind.Vehicle || o.IsShuttle) continue;                    // robots, guns, buildings and the shuttle never
                if (!caps.TryGetValue(o.Id, out var c)) { c = new Cap { view = v, obj = o }; caps[o.Id] = c; }
                c.seen = stepNo; n++;
                var p = v.transform.position; float yaw = v.transform.eulerAngles.y;
                if (!c.started)
                {
                    c.started = true; c.lastPos = p; c.lastYaw = yaw; c.lastFire = v.LastFireAt; c.lastHp = o.Health;
                    if (NeutralStart > 0f && g.World.Time < 5.0 && o.Owner == Team.Neutral && o.Drivers.Count == 0)
                        c.amount = NeutralStart * (0.75f + 0.25f * ((((uint)o.Id * 2654435761u) >> 8) & 0xffu) / 255f);
                }
                float moved = new Vector2(p.x - c.lastPos.x, p.z - c.lastPos.z).magnitude, turned = Mathf.Abs(Mathf.DeltaAngle(yaw, c.lastYaw));
                c.vel = (p - c.lastPos) / Mathf.Max(dt, 1e-3f); c.lastPos = p; c.lastYaw = yaw;
                bool moving = moved > MoveMps * dt || turned > TurnDegPerSec * dt;
                bool dead = v.Dying || o.KillAt >= 0 || o.Destroyed;
                float a0 = c.amount, a = a0;
                if (dead) a = 0f;                                                                      // no snow on a wreck: the blast throws the cap off
                else
                {
                    a += moving ? (ShedWhileMoving ? -shake : 0f) : grow;
                    if (moving && a > movMax) movMax = a;                                              // the check: the biggest cap on a moving vehicle this step
                    if (v.LastFireAt > c.lastFire) { c.lastFire = v.LastFireAt; a -= FireKnock; }
                    if (o.Health < c.lastHp) a -= HitKnock;
                    c.lastHp = o.Health;
                    if (ForceAmount >= 0f) a = ForceAmount;
                    else if (OzUeArctic.CapsHold >= 0f) a = OzUeArctic.CapsHold;                     // 1.6 kit ue16_arctic_backdrop: the Arctic floor's SNOW ON VEHICLES FULL (under 0 in every level)
                }
                a = Mathf.Clamp01(a);
                if (a < a0 && c.set != null) Drop(c, a0, a);
                c.amount = a;
                if (a > 0f && !c.active) { c.active = true; active.Add(c); }
                if (a > 0.02f && c.set == null && !c.tried && builds < 1) { builds++; c.tried = true; Bind(c); }   // at most one model read a step
            }
            CapsNow = n; SnowedNow = active.Count; MovingCapMax = movMax; movMax = 0f;
            if ((stepNo & 7) == 0)                                                                     // every 2 s: vehicles that left the world
            {
                gone.Clear();
                foreach (var kv in caps) if (kv.Value.seen != stepNo) gone.Add(kv.Key);
                for (int i = 0; i < gone.Count; i++) { caps[gone[i]].amount = 0f; caps.Remove(gone[i]); }
            }
        }

        /// <summary>The puffs that let go between two amounts fall off as clumps.</summary>
        void Drop(Cap c, float a0, float a1)
        {
            var s = c.set; if (!c.view) return;
            Vector3 centre = c.view.transform.position; float half = 0.5f * GrowBand;
            for (int k = 0; k < s.count; k++)
            {
                float line = s.t[k] + half;
                if (a0 < line || a1 >= line || clumpN >= clumps.Length) continue;
                var part = c.parts[s.part[k]]; if (!part) continue;
                Vector3 p = part.localToWorldMatrix.MultiplyPoint3x4(s.pos[k]);
                Vector3 outw = p - centre; outw.y = 0f; outw = outw.sqrMagnitude > 1e-4f ? outw.normalized : Vector3.right;
                float h = s.yaw[k] / 360f;                                                             // 0..1, the spot's own number
                clumps[clumpN++] = new Clump { p = p + Vector3.up * (0.2f * s.r[k]), v = outw * (0.7f + 0.8f * h) + Vector3.up * 0.5f + c.vel * 0.4f, r = s.r[k] * 0.6f, age = 0f, yaw = s.yaw[k] };
            }
        }

        // ------------------------------------------------------------------ the picture, every frame, snowed vehicles only
        #if UNITY_EDITOR
        public static int Watching=-1, Parts;
        public static float Stored;
        public static string State;
        #endif
        void Draw(float dt)
        {
            bufN = 0; int puffs = 0, calls = 0, drifts = 0;
#if UNITY_EDITOR
                Parts=0; Stored=0;State="unbound";
#endif

            if (!puff) puff = MakePuff();
            if (!mat) { var m = Resources.Load<Material>(MatPath); if (!m) throw new InvalidOperationException("material Resources/" + MatPath + " not found"); mat = m; mat.enableInstancing = true; }
            float band = Mathf.Max(0.05f, GrowBand);
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var c = active[i];
                if (c.amount <= 0f || !c.view) { c.active = false; active[i] = active[active.Count - 1]; active.RemoveAt(active.Count - 1); continue; }
                var s = c.set; if (s == null || (s.count == 0 && s.drift == null)) continue;
                var v = c.view;
#if UNITY_EDITOR
                if(c.obj.Id==Watching)
                {
                    Stored=c.amount;
                    var m=c.main;
                    State=$"body {(!m?"nil":m.enabled+"/"+m.isVisible)} culled {v.ozUnseen} fog {OzFogOfWar.Covers(c.obj)} fade {OzFpsView.RoofVisibility(v):F2}";
                }
#endif

                if (v.Dying) { Drop(c, c.amount, 0f); c.amount = 0f; continue; }                       // it dies this frame: the whole cap comes off now (no snow on a wreck)
                if (!v.isActiveAndEnabled || v.ozUnseen) continue;                                     // off, or outside the grown view box (perf16_far_units)
                bool own=false;
                float cut=OzFpsView.On && c.main ? OzFpsFeel.LayerCut(v,out own) : -1f;
                bool separate=cut>=0f;
                if(cut>=.9995f || (c.main && (!c.main.enabled || (!separate && !c.main.isVisible)))) continue;
                if (OzFogOfWar.Covers(c.obj)) continue;
                if(separate)
                {
                    c.lensBlock ??= new MaterialPropertyBlock();
                    c.lensBlock.SetFloat("_LayerCut",own?0f:cut);
                }
                float visibleAmount = separate ? c.amount : c.amount * OzFpsView.RoofVisibility(v);
                if (visibleAmount < .0005f) continue;
                if (Drifts && s.drift != null)
                {                                                                                              
                    if (driftProps == null) { driftProps = new MaterialPropertyBlock[65]; for (int q = 0; q <= 64; q++) { driftProps[q] = new MaterialPropertyBlock(); driftProps[q].SetFloat("_DriftAmount", q / 64f); } }
                    int qi = Mathf.Clamp(Mathf.RoundToInt(visibleAmount * 64f), 0, 64); if (qi == 0) continue;
                    for (int k = 0; k < c.parts.Length && k < s.drift.Length; k++)
                    {
                        var dm = s.drift[k]; var part = c.parts[k];
                        if (!dm || !part || !part.gameObject.activeInHierarchy) continue;
                        if(separate)
                        {
                            c.lensBlock.SetFloat("_DriftAmount",qi/64f);
                            OzFpsFeel.LensSnow(own,c.main,dm,mat,part.localToWorldMatrix,c.lensBlock);
                        }
                        else
                        {
                            var rpd = new RenderParams(mat) { layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, matProps = driftProps[qi] };
                            Graphics.RenderMesh(rpd, dm, 0, part.localToWorldMatrix);
                        }
                        drifts++;
#if UNITY_EDITOR
                if(c.obj.Id==Watching)Parts++;
#endif

                    }
                    continue;
                }
                int lensCount=0;
                if(separate)
                {
                    c.lensBlock.SetFloat("_DriftAmount",-1f);
                    if(c.lensPuffs==null || c.lensPuffs.Length*1023<s.count)
                    {
                        c.lensPuffs=new Matrix4x4[(s.count+1022)/1023][];
                        for(int j=0;j<c.lensPuffs.Length;j++)c.lensPuffs[j]=new Matrix4x4[Mathf.Min(1023,s.count-j*1023)];
                    }
                }
                for (int k = 0; k < c.parts.Length; k++) if (s.used[k]) c.partM[k] = c.parts[k] ? c.parts[k].localToWorldMatrix : Matrix4x4.zero;
                for (int k = 0; k < s.count; k++)
                {
                    float gk = Mathf.Clamp01((visibleAmount - s.t[k]) / band); if (gk <= 0.02f) continue;
                    var part = c.parts[s.part[k]]; if (!part || !part.gameObject.activeInHierarchy) continue;
                    gk = gk * gk * (3f - 2f * gk);
                    float sr = s.r[k] * (0.4f + 0.6f * gk), sh = s.r[k] * HeightK * s.squash[k] * gk;  // a thin low patch first, then it puffs up
                    var m = c.partM[s.part[k]] * s.local[k];
                    m.m00 *= sr; m.m10 *= sr; m.m20 *= sr; m.m01 *= sh; m.m11 *= sh; m.m21 *= sh; m.m02 *= sr; m.m12 *= sr; m.m22 *= sr;
                    if(separate)
                    {
                        c.lensPuffs[lensCount/1023][lensCount%1023]=m;
                        lensCount++;
                    }
                    else buf[bufN++] = m;
                    puffs++;
#if UNITY_EDITOR
                if(c.obj.Id==Watching)Parts++;
#endif

                    if (bufN == buf.Length) { Flush(); calls++; }
                }
                for(int j=0;j<lensCount;j+=1023)
                {
                    OzFpsFeel.LensSnow(own,c.main,puff,mat,Matrix4x4.identity,c.lensBlock,c.lensPuffs[j/1023],Mathf.Min(1023,lensCount-j));
                    calls++;
                }
            }
            for (int i = clumpN - 1; i >= 0; i--)                                                      // the falling clumps
            {
                var q = clumps[i]; q.age += dt;
                if (q.age >= ClumpLife) { clumps[i] = clumps[--clumpN]; continue; }
                q.v.y -= ClumpGravity * dt; q.p += q.v * dt; clumps[i] = q;
                float u = q.age / ClumpLife, sc = q.r * (1f - u * u);                                    // it breaks up as it falls
                buf[bufN++] = Matrix4x4.TRS(q.p, Quaternion.Euler(140f * q.age, q.yaw, 0f), new Vector3(sc, sc * 0.8f, sc));
                if (bufN == buf.Length) { Flush(); calls++; }
            }
            if (bufN > 0) { Flush(); calls++; }
            PuffsDrawn = puffs; ClumpsNow = clumpN; DrawCalls = calls + drifts; DriftsDrawn = drifts;
        }

        void Flush()
        {
                                                                                                                                                 
            // so culling never depends on what Unity does with an unset box
            Vector3 bMin = new Vector3(buf[0].m03, buf[0].m13, buf[0].m23), bMax = bMin;
            for (int i = 1; i < bufN; i++) { var p = new Vector3(buf[i].m03, buf[i].m13, buf[i].m23); bMin = Vector3.Min(bMin, p); bMax = Vector3.Max(bMax, p); }
            var box = new Bounds((bMin + bMax) * 0.5f, bMax - bMin + Vector3.one * 2f);
            var rp = new RenderParams(mat) { layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, worldBounds = box };
            Graphics.RenderMeshInstanced(rp, puff, 0, buf, bufN);
            bufN = 0;
        }

        /// <summary>The shared mound: radius 1, height 1 (the instance matrix sizes it), a lumpy rounded dome with a skirt that sinks into the
        /// deck. uv.y: 0 at the foot .. 1 at the crown (the shader's blue foot shade).</summary>
        static Mesh MakePuff()
        {
            const int Seg = 10, Rings = 4;
            var vs = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            vs.Add(new Vector3(0f, 1f, 0f)); uv.Add(new Vector2(0.5f, 1f));
            for (int r = 1; r <= Rings + 1; r++)
            {
                bool skirt = r == Rings + 1;
                float phi = (skirt ? 1f : r / (float)Rings) * Mathf.PI * 0.5f;
                float rad = Mathf.Pow(Mathf.Sin(phi), 0.85f) * (skirt ? 0.93f : 1f), y = skirt ? -0.35f : Mathf.Pow(Mathf.Max(0f, Mathf.Cos(phi)), 0.8f);
                for (int j = 0; j < Seg; j++)
                {
                    float th = j / (float)Seg * Mathf.PI * 2f, sp = Mathf.Sin(phi);
                    float lump = 1f + 0.13f * Mathf.Sin(3f * th + 1.3f) * sp + 0.07f * Mathf.Sin(5f * th + 4.1f) * sp;
                    float yy = skirt ? y : y * (1f + 0.10f * Mathf.Sin(2f * th + 0.7f) * sp);
                    vs.Add(new Vector3(Mathf.Cos(th) * rad * lump, yy, Mathf.Sin(th) * rad * lump));
                    uv.Add(new Vector2(j / (float)Seg, skirt ? 0f : Mathf.Clamp01(y)));
                }
            }
            for (int j = 0; j < Seg; j++) { tr.Add(0); tr.Add(1 + (j + 1) % Seg); tr.Add(1 + j); }
            for (int r = 0; r < Rings; r++)
                for (int j = 0; j < Seg; j++)
                {
                    int u0 = 1 + r * Seg + j, u1 = 1 + r * Seg + (j + 1) % Seg, l0 = u0 + Seg, l1 = u1 + Seg;
                    tr.Add(u0); tr.Add(u1); tr.Add(l0); tr.Add(u1); tr.Add(l1); tr.Add(l0);
                }
            var m = new Mesh { name = "OzSnowPuff" };
            m.SetVertices(vs); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}

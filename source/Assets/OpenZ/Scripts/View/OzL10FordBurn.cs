using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                      
                                                                                                                                               
                                                                                                                                            
                                                                                                                                              
                                                                                                              
                                                                                                                                          
                                                                                                                                             
                                                                                                                                            
                                                                                                                                                
                                                                                                              
                                                                                                                                            
                                                                                                                                      
                                                                                                                                          
                                                                                        
                                                                                                                                            
                                                                                                                                       
                                                                                                                                           
                                                                                                                                                   
                  
    [DefaultExecutionOrder(951)]
    public sealed class OzL10FordBurn : MonoBehaviour
    {
        public static bool On = true;
        /// <summary>Look hook: the rules' counters of the match (Pyro orders on fords, flame shots on slabs, Pyro attacks ended at the floor, the
        /// worst stage a flamed slab reached, slabs scorched now, slabs with fire now).</summary>
        public static int Orders, Shots, Stops, StageReached, Scorched, SlabsBurning;
        /// <summary>Look hook: the slab the flame reached last (index, -1 none), its strength, stage and heat now.</summary>
        public static int LastSlab = -1, LastStrength, LastStage, LastHeat;
        /// <summary>Look hook: tongues and marks drawn in the last frame; steam puffs and crackle loops started so far.</summary>
        public static int TonguesDrawn, MarksDrawn, SteamPuffs, Loops;
        /// <summary>Tuning (metres, seconds): fire tongue height / width (fuel on ice burns low), the soot patch size, the spread time.</summary>
        public static float FlameHeight = 0.62f, FlameWidth = 0.85f, SootSize = 2.3f, SpreadSeconds = 4.5f /* kit l10_ford_burn_fast: was 10 */, SteamAfter = 6f;
        /// <summary>Fix round after exe 17 (frames fb_d10 / fb_d20 / fb_n02..n20): the steam made a pink-white haze over the whole slab by day and a
        /// white sheet with the jet at night, hiding the fire. Steam now thinner and sparser (alpha at full heat 0.42 -> SteamAlpha, a puff every
        /// 0.11 s -> SteamEvery at full heat, size 0.9-1.9 -> 0.8-1.5 m), cut by SteamNightCut at night (was 0.45) and greyer there (lit steam
        /// must not glow white); the fire light LightDay by day, LightNight at night (was 1 both).</summary>
        public static float SteamAlpha = 0.24f, SteamEvery = 0.22f, SteamNightCut = 0.75f, LightDay = 1f, LightNight = 0.55f;
                                                                                                                                               
                                                                                                                                                
                                                                                                                                               
                                                                                                                                                
                                                                                                                       
        public static bool CrackStars = true;
        public static int CracksHairline = 1, CracksCracked = 3, CracksCritical = 6, CrackStarsMade;
        public static float CrackGap = 0.35f, CrackOut = 1.6f, CrackR1 = 1.1f, CrackR2 = 1.4f, CrackR3 = 1.7f;
        public static int MarkQueue = 2993;
        public const int SpotsPerSlab = 7, MaxLoops = 2;

        sealed class Slab
        {
            public Vector3 c; public readonly Vector3[] spot = new Vector3[SpotsPerSlab]; public readonly float[] spotD = new float[SpotsPerSlab], seed = new float[SpotsPerSlab];
            public int spots; public float maxR, spread, soot, melt, lastHot = -100f, nextSteam, nextSmoke, nextLight, rot; public bool loop;
            public int stageSeen = -1, cracksMade, cracksWant; public float nextCrack;   // fix round after exe 17: the crack stars of the burn
            public string key;                                   // check round: the crackle loop's key, made once (no string per frame)
            public float bx0, bx1, bz0, bz1;                     // check round: the slab's box in world metres (the marks stay on the ice)
        }

        static OzL10FordBurn I;
        ZWorld world; Slab[] slabs; bool logged; int loopsOn; float lastTime = -1f;
        Material mat; Mesh quad; MaterialPropertyBlock mpb; Texture2D noise; bool matFailed;
        static readonly int IdK = Shader.PropertyToID("_K"), IdNoise = Shader.PropertyToID("_Noise");
        const string Res = "OpenZ/FX/Winter/Ice/";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I) return;
            var go = new GameObject("OzL10FordBurn") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            I = go.AddComponent<OzL10FordBurn>();
        }

        void OnDestroy() { if (I == this) I = null; StopAllLoops(); if (mat) Destroy(mat); if (quad) Destroy(quad); }

        static string LoopKey(int k) => "l10_ford_burn:" + k;

        void StopAllLoops()
        {
            var ad = AudioDirector.I;
            if (slabs != null) for (int k = 0; k < slabs.Length; k++) if (slabs[k] != null && slabs[k].loop) { if (ad) ad.StopLoop(slabs[k].key, 0.5f); slabs[k].loop = false; }
            loopsOn = 0;
        }

        void Forget() { StopAllLoops(); slabs = null; world = null; logged = false; LastSlab = -1; }

        // check round: Update, not LateUpdate. OpenZPyroFire draws the loose tongues in ITS LateUpdate (order 97) and empties the list; every
        // other caller (OzRuinFires, burning wrecks, L16Fires, campfires) adds its tongues in Update. From LateUpdate (order 951) these tongues
        // were drawn a frame late and took the first places of the next frame's MaxLoose budget ahead of the wrecks and ruins.
        void Update()
        {
            TonguesDrawn = 0; MarksDrawn = 0;
            var g = ZGame.I;
            if (!On || !g || g.World == null || !OzWinter.Fords) { if (world != null) Forget(); return; }
            var w = g.World;
            if (!ReferenceEquals(w, world)) { Forget(); world = w; Orders = Shots = Stops = StageReached = Scorched = SlabsBurning = 0; }
            if (!w.IceFordBurnEver) return;
            Orders = w.IceFordBurnOrders; Shots = w.IceFordBurnShots; Stops = w.IceFordBurnStops; StageReached = w.IceFordBurnStageReached;
            Scorched = w.IceFordBurnScorched; SlabsBurning = w.IceFordBurnSlabsBurning;
            if (!logged && Shots > 0)
            {
                logged = true;
                Debug.Log($"[OpenZ ford burn] first flame on a ford: switch IceFordBurn={ZWorld.IceFordBurn}, view On={On}, slabs {w.IceSlabs.Count}, Pyro orders {Orders}, wear {ZWorld.IceFordBurnWearPerShot} a shot down to {ZWorld.IceFordBurnFloor}");
            }
            int n = w.IceSlabs.Count;
            if (slabs == null || slabs.Length != n) { StopAllLoops(); slabs = new Slab[n]; }
            float now = Time.time, dt = lastTime < 0f ? 0f : Mathf.Clamp(now - lastTime, 0f, 0.1f); lastTime = now;
            float top = OzL10IceView.IceTop, night = NightGrade.NightK;
            var fxp = OpenZFxPlayer.I; bool fx = fxp && fxp.isActiveAndEnabled, tongues = OpenZPyroFire.TonguesReady;
            bool marks = Ready();
            for (int k = 0; k < n; k++)
            {
                int heat = w.IceFordBurnHeat(k); bool scar = w.IceFordBurnIsScorched(k);
                var s = slabs[k];
                if (s == null) { if (heat <= 0) continue; s = slabs[k] = Build(w, k, top); }
                var sl = w.IceSlabs[k];
                if (heat > 0) { LastSlab = k; s.lastHot = now; }
                if (k == LastSlab) { LastStrength = sl.Strength; LastStage = sl.Stage; LastHeat = heat; }
                if (sl.Broken) { s.soot = s.melt = s.spread = 0f; s.stageSeen = -1; s.cracksMade = s.cracksWant = 0; Loop(k, s, 0f); continue; }   // the hole and its floes are the ice view's
                StepCracks(s, sl.Stage, now);
                float h = heat / (float)ZWorld.IceFordBurnHeatMax;
                if (heat > 0) s.spread = Mathf.Min(1f, s.spread + dt * h / SpreadSeconds);
                float healK = Mathf.Clamp01((ZWorld.IceV2Cracked - sl.Strength) / (float)(ZWorld.IceV2Cracked - ZWorld.IceFordBurnFloor));
                if (heat > 0) s.soot = Mathf.Min(1f, s.soot + dt * h * 0.12f);
                else if (!scar) s.soot = Mathf.Max(0f, s.soot - dt * 0.25f);
                float sootShow = scar ? s.soot * Mathf.Lerp(0.3f, 1f, healK) : s.soot;
                s.melt = heat > 0 ? Mathf.Min(1f, s.melt + dt * h * 0.6f) : Mathf.Max(scar ? 0.3f * healK : 0f, s.melt - dt * 0.04f);
                float R = Mathf.Lerp(1.0f, s.maxR, s.spread);

                // fire: low wide tongues on the burning fuel, fading with the heat and toward the edge of the burnt area
                if (tongues && h > 0.01f)
                    for (int i = 0; i < s.spots; i++)
                    {
                        float edge = Mathf.Clamp01((R - s.spotD[i]) / 0.8f);
                        float f = h * edge; if (f <= 0.02f) continue;
                        var p = s.spot[i]; float sd = s.seed[i], a = sd * 40f, sz = Mathf.Lerp(0.6f, 1.05f, sd);
                        OpenZPyroFire.Tongue(p, sd, sz, 0.55f + 0.4f * sd, f, FlameHeight * Mathf.Lerp(0.55f, 1f, h), FlameWidth);
                        OpenZPyroFire.Tongue(p + new Vector3(Mathf.Cos(a) * 0.34f, 0f, Mathf.Sin(a) * 0.34f), Mathf.Repeat(sd + 0.37f, 1f), sz * 0.75f, 0.7f + 0.3f * sd, f, FlameHeight * 0.7f * Mathf.Lerp(0.55f, 1f, h), FlameWidth);
                        OpenZPyroFire.Tongue(p + new Vector3(Mathf.Cos(a + 2.4f) * 0.42f, 0f, Mathf.Sin(a + 2.4f) * 0.42f), Mathf.Repeat(sd + 0.71f, 1f), sz * 0.6f, 0.8f + 0.35f * sd, f * 0.9f, FlameHeight * 0.55f * Mathf.Lerp(0.55f, 1f, h), FlameWidth);
                        TonguesDrawn += 3;
                    }
                if (fx)
                {
                    float sinceHot = now - s.lastHot;
                    if ((h > 0.03f || sinceHot < SteamAfter) && now >= s.nextSteam && s.spots > 0)
                    {   // steam where the flame meets the ice; wisps off the meltwater after it
                        float k2 = h > 0.03f ? h : 1f - sinceHot / SteamAfter;
                        s.nextSteam = now + (h > 0.03f ? Mathf.Lerp(SteamEvery * 2.4f, SteamEvery, h) : 0.7f);   // fix round after exe 17: sparser (was 0.32 .. 0.11 s)
                        int i = Random.Range(0, s.spots);
                        if (s.spotD[i] <= R + 0.5f)
                        {
                            var p = s.spot[i] + new Vector3(Random.Range(-0.5f, 0.5f), 0.15f, Random.Range(-0.5f, 0.5f));
                            var steamCol = Color.Lerp(new Color(0.80f, 0.82f, 0.84f), new Color(0.50f, 0.53f, 0.57f), night);   // fix round after exe 17: greyer at night (lit by the jet it glowed white)
                            fxp.EmitChannel("m12_smoke", p, new Vector3(Random.Range(-0.15f, 0.25f), Mathf.Lerp(0.8f, 1.7f, k2), Random.Range(-0.1f, 0.1f)), Mathf.Lerp(1.1f, 1.8f, k2),
                                Mathf.Lerp(0.8f, 1.5f, k2), steamCol, Mathf.Lerp(SteamAlpha * 0.35f, SteamAlpha, k2) * (1f - SteamNightCut * night));
                            SteamPuffs++;
                        }
                    }
                    if (h > 0.35f && now >= s.nextSmoke)
                    {   // the fuel's dark smoke while the fire is strong
                        s.nextSmoke = now + Mathf.Lerp(0.7f, 0.4f, h);
                        var p = s.c + new Vector3(Random.Range(-0.6f, 0.6f), 0.5f, Random.Range(-0.6f, 0.6f));
                        fxp.EmitChannel("leg_smoke", p, new Vector3(0.12f, 1.2f + Random.value * 0.5f, -0.05f), 2.2f + Random.value * 0.5f, 1.9f * Mathf.Lerp(0.7f, 1f, h), OpenZFxCatalog.WreckBurnSmoke, 0.55f * h);
                    }
                    if (h > 0.05f && fxp.pointLights && now >= s.nextLight) s.nextLight = now + OzFireDesync.RuinLight(fxp, 77000 + k, now, s.c + Vector3.up * 1.0f, h * Mathf.Lerp(LightDay, LightNight, night));   // fix round after exe 17: less at night (no white-out with the jet's own light)
                }
                Loop(k, s, h);
                if (marks && (sootShow > 0.01f || s.melt > 0.01f)) DrawMarks(s, R, sootShow, s.melt, top);
            }
        }

        /// <summary>Fix round after exe 17: the cracking of a burnt slab made readable. A stage the slab reaches while it is being flamed (or within
        /// 1.5 s of the last flame) asks for crack stars by that stage (CracksHairline / CracksCracked / CracksCritical); they are laid one every
        /// CrackGap s, the first at the aim point, the next ones out at the burnt patches (CrackOut x their distance, kept 0.5 m inside the slab
        /// box), each a little wider than the last stage's. A stage reached by a vehicle or a shell is the ice view's (nothing added); a slab
        /// that healed back to whole may be cracked again by a later burn. The stars are OzL10IceBlast's (150 s, its own fade; at most 48 live).</summary>
        void StepCracks(Slab s, int stage, float now)
        {
            if (s.stageSeen < 0) s.stageSeen = stage;
            if (stage > s.stageSeen)
            {
                if (now - s.lastHot < 1.5f) s.cracksWant = Mathf.Max(s.cracksWant, stage >= 3 ? CracksCritical : stage == 2 ? CracksCracked : CracksHairline);
                s.stageSeen = stage;
            }
            else if (stage < s.stageSeen) { s.stageSeen = stage; if (stage == 0) s.cracksMade = s.cracksWant = 0; }
            if (!CrackStars || s.cracksMade >= s.cracksWant || now < s.nextCrack || s.spots <= 0) return;
            int i = s.cracksMade % s.spots;
            var p = s.spot[i];
            if (i > 0)
            {
                p = s.c + (p - s.c) * CrackOut;
                p.x = Mathf.Clamp(p.x, s.bx0 + 0.5f, s.bx1 - 0.5f); p.z = Mathf.Clamp(p.z, s.bz0 + 0.5f, s.bz1 - 0.5f);
            }
            float r = s.cracksMade < CracksHairline ? CrackR1 : s.cracksMade < CracksCracked ? CrackR2 : CrackR3;
            s.cracksMade++; s.nextCrack = now + CrackGap;
            if (OzL10IceBlast.Crack(p, r)) CrackStarsMade++;
        }

        /// <summary>The fire crackle of a burning slab: on with the fire, level by heat, off when it is out (at most MaxLoops at once).</summary>
        void Loop(int k, Slab s, float h)
        {
            var ad = AudioDirector.I; if (!ad) return;
            string key = s.key;
            if (s.loop)
            {
                if (h <= 0.03f) { ad.StopLoop(key, 1.5f); s.loop = false; loopsOn = Mathf.Max(0, loopsOn - 1); return; }
                if (!ad.LoopActive(key)) { s.loop = false; loopsOn = Mathf.Max(0, loopsOn - 1); return; }
                ad.SetLoop(key, 0.55f * Mathf.Lerp(0.35f, 1f, h), 1f);
                return;
            }
            if (h <= 0.1f || loopsOn >= MaxLoops || !AudioDirector.Has("dst_fire_loop")) return;
            if (ad.StartLoop(key, "dst_fire_loop", s.c + Vector3.up * 0.4f, null, 0.55f * h) <= 0) return;
            s.loop = true; loopsOn++; Loops++;
        }

        /// <summary>The soot under each burnt patch and the meltwater film over the burnt area.</summary>
        void DrawMarks(Slab s, float R, float soot, float melt, float top)
        {
            // the wide meltwater film first (no soot in it), then a soot patch per burnt fire patch
            // check round: the film stays inside the slab's box (axis-aligned, at most the box's size, its centre pulled in): at R x 2.4 + 1.6
            // (up to about 9 m on a 4 x 6 m slab) it reached 2 m past the ice over the open water, a dark wet disc hanging at the ice's height
            float fx = Mathf.Min(R * 2.4f + 1.6f, s.bx1 - s.bx0), fz = Mathf.Min(R * 2.4f + 1.6f, s.bz1 - s.bz0);
            float cx = Mathf.Clamp(s.c.x, s.bx0 + fx * 0.5f, s.bx1 - fx * 0.5f), cz = Mathf.Clamp(s.c.z, s.bz0 + fz * 0.5f, s.bz1 - fz * 0.5f);
            mpb.SetVector(IdK, new Vector4(0f, melt, s.rot, 1f));
            Graphics.DrawMesh(quad, Matrix4x4.TRS(new Vector3(cx, top + 0.015f, cz), Quaternion.identity, new Vector3(fx, 1f, fz)), mat, 0, null, 0, mpb, UnityEngine.Rendering.ShadowCastingMode.Off, false);
            MarksDrawn++;
            for (int i = 0; i < s.spots; i++)
            {
                float edge = Mathf.Clamp01((R - s.spotD[i]) / 0.8f); if (edge <= 0.02f) continue;
                float sz = SootSize * Mathf.Lerp(0.75f, 1.15f, s.seed[i]);
                mpb.SetVector(IdK, new Vector4(soot * edge, melt * 0.5f, s.seed[i] * 7.3f, 1f));
                Graphics.DrawMesh(quad, Matrix4x4.TRS(new Vector3(s.spot[i].x, top + 0.02f, s.spot[i].z), Quaternion.Euler(0f, s.seed[i] * 360f, 0f), new Vector3(sz, 1f, sz)), mat, 0, null, 0, mpb, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                MarksDrawn++;
            }
        }

        bool Ready()
        {
            if (mat) return true;
            if (matFailed) return false;
            var sh = Resources.Load<Shader>(Res + "OzL10FordBurnMark"); if (!sh) sh = Shader.Find("OpenZ/L10FordBurnMark");
            if (!sh || !sh.isSupported) { matFailed = true; Debug.LogWarning("[OpenZ ford burn] shader OpenZ/L10FordBurnMark missing: no soot / meltwater marks"); return false; }
            mat = new Material(sh) { hideFlags = HideFlags.DontSave, name = "L10_FordBurnMark" };
            mat.renderQueue = MarkQueue;   // after the water sheet (2990); fix round after exe 17: BEFORE the blast crack stars (2995), so the cracks read over the soot (was 2996)
            noise = Resources.Load<Texture2D>(Res + "T_Ice_FrostNoise");
            if (noise) mat.SetTexture(IdNoise, noise);
            quad = new Mesh { name = "L10_FordBurnQuad", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 }; quad.RecalculateNormals(); quad.RecalculateBounds();
            mpb = new MaterialPropertyBlock();
            return true;
        }

        /// <summary>Once per slab and match: the burn centre (the rules' target item: where the Pyros aim) and the fire patches, two candidates a
        /// slab tile (seeded per slab), the nearest SpotsPerSlab to the centre.</summary>
        static Slab Build(ZWorld w, int k, float top)
        {
            var sl = w.IceSlabs[k]; var s = new Slab();
            var it = w.IceFordAttackItem(k);
            var c = it != null ? ZGame.PxToWorld(it.CenterX, it.CenterY) : ZGame.PxToWorld(sl.CenterPxX, sl.CenterPxY);
            s.c = new Vector3(c.x, top + 0.04f, c.z);
            var rnd = new System.Random(k * 7919 + 1206);
            s.rot = (float)rnd.NextDouble() * 6.283f;
            int mw = w.Map.width;
            s.key = LoopKey(k);
            // check round: the slab's box in world metres (a tile is 16 px = 2 m; pixel y runs to world -z): the marks and the fire stay on the ice
            int tx0 = int.MaxValue, tx1 = int.MinValue, ty0 = int.MaxValue, ty1 = int.MinValue;
            foreach (int t in sl.Tiles) { int tx = t % mw, ty = t / mw; if (tx < tx0) tx0 = tx; if (tx > tx1) tx1 = tx; if (ty < ty0) ty0 = ty; if (ty > ty1) ty1 = ty; }
            if (tx0 > tx1) { var cc = ZGame.PxToWorld(sl.CenterPxX, sl.CenterPxY); tx0 = tx1 = (int)(cc.x / 2f); ty0 = ty1 = (int)(-cc.z / 2f); }
            s.bx0 = tx0 * 2f; s.bx1 = (tx1 + 1) * 2f; s.bz0 = -(ty1 + 1) * 2f; s.bz1 = -ty0 * 2f;
            float inX = Mathf.Min(0.9f, (s.bx1 - s.bx0) * 0.25f), inZ = Mathf.Min(0.9f, (s.bz1 - s.bz0) * 0.25f);
            int cand = sl.Tiles.Count * 2; var cp = new Vector3[cand]; var cd = new float[cand];
            for (int i = 0; i < cand; i++)
            {
                int t = sl.Tiles[i >> 1], tx = t % mw, ty = t / mw;
                var p = ZGame.PxToWorld(tx * 16 + 8, ty * 16 + 8);
                p.x += ((float)rnd.NextDouble() - 0.5f) * 1.5f; p.z += ((float)rnd.NextDouble() - 0.5f) * 1.5f; p.y = top + 0.04f;
                p.x = Mathf.Clamp(p.x, s.bx0 + inX, s.bx1 - inX); p.z = Mathf.Clamp(p.z, s.bz0 + inZ, s.bz1 - inZ);   // check round: no patch over the edge
                cp[i] = p; cd[i] = new Vector2(p.x - s.c.x, p.z - s.c.z).magnitude;
            }
            System.Array.Sort(cd, cp);
            s.spots = Mathf.Min(SpotsPerSlab, cand);
            for (int i = 0; i < s.spots; i++) { s.spot[i] = cp[i]; s.spotD[i] = cd[i]; s.seed[i] = (float)rnd.NextDouble(); s.maxR = Mathf.Max(s.maxR, cd[i] + 0.4f); }
            if (s.spots > 0) { s.spot[0] = s.c; s.spotD[0] = 0f; }   // the first patch where the flame lands
            return s;
        }

        /// <summary>OpenZPyroFire.Cue (one line there): a Pyro's flame at a ford's target item ends on the ice top (a hit 0.25 m above it, a miss
        /// on it), not on the sunk ground under the water sheet that CombatView's ground height gives there (a miss would vanish under the
        /// sheet, its steam too). Any other target: unchanged.</summary>
        public static void AimOnIce(ZObject t, ref Vector3 p)
        {
            if (!On || t == null || t.Kind != ZKind.MapItem || t.Type != ZWorld.IceFordAttackType || !OzWinter.Fords) return;
            float top = OzL10IceView.IceTop;
            p.y = top + (p.y > top + 0.3f ? 0.25f : 0.06f);
        }

        /// <summary>Look hook / console: one line.</summary>
        public static string Status() =>
            $"[OpenZ ford burn] orders {Orders} shots {Shots} stops {Stops} stage reached {StageReached} scorched {Scorched} burning {SlabsBurning}; last slab {LastSlab} strength {LastStrength} stage {LastStage} heat {LastHeat}; tongues {TonguesDrawn} marks {MarksDrawn} steam {SteamPuffs} loops {Loops} crack stars {CrackStarsMade}";
    }
}

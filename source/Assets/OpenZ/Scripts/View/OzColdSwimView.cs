                                                                                                                                           
                                                                                                                                              
                                                                             
                                                                                                                                              
                                                                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                
                                                                                                                                         
                                                                                                                                             
                                                                                                                                             
                                                                                                                                           
                                                                                                                                             
                                                                                                                                            
                                                                                                                                             
                                                                                                                                            
                                                                                                                                            
                                                                                                                                          
                                                                   
                                                                                                                                       
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    [DefaultExecutionOrder(95)]   // after UnitView 60, OpenZWading 70, WeaponHold 80, OzSnowCaps 90: the robots stand where this frame draws them
    public sealed partial class OzColdSwimView : MonoBehaviour
    {
        public static OzColdSwimView I { get; private set; }

        // ---- the numbers (view only)
        /// <summary>Seconds the ice block takes to grow round the robot, to bob on the water, to sink; how deep it sinks (m); the bob (m, s, deg).</summary>
        public const float GrowSeconds = 0.6f, BobSeconds = 3f, SinkSeconds = 3.6f, SinkDepth = 3.4f, BobAmp = 0.06f, BobPeriod = 1.7f, BobTiltDeg = 3f;
        /// <summary>kit l10_freeze_ice_quality: the sinking's curve (depth = SinkDepth x share^SinkPow: a slow start, then a steady glide), the gentle
        /// tilt it takes (deg, reached at 45 % of the sinking), when the robot inside is hidden (share of the sinking), when the shell starts its
        /// last fade (share), the depth (m) at which the shell has become the water's colour.</summary>
        public const float SinkPow = 1.7f, SinkTiltDeg = 13f, HideAtShare = 0.8f, FadeFromShare = 0.7f, FogDepth = 1.25f;
        /// <summary>kit l10_freeze_ice_quality: the block against the robot (m): extra room round its drawn bounds, the narrowest and widest block
        /// (the widest also at most BlockMaxPerH x its height), how far it reaches under the feet and over the head; the old fixed width as the
        /// fallback when the robot has no renderers.</summary>
        // Fix round after exe 17 (the blocks read as icebergs, 1.68 x 1.80 m, the width cap hit): snug round the robot, pad 0.24 -> 0.12, widest
        // 1.75 -> 1.35 m, over the head 0.14 -> 0.10 m; a part that still sticks out (the gun) gets its own ice sleeve (see SleevePad).
        public static float BlockPad = 0.12f, BlockMinW = 0.95f, BlockMaxW = 1.35f, BlockMaxPerH = 1.0f, BlockUnder = 0.12f, BlockOver = 0.10f;
        public const float BlockWidth = 1.15f, BlockHeightK = 1.08f;
        /// <summary>Fix round after exe 17 (no ripple could be seen at any moment): the RINGS on the water. They are the water's own blast stamps
        /// (OzWaterBlast, through its Lap with this object's own numbers for that one call: the lap's own reach of 0.5 x size, at most 1.8 m, and
        /// slope 0.22 ran its crests out to 1.0 to 1.8 m, i.e. UNDER the 1.7 m block and its slush ring, and as faint as the lake's own small
        /// waves). Now each ring runs well past the block and its chips. Reach m (x the block's width / 1.3, 0.85 .. 1.25), slope of the first
        /// crest (the lake's small waves 0.1 to 0.2, a bullet 0.32, a rocket 0.5 to 0.8), foam 0..1, life s:
        ///   Float*  a faint lap every RingEvery s while it floats (subtle);
        ///   Sink*   one as it starts down;  Under*  one as its top goes under;  Ring2*  a second, wider and softer, Ring2Delay s after that.</summary>
        public static float RingEvery = 1.7f, RingFloatReach = 2.6f, RingFloatSlope = 0.40f, RingFloatFoam = 0.10f, RingFloatLife = 1.9f;
        public static float RingSinkReach = 3.0f, RingSinkSlope = 0.52f, RingSinkFoam = 0.30f, RingSinkLife = 2.2f;
        public static float RingUnderReach = 3.8f, RingUnderSlope = 0.60f, RingUnderFoam = 0.40f, RingUnderLife = 2.6f;
        public static float Ring2Delay = 0.55f, Ring2Reach = 4.6f, Ring2Slope = 0.42f, Ring2Foam = 0.12f, Ring2Life = 2.8f;
        /// <summary>How many of the water's lap places these rings may hold at once (OzWaterBlast keeps 3 for its own laps, at most 8; its
        /// four free places for bullets and landing pieces stay free).</summary>
        public static int RingMaxAlive = 7;
                                                                                                                                                                          
        public static bool RingCalmAlso = true;
        public static float RingCalmPerM = 0.13f;
        public static int RingsCalm;
        /// <summary>Fix round after exe 17: the slush chips are gone (faded) between these shares of the sinking (was 0.1 .. 0.8: they hung on the
        /// water after the block had faded).</summary>
        public static float ChipFadeFrom = 0.05f, ChipFadeTo = 0.55f;
        /// <summary>Fix round after exe 17 (the gun stuck out of the block as a clean un-iced part): an ice sleeve round every rigid part of the
        /// robot (MeshRenderer) that sticks out of the block by more than SleeveOut m: its own bounds + SleevePad m of ice; at most MaxSleeves.</summary>
        public static float SleevePad = 0.08f, SleeveOut = 0.04f;
        public const int MaxSleeves = 3;
        /// <summary>Check round: the least time (s, unscaled) between two freeze cracks / two sinking bubble sounds from this object (a squad freezes
        /// and sinks within a second or two; the rows' own cooldowns are 0.3 to 0.5 s).</summary>
        public const float FreezeSoundGap = 0.9f, BubbleSoundGap = 1.4f;
        static float lastFreezeSound = -10f, lastBubbleSound = -10f;
        /// <summary>The crust on the water round a cold robot: radius from warm to frozen (m), opacity from warm to frozen.</summary>
        public const float CrustR0 = 0.45f, CrustR1 = 1.05f, CrustA0 = 0.25f, CrustA1 = 0.55f;                                                                                    
                                                                                                                                                                  
        public const float CrustFadeSeconds = 0.5f;
        /// <summary>The ice colour (linear) and its see-through share at the block's middle (the old block: the fallback look only).</summary>
        public static readonly Color IceColour = new Color(0.62f, 0.86f, 0.95f, 0.6f), CrustColour = new Color(0.74f, 0.89f, 0.97f, 1f);                                                                                                       

        // ---- checks
        public static int Frozen, CrustsDrawn, BlocksDrawn, Sank;
                                                                                                                                                         
        public static int BlocksMade, BlocksSunk, LapsAsked;
        /// <summary>Fix round after exe 17: rings that took a place in the water / were left out (no free place); ice sleeves made.</summary>
        public static int RingsDrawn, RingsLeftOut, SleevesMade;
        public static string BootLine = "", BlockLine = "";

        sealed class Body
        {
            public UnitView v; public ZObject o; public float t, h; public Vector3 from; public Quaternion rot; public uint seed; public bool sinkFx;
            // kit l10_freeze_ice_quality
            public int variant; public Vector3 size, centre; public float bottom, crustA, nextLap; public Vector3 tiltAxis; public float yawJ;
            public bool hidden, viewGone, underFx;
            // fix round after exe 17: the ice sleeves (in the robot's own frame at the freeze: rotation only, metres), the second ring's time
            public readonly Matrix4x4[] sleeves = new Matrix4x4[MaxSleeves]; public int sleeveN; public float ring2At;
        }
        readonly List<Body> bodies = new List<Body>(), freeBodies = new List<Body>();
        static Mesh blockMesh, crustMesh;
        static Material iceMat;
        static Shader iceShader;
        MaterialPropertyBlock mpb;
        ZGame game; bool booted, blockLogged;
        static readonly int ColourId = Shader.PropertyToID("_IceColor"), BaseColourId = Shader.PropertyToID("_BaseColor"), WaterYId = Shader.PropertyToID("_WaterY"), CrustId = Shader.PropertyToID("_Crust");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded; }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (I) return;
            if (!ZGame.I && !FindFirstObjectByType<ZGame>()) return;
            new GameObject("OzColdSwimView").AddComponent<OzColdSwimView>();
        }

        void Awake() { if (I && I != this) { Destroy(gameObject); return; } I = this; mpb = new MaterialPropertyBlock(); }
        void OnDestroy() { if (I == this) I = null; }

        /// <summary>CombatView.Death, a robot of ZObject.ColdFrozen: its frozen death here. False = the usual death.</summary>
        public static bool TakesDeath(UnitView v)
        {
            if (!I || !v || v.Obj == null || !v.Obj.ColdFrozen) return false;
            float crust = v.ColdCrustFade;                                                  // read before the death state changes anything
            if (!v.ColdFreezeBegin()) return false;
            I.Take(v, crust);
            return true;
        }

        void Take(UnitView v, float crustFade)
        {
            Body b; if (freeBodies.Count > 0) { b = freeBodies[freeBodies.Count - 1]; freeBodies.RemoveAt(freeBodies.Count - 1); } else b = new Body();
            b.v = v; b.o = v.Obj; b.t = 0f; b.h = v.ColdBodyHeight; b.from = v.transform.position; b.rot = v.transform.rotation;
            b.seed = (uint)(v.Obj.Id * 2654435761u) | 1u; b.sinkFx = false;
            b.hidden = false; b.viewGone = false; b.underFx = false; b.sleeveN = 0; b.ring2At = -1f;
            b.nextLap = GrowSeconds + 0.3f + 0.7f * ((b.seed >> 3) & 255u) / 255f;                 // check round: seeded, so a squad's laps do not come in step
            b.variant = (int)((b.seed >> 5) % (uint)BlockVariations);
            b.crustA = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(crustFade)) * CrustA1;
            float ax = ((b.seed >> 12) & 1023u) / 1023f * Mathf.PI * 2f;
            b.tiltAxis = new Vector3(Mathf.Cos(ax), 0f, Mathf.Sin(ax));
            b.yawJ = (((b.seed >> 22) & 255u) / 255f - 0.5f) * 24f;                          // +-12 deg off the robot's own heading
            FitBlock(b);
            bodies.Add(b); Frozen++; BlocksMade++;
            var p = SurfaceAt(b.from, b.from.y + b.h * 0.43f);
            var ad = AudioDirector.I;
            // check round: a squad freezes within a second or two: at most one freeze crack per FreezeSoundGap s from this object (on top of the
            // row's own cooldown), its pitch by the robot (1.08 .. 1.3), so the cracks of a squad never come as one sound repeated
            float now = Time.unscaledTime;
            if (ad && WreckFx.OnScreen(p, 0.3f) && now - lastFreezeSound >= FreezeSoundGap)
            {
                float pm = 1.08f + 0.22f * ((b.seed >> 14) & 255u) / 255f;
                bool played = false;
                if (AudioDirector.Has("l10_ice_ping")) played = ad.Play("l10_ice_ping", p, -1, 0.9f, pm);   // the ice closing round him (the ford's own crack ping, higher)
                else if (AudioDirector.Has("l10_ice_clink")) played = ad.Play("l10_ice_clink", p, -1, 0.9f, pm * 0.92f);
                if (played) lastFreezeSound = now;
            }
            var fx = OpenZFxPlayer.I; if (fx && WreckFx.OnScreen(p, 0.3f)) fx.Droplets(p, 0.6f, 10);
            if (!blockLogged) { blockLogged = true; EnsureAssets(); LogFirstBlock(b); }
        }

        static readonly List<Renderer> fitList = new List<Renderer>(32);

        /// <summary>The block round this robot: its drawn bounds in its own frame (once, at the freeze), padded and clamped; a robot with no
        /// renderers gets the old fixed size.</summary>
        void FitBlock(Body b)
        {
            // check round: metres in the robot's own turn (rotation only): InverseTransformPoint divided by the robot's scale (OzRobotScale 0.6 to
            // 1, prefab scale), so a smaller robot got a block too big. Flat renderers (a ring, a decal, a shadow quad: under 6 cm high) and parts
            // more than 2.5 m from the robot are not the robot's body and are left out of the fit.
            var tr = b.v.transform; bool any = false; Vector3 mn = Vector3.zero, mx = Vector3.zero;
            var inv = Quaternion.Inverse(tr.rotation); var org = tr.position;
            fitList.Clear(); b.v.GetComponentsInChildren(false, fitList);
            for (int r = 0; r < fitList.Count; r++)
            {
                var rd = fitList[r];
                if (!rd || !rd.enabled || rd is ParticleSystemRenderer || rd is TrailRenderer || rd is LineRenderer) continue;
                var wb = rd.bounds; var c = wb.center; var e = wb.extents;
                if (e.y < 0.03f || (c - org).sqrMagnitude > 2.5f * 2.5f) continue;
                for (int k = 0; k < 8; k++)
                {
                    var lp = inv * (c + new Vector3((k & 1) == 0 ? -e.x : e.x, (k & 2) == 0 ? -e.y : e.y, (k & 4) == 0 ? -e.z : e.z) - org);
                    if (!any) { mn = mx = lp; any = true; } else { mn = Vector3.Min(mn, lp); mx = Vector3.Max(mx, lp); }
                }
            }
            float hgt = Mathf.Max(0.9f, b.h * BlockHeightK);
            if (!any)
            {
                fitList.Clear();
                b.size = new Vector3(BlockWidth, hgt, BlockWidth); b.centre = Vector3.zero; b.bottom = -0.04f; return;
            }
            float top = Mathf.Min(mx.y, b.h + 0.2f) + BlockOver, bot = Mathf.Max(mn.y, -0.6f) - BlockUnder;
            hgt = Mathf.Clamp(top - bot, 0.9f, 3.2f);
            float wMax = Mathf.Max(BlockMinW, Mathf.Min(BlockMaxW, hgt * BlockMaxPerH));
            float w = Mathf.Clamp(mx.x - mn.x + BlockPad, BlockMinW, wMax), d = Mathf.Clamp(mx.z - mn.z + BlockPad, BlockMinW, wMax);
            float sq = Mathf.Max(w, d) * 0.82f; w = Mathf.Max(w, sq); d = Mathf.Max(d, sq);  // a chunk, never a thin slab
            w *= 0.96f + 0.08f * ((b.seed >> 8) & 255u) / 255f; d *= 0.96f + 0.08f * ((b.seed >> 16) & 255u) / 255f;
            b.size = new Vector3(w, hgt, d);
            b.centre = new Vector3(Mathf.Clamp((mn.x + mx.x) * 0.5f, -0.25f, 0.25f) * 0.6f, 0f, Mathf.Clamp((mn.z + mx.z) * 0.5f, -0.25f, 0.25f) * 0.6f);
            b.bottom = bot;

            // fix round after exe 17 (the gun stuck out of the block, b02 4.6 s): every rigid part (MeshRenderer: the gun, a tool) that still
            // reaches out of the block gets an ice sleeve: its own mesh bounds + SleevePad m, kept in the robot's frame at the freeze (rotation
            // only, metres), so it bobs, leans and sinks with the robot. The block's outline is taken at 80 % (its corners are cut).
            b.sleeveN = 0;
            var frameInv = Matrix4x4.TRS(org, tr.rotation, Vector3.one).inverse;
            float hx = w * 0.5f * 0.8f, hz = d * 0.5f * 0.8f, yTop = bot + hgt * 0.92f, yBot = bot;
            for (int r = 0; r < fitList.Count && b.sleeveN < MaxSleeves; r++)
            {
                var rd = fitList[r] as MeshRenderer;
                if (!rd || !rd.enabled) continue;
                var we = rd.bounds.extents;
                if (we.y < 0.03f || we.x > 1.2f || we.z > 1.2f) continue;                  // a flat ring, a decal, a shadow quad: not a part of the robot
                var mf = rd.GetComponent<MeshFilter>(); var mesh = mf ? mf.sharedMesh : null;
                if (!mesh) continue;
                var mbd = mesh.bounds; var l2w = rd.localToWorldMatrix; float outMax = -1f; bool far = false;
                for (int k = 0; k < 8; k++)
                {
                    var wp = l2w.MultiplyPoint3x4(mbd.center + new Vector3((k & 1) == 0 ? -mbd.extents.x : mbd.extents.x, (k & 2) == 0 ? -mbd.extents.y : mbd.extents.y, (k & 4) == 0 ? -mbd.extents.z : mbd.extents.z));
                    var lp = inv * (wp - org);
                    if (lp.sqrMagnitude > 2.5f * 2.5f) { far = true; break; }
                    if (lp.y < yBot) continue;                                                  // deep under the water: never seen
                    outMax = Mathf.Max(outMax, Mathf.Abs(lp.x - b.centre.x) - hx, Mathf.Abs(lp.z - b.centre.z) - hz, lp.y - yTop);
                }
                if (far || outMax < SleeveOut) continue;
                var ls = rd.transform.lossyScale;
                var pad = new Vector3(SleevePad / Mathf.Max(0.01f, Mathf.Abs(ls.x)), SleevePad / Mathf.Max(0.01f, Mathf.Abs(ls.y)), SleevePad / Mathf.Max(0.01f, Mathf.Abs(ls.z)));
                var sz = mbd.size + pad * 2f;
                // the chunk mesh stands on its bottom middle (y 0..1): its box from the part's lowest point
                b.sleeves[b.sleeveN++] = frameInv * l2w * Matrix4x4.TRS(mbd.center - new Vector3(0f, sz.y * 0.5f, 0f), Quaternion.identity, sz);
                SleevesMade++;
            }
            fitList.Clear();
        }

        void LogFirstBlock(Body b)
        {
            BlockLine = "[OpenZ] cold ice block (kit l10_freeze_ice_quality): first block of the match: " + BlockVariations + " seeded variations, material "
                + (blockMat ? blockMat.name + ", shader " + blockMat.shader.name : "none (old block: " + (iceMat ? iceMat.shader.name : "no shader") + ")")
                + ", textures " + TexturesFound + " of 4, block " + b.size.x.ToString("F2") + " x " + b.size.y.ToString("F2") + " x " + b.size.z.ToString("F2") + " m (robot height " + b.h.ToString("F2") + " m)";
            Debug.Log(BlockLine);
        }

        void Start() { game = ZGame.I; }

        void BootLog(ZWorld w)
        {
            booted = true;
            BootLine = "[OpenZ] cold water (N41, kit l10_robot_freeze): " + (w.ColdSwimLive
                ? "ON on " + game.level + ": a robot swimming in open water freezes after " + (OzColdSwim.FullTicks / 100) + " s (drains x" + OzColdSwim.DrainPerTick + " out of it), " + w.ColdWaterTiles + " open-water tiles weigh x" + OzColdSwim.OpenWaterPathMul + " for robot routes"
                : (w.ColdWaterMap ? "off on " + game.level + " (switch OzColdSwim.On false: 'Zod exact' or OzColdSwim.Game)" : "not a snow map (" + game.level + ")"));
            Debug.Log(BootLine);
        }

        static void EnsureAssets()
        {
            if (!iceShader) { iceShader = Resources.Load<Shader>("OpenZ/FX/Winter/Ice/OzColdIce"); if (!iceShader) iceShader = Shader.Find("OpenZ/ColdIce"); }
            if (!iceMat)
            {
                if (iceShader) iceMat = new Material(iceShader) { name = "OzColdIce", hideFlags = HideFlags.DontSave };
                else
                {   // fallback: the opaque pale ice of the slab sides (OzL10IceView.MakeMaterials)
                    Debug.LogWarning("[OpenZ] cold water: ice shader missing, opaque ice");
                    iceMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "OzColdIceOpaque", hideFlags = HideFlags.DontSave };
                    iceMat.SetColor("_BaseColor", new Color(0.62f, 0.86f, 0.92f)); iceMat.SetFloat("_Smoothness", 0.85f);
                }
            }
            if (!blockMesh) blockMesh = MakeBlock();
            if (!crustMesh) crustMesh = MakeCrust();
            EnsureBlockAssets();
        }

        void LateUpdate()
        {
            if (game == null) game = ZGame.I;
            if (game == null || game.World == null) return;
            var w = game.World;
            if (!booted) BootLog(w);
            if (!w.ColdSwimLive && bodies.Count == 0) return;
            EnsureAssets();
            CrustsDrawn = 0; BlocksDrawn = 0;
            float dt = Time.deltaTime;
            if (w.ColdSwimLive) DrawCrusts(w, dt);
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                var b = bodies[i];
                // kit l10_freeze_ice_quality: a view taken away early (not by this object) no longer ends the look: the block finishes its
                // sinking and fade on its own copy of the place
                if (!b.hidden && !b.viewGone && (!b.v || !b.v.gameObject.activeInHierarchy)) b.viewGone = true;
                b.t += dt;
                if (Step(b))
                {
                    if (!b.hidden && !b.viewGone && b.v) b.v.Hide();
                    Sank++; BlocksSunk++; Drop(i);
                }
            }
        }

        void Drop(int i) { var b = bodies[i]; b.v = null; b.o = null; bodies.RemoveAt(i); freeBodies.Add(b); }

        /// <summary>One frame of a frozen body: grow, bob, sink. True when it is gone under and faded out.</summary>
        bool Step(Body b)
        {
            float tg = Mathf.Clamp01(b.t / GrowSeconds), grow = Mathf.SmoothStep(0f, 1f, tg);
            float tb = b.t - GrowSeconds, ts = tb - BobSeconds;
            float u = ts > 0f ? Mathf.Clamp01(ts / SinkSeconds) : 0f;
            float k = Mathf.Max(0f, tb) * (Mathf.PI * 2f / BobPeriod) + (b.seed & 255u) * 0.0245f;
            float calm = ts > 0f ? Mathf.Clamp01(1f - ts / 0.9f) : 1f;                    // the bob calms as it goes down
            float y = BobAmp * Mathf.Sin(k) * grow * calm;
            float sink = SinkDepth * Mathf.Pow(u, SinkPow);                                // a slow start, then a steady glide
            var bob = Quaternion.Euler(BobTiltDeg * Mathf.Sin(k * 0.7f + 1.3f) * grow * calm, 2.2f * Mathf.Sin(k * 0.31f + b.yawJ) * grow, BobTiltDeg * Mathf.Cos(k * 0.55f) * grow * calm);
            var lean = Quaternion.AngleAxis(SinkTiltDeg * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.45f)), b.tiltAxis);
            var tilt = lean * bob;
            var pos = b.from + new Vector3(0f, y - sink, 0f);
            if (!b.hidden && !b.viewGone) b.v.transform.SetPositionAndRotation(pos, tilt * b.rot);
            if (!b.hidden && !b.viewGone && u >= HideAtShare) { b.v.Hide(); b.hidden = true; }   // deep under the darkened shell and the water

            var surf = SurfaceAt(b.from, b.from.y + b.h * 0.43f);
            bool seen = !(b.o != null && OzFogOfWar.Covers(b.o)) && WreckFx.OnScreen(surf, 0.3f);
            // the water: a faint lap while it floats, one as it starts down, a wider one as its top goes under (the water's own ripple)
            // fix round after exe 17: rings that run well past the block and its chips (see RingFloatReach); sized a little by the block
            float rk = Mathf.Clamp(b.size.x / 1.3f, 0.85f, 1.25f);
            if (ts <= 0f && b.t >= b.nextLap) { b.nextLap = b.t + RingEvery; if (seen) Ring(surf, RingFloatReach * rk, RingFloatSlope, RingFloatFoam, RingFloatLife, false); }
            if (ts > 0f && !b.sinkFx)
            {
                b.sinkFx = true;
                var fx = OpenZFxPlayer.I;
                if (seen) { Ring(surf, RingSinkReach * rk, RingSinkSlope, RingSinkFoam, RingSinkLife, true); if (fx) fx.Droplets(surf, 0.35f, 5); }
                // check round: the bubbles row has ONE clip: at most one per BubbleSoundGap s from this object, its pitch by the robot (1.0 .. 1.3)
                var ad = AudioDirector.I; float now = Time.unscaledTime;
                if (ad && seen && now - lastBubbleSound >= BubbleSoundGap && AudioDirector.Has("l10_ice_bubbles")
                    && ad.Play("l10_ice_bubbles", surf, -1, 0.55f, 1.0f + 0.3f * ((b.seed >> 18) & 255u) / 255f)) lastBubbleSound = now;
            }
            if (ts > 0f && !b.underFx && b.from.y + b.bottom + b.size.y - sink < surf.y - 0.05f)
            {
                b.underFx = true;
                if (seen) Ring(surf, RingUnderReach * rk, RingUnderSlope, RingUnderFoam, RingUnderLife, true);
                b.ring2At = b.t + Ring2Delay;
            }
            if (b.ring2At > 0f && b.t >= b.ring2At)
            {   // the second, wider and softer ring after the top went under
                b.ring2At = -1f;
                if (seen) Ring(surf, Ring2Reach * rk, Ring2Slope, Ring2Foam, Ring2Life, false);
            }
            bool done = ts >= SinkSeconds;
            if (!WreckFx.OnScreen(surf, 0.5f)) return done;                                // well off screen: nothing to draw
            if (b.o != null && OzFogOfWar.Covers(b.o)) return done;

            float fade = Mathf.Lerp(0.35f, 1f, grow) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeFromShare, 1f, u)));
            var rotB = tilt * b.rot * Quaternion.Euler(0f, b.yawJ, 0f);
            if (blockMat)
            {
                // the block rises out of its crust: the bottom and the top grow from the waterline
                float wy = surf.y, fy = b.from.y + b.bottom, ty = b.from.y + b.bottom + b.size.y;
                float by = Mathf.Lerp(wy - 0.04f, fy, grow), hy = Mathf.Lerp(wy + 0.06f, ty, grow);
                var sz = new Vector3(b.size.x * Mathf.Lerp(0.82f, 1f, grow), Mathf.Max(0.05f, hy - by), b.size.z * Mathf.Lerp(0.82f, 1f, grow));
                var bottomAt = new Vector3(0f, by - b.from.y, 0f) + b.centre;              // in the robot's own frame, which bobs, tilts and sinks with it
                var m = Matrix4x4.TRS(pos + tilt * (b.rot * bottomAt), rotB, sz);
                DrawBlock(chunkMeshes[b.variant], m, wy, fade, b.seed, 0f, 0f, 0f);
                // fix round after exe 17: the ice sleeves round the parts that stick out (the gun), riding with the robot
                if (b.sleeveN > 0)
                {
                    var frame = Matrix4x4.TRS(pos, tilt * b.rot, Vector3.one);
                    for (int s = 0; s < b.sleeveN; s++)
                        DrawBlock(chunkMeshes[(b.variant + 1 + s) % BlockVariations], frame * b.sleeves[s], wy, fade * grow, b.seed + 31u * (uint)(s + 1), 0f, 0f, 0f);
                }
                // the slush chips round it, riding the water; they drift apart and melt into it as it goes down (fix round: gone by ChipFadeTo)
                float spread = 1f + 0.35f * u, cf = grow * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ChipFadeFrom, ChipFadeTo, u)));
                if (cf > 0.01f)
                {
                    var mc = Matrix4x4.TRS(new Vector3(b.from.x, wy + 0.004f + y * 0.35f, b.from.z), Quaternion.Euler(0f, (b.seed % 360u) + 8f * u, 0f), new Vector3(b.size.x * spread, 1f, b.size.z * spread));
                    DrawBlock(slushMeshes[b.variant % slushMeshes.Length], mc, wy, cf, b.seed + 7u, 0f, 0f, 0f);
                }
                // bubbles rising from it to the surface while it goes down
                if (u > 0.02f && u < 1f)
                {
                    var mb = Matrix4x4.TRS(new Vector3(b.from.x, wy, b.from.z), Quaternion.Euler(0f, b.seed % 360u, 0f), Vector3.one);   // metres: the bubbles rise within ~0.5 m of its middle
                    DrawBlock(bubbleMesh, mb, wy, Mathf.SmoothStep(0f, 1f, u / 0.1f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, u))), b.seed, 1f, ts, Mathf.Min(sink + 0.5f, 2.4f));
                }
            }
            else
            {   // the old block (the new shader missing): as before
                float wdt = BlockWidth * (0.92f + 0.16f * ((b.seed >> 8) & 255u) / 255f), hgt = b.h * BlockHeightK;
                var size = new Vector3(wdt, hgt, wdt * (0.92f + 0.16f * ((b.seed >> 16) & 255u) / 255f)) * Mathf.Lerp(0.6f, 1f, grow);
                var m = Matrix4x4.TRS(pos + tilt * b.rot * new Vector3(0f, hgt * 0.5f - 0.04f, 0f), tilt * b.rot * Quaternion.Euler(0f, (b.seed & 63u) * 1.4f, 0f), size);
                var c = IceColour; c.a *= grow * fade;
                Draw(blockMesh, m, c, surf.y, 0f);
            }
            // its crust stays on the water round it (no pop from the swimming crust), widening a little and fading as it goes down
            float ca = b.crustA * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.55f, u)));
            if (ca > 0.003f)
            {
                float r = CrustR1 * (1f + 0.25f * u);
                var mcr = Matrix4x4.TRS(new Vector3(b.from.x, surf.y + 0.015f, b.from.z), Quaternion.Euler(0f, (b.o != null ? b.o.Id * 47 : 0) % 360, 0f), new Vector3(r, 1f, r));
                var cc = CrustColour; cc.a = ca;
                Draw(crustMesh, mcr, cc, -100000f, 1f);
            }
            BlocksDrawn++;
            return done;
        }

        /// <summary>Fix round after exe 17: a ring on the water = one of the water's own lap stamps (OzWaterBlast.Lap: broken crests in the
        /// water's slope, its own light and glints, never a pale line), with THIS object's reach (m), crest slope, foam and life for this one
        /// call: OzWaterBlast's lap numbers are set for the call and put back at once (every other caller keeps its own). Switched off there:
        /// one small calm ring instead (as before).</summary>
        static void Ring(Vector3 at, float reachM, float slope, float foam, float life, bool calmRingFallback)
        {
            LapsAsked++;
            float k0 = OzWaterBlast.LapReachPerM, k1 = OzWaterBlast.LapReachMin, k2 = OzWaterBlast.LapReachMax, k3 = OzWaterBlast.LapLife, k4 = OzWaterBlast.LapSlope, k5 = OzWaterBlast.LapFoam;
            int k6 = OzWaterBlast.LapMaxAlive, before = OzWaterBlast.RestLaps; bool on;
            try
            {
                OzWaterBlast.LapReachPerM = 1f; OzWaterBlast.LapReachMin = reachM; OzWaterBlast.LapReachMax = reachM;
                OzWaterBlast.LapLife = life; OzWaterBlast.LapSlope = slope; OzWaterBlast.LapFoam = foam;
                OzWaterBlast.LapMaxAlive = Mathf.Clamp(RingMaxAlive, k6, 8);
                on = OzWaterBlast.Lap(at, reachM);
            }
            finally
            {
                OzWaterBlast.LapReachPerM = k0; OzWaterBlast.LapReachMin = k1; OzWaterBlast.LapReachMax = k2; OzWaterBlast.LapLife = k3; OzWaterBlast.LapSlope = k4; OzWaterBlast.LapFoam = k5;
                OzWaterBlast.LapMaxAlive = k6;
            }
            if (on) { if (OzWaterBlast.RestLaps > before) RingsDrawn++; else RingsLeftOut++; }
                                                                                                                                   
                                                                                                                                      
                                                                                                                                         
            var fx = OpenZFxPlayer.I;
            if (fx && calmRingFallback && (RingCalmAlso || !on)) { fx.RippleCalm(at, Mathf.Clamp(reachM * RingCalmPerM, 0.2f, 0.75f)); RingsCalm++; }
        }

        void DrawCrusts(ZWorld w, float dt)
        {
            float step = dt / CrustFadeSeconds;
            foreach (var v in game.LiveViewValues)
            {
                if (!v || !v.isActiveAndEnabled || v.Obj == null || v.Obj.Kind != ZKind.Robot || v.Dying) continue;
                if (v.Obj.ColdTicks <= 0) { v.ColdCrustFade = 0f; continue; }
                                                                                                                                                  
                // crust fades out in CrustFadeSeconds instead of following it up the shore at the water's height
                bool wet = w.ColdWetTile(v.Obj.CenterX >> 4, v.Obj.CenterY >> 4);
                v.ColdCrustFade = Mathf.MoveTowards(v.ColdCrustFade, wet ? 1f : 0f, step);
                if (v.ColdCrustFade <= 0.001f) continue;
                if (OzFogOfWar.Covers(v.Obj) || !WreckFx.OnScreen(v.transform.position, 1.5f)) continue;
                var p = v.transform.position;
                float wy = SurfaceY(p.x, p.z); if (float.IsInfinity(wy) || float.IsNaN(wy)) continue;
                float s = (float)v.Obj.ColdShare, r = Mathf.Lerp(CrustR0, CrustR1, s);
                var m = Matrix4x4.TRS(new Vector3(p.x, wy + 0.015f, p.z), Quaternion.Euler(0f, (v.Obj.Id * 47) % 360, 0f), new Vector3(r, 1f, r));
                var c = CrustColour; c.a = Mathf.Lerp(CrustA0, CrustA1, s) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s * 6f)) * Mathf.SmoothStep(0f, 1f, v.ColdCrustFade);
                Draw(crustMesh, m, c, -100000f, 1f);
                CrustsDrawn++;
            }
        }

        void Draw(Mesh mesh, Matrix4x4 m, Color c, float waterY, float crust)
        {
            mpb.Clear();
            mpb.SetColor(ColourId, c); mpb.SetColor(BaseColourId, c); mpb.SetFloat(WaterYId, waterY); mpb.SetFloat(CrustId, crust);
            var rp = new RenderParams(iceMat) { matProps = mpb, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = 0 };
            Graphics.RenderMesh(rp, mesh, 0, m);
        }

        float SurfaceY(float x, float z)
        {
            float flat = OpenZWading.I ? OpenZWading.I.WaterY : float.NegativeInfinity;
            return game != null && OzWaterLevel.Has(game.level) ? OzWaterLevel.At(game.level, x, z, flat) : flat;
        }

        Vector3 SurfaceAt(Vector3 p, float fallbackY) { float y = SurfaceY(p.x, p.z); return new Vector3(p.x, float.IsInfinity(y) || float.IsNaN(y) ? fallbackY : y, p.z); }

        // ---- the meshes (made once)
        /// <summary>A rough ice block, unit size (-0.5..0.5), its corners pushed in and out a little, every face flat (own normals). The fallback
        /// look when OpenZ/ColdIceBlock is missing.</summary>
        static Mesh MakeBlock()
        {
            var c = new Vector3[8]; uint h = 0x9E3779B9u;
            float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFF) / 65535f - 0.5f; }
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f);
                c[i] = new Vector3(p.x * (1f + 0.14f * R()), p.y * (1f + (p.y > 0 ? 0.1f * R() : 0f)), p.z * (1f + 0.14f * R())) + new Vector3(0.05f * R(), 0f, 0.05f * R());
            }
            int[][] faces = { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } };
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
            foreach (var f in faces)
            {
                // two triangles per face, each with its own flat normal (a little faceting on the rough faces)
                int[][] ts = { new[] { f[0], f[1], f[2] }, new[] { f[0], f[2], f[3] } };
                foreach (var t in ts)
                {
                    var n = Vector3.Cross(c[t[1]] - c[t[0]], c[t[2]] - c[t[0]]).normalized;
                    for (int k = 0; k < 3; k++) { tris.Add(verts.Count); verts.Add(c[t[k]]); norms.Add(n); }
                }
            }
            var m = new Mesh { name = "OzColdIceBlock", hideFlags = HideFlags.DontSave };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat crust, radius 1 at most, its edge ragged (16 points), facing up.</summary>
        static Mesh MakeCrust()
        {
            const int n = 16; var verts = new Vector3[n + 1]; var norms = new Vector3[n + 1]; var tris = new int[n * 3]; uint h = 0x85EBCA6Bu;
            float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFF) / 65535f; }
            verts[0] = Vector3.zero; norms[0] = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, r = 0.72f + 0.28f * R();
                verts[i + 1] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); norms[i + 1] = Vector3.up;
                tris[i * 3] = 0; tris[i * 3 + 1] = 1 + (i + 1) % n; tris[i * 3 + 2] = 1 + i;
            }
            var m = new Mesh { name = "OzColdIceCrust", hideFlags = HideFlags.DontSave };
            m.vertices = verts; m.normals = norms; m.triangles = tris; m.RecalculateBounds();
            return m;
        }
    }
}

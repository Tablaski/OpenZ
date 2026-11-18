// OpenZ (GPL-3.0) - version 1.6, kit xmas16_trees (player request, 3 Dec): on 24, 25 and 31 December and on 1 January of any year the
// pines of every snow-biome level carry a few ornament balls and small warm lights.
//
// WHEN: the player's local date, read once when a level starts (IsXmasDate, a pure function of a date). WHERE: every level of the snow
// biome, by the biome (OzFogBiomeLooks.BiomeOf(level, the map's planet) == Arctic: today level 10), never by a level id; a later snow
// level gets it with no new code as long as its pines are the models of the spot table. The launch argument -ozxmas 1 / -ozxmas 0
// forces it on or off in any build (the editor: the static field Force). No menu row, no text for players.
//
// THE LOOK: per pine a handful of glass balls in four classic colours (red, gold, silver, blue) with a small brass cap, and about twice
// as many small warm bulbs. The balls are lit by the scene's own light like every other object (Shaders/OzXmasBall.shader: main light,
// its shadow, the sky's ambient, the lamps; no emission, no rim, no sky reflection: they cannot glow at night). The bulbs
// (Shaders/OzXmasBulb.shader + the soft halo of OzXmasGlow.shader) are faint by day, come on through the dusk and burn through the night
// (the level's own clock, NightGrade.TimeOfDay); each one breathes slowly on its own phase and at its own speed (BlinkSeconds, BlinkDepth:
// never off, never in step).
//
// WHERE ON THE TREE: on the model's own surface. OzXmas.Spots.cs holds, per pine model, the points of the green needle skirts that face
// outward and stand in open sight (baked from the mesh and its picture). Each tree takes its own fixed choice of them from its place on
// the map (the same every start), spaced apart, sized with the model and the tree's own scale.
//
// HOW IT IS DRAWN: view only. No rule reads this file and nothing is written into the rules (Scripts/Sim untouched; no effect on units,
// paths, replays or a network match). Three instanced draws for the whole map (balls, bulbs, halos: Graphics.RenderMeshInstanced), on
// the pines' own layer, so every camera that draws the pines draws them (the strategy camera, the first-person view, the briefing film).
// No object is added under a pine and no pine renderer, material or transform is touched. Each ornament follows its tree's own
// transform (the sway after a shake); a pine that is destroyed, falls, burns, sinks or is switched off loses all of them in the same
// frame. Nothing is allocated after the level start. No real light source. No texture.
//
// Switch: OzXmas.On (false at start = no object is made, 1.6's path before this kit exactly).
using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    [DefaultExecutionOrder(95)]   // after OzL10Life's sway and fall of this frame (Update) and the unit views
    public sealed partial class OzXmas : MonoBehaviour
    {
        /// <summary>The one switch.</summary>
        public static bool On = true;
        /// <summary>-1 = the real date decides; 0 = never; 1 = always. Launch argument -ozxmas 0|1 (any build); in the editor set this field
        /// before the level starts.</summary>
        public static int Force = -1;

        // ---- the numbers (plain statics; read at the level start, the light numbers every frame)
        /// <summary>Balls and bulbs per metre of the model's height (a big pine is 8 to 9 m: 10 or 11 balls, 21 to 24 bulbs; a small one
        /// 4.4 m: 6 and 12). About a third of them face the strategy camera at a time.</summary>
        public static float BallsPerMetre = 1.25f, LightsPerMetre = 2.7f;
        /// <summary>Radius (m, model space) = base + per metre of model height: balls 0.19 m on a big pine, 0.13 m on a small one.</summary>
        public static float BallRadiusBase = 0.07f, BallRadiusPerMetre = 0.015f, BulbRadiusBase = 0.034f, BulbRadiusPerMetre = 0.004f;
        /// <summary>The least distance between two balls / two bulbs of one tree, as a share of the model's height.</summary>
        public static float BallGapK = 0.15f, BulbGapK = 0.075f;
        /// <summary>The breathing: seconds per breath of the middle bulb (each bulb runs at 0.8 to 1.25 of that speed: 3.2 to 5 s) and its
        /// depth (brightness 1 - depth .. 1 + depth of its mean; a slower second wave is inside the depth). On screen the bulb's core
        /// and near halo swing far less than the light itself (the picture's tone curve): at depth 0.26 the lowest value on screen was
        /// 0.79 to 0.90 of the highest (measured on a frame burst), too faint to be noticed.</summary>
        public static float BlinkSeconds = 4.0f, BlinkDepth = 0.38f;
        /// <summary>The bulb's own brightness at night and by day (x its colour), and the halo's at night and by day.</summary>
        public static float BulbNight = 2.2f, BulbDay = 1.1f, GlowNight = 0.70f, GlowDay = 0.05f;
        /// <summary>A bulb is never drawn smaller than this radius on screen (pixels of a 1080-line frame); a smaller one is drawn at this
        /// size and dimmed by the same share: a far tree keeps steady points, no twinkle of sub-pixel dots while the camera moves.</summary>
        public static float BulbMinPixels = 0.75f;
        /// <summary>The halo: its radius in bulb radii, its least radius on screen (pixels of a 1080-line frame), how far it is drawn toward the
        /// camera (bulb radii: so the needles round the bulb do not cut it).</summary>
        public static float GlowRadiusK = 6.5f, GlowMinPixels = 1.6f, GlowTowardCamK = 2.5f;
        /// <summary>When the lights burn, on the level's own clock (DayNight's time of day, 0 noon .. 0.42 sunset .. 0.9 dawn; the night grade
        /// comes up over 0.40-0.52): they come on through the dusk, a little before the night, and go out through the dawn.</summary>
        public static float LightsOnFrom = 0.30f, LightsOnFull = 0.44f, LightsOffFrom = 0.86f, LightsOffGone = 0.94f;
        /// <summary>0 by day .. 1 with the lights fully on, from a clock value.</summary>
        public static float Lit(float tod) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LightsOnFrom, LightsOnFull, tod)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LightsOffFrom, LightsOffGone, tod)));
        public static float LitNow;
        /// <summary>The fog of war: a bulb's light is a few times brighter than the snow, so the little of the picture that the cloud lets
        /// through would still show it. The lights of a pine in ground the player has not explored are dimmed out with the reveal map
        /// (the same map that draws the cloud; they come up as the cloud opens). The balls need nothing: the cloud covers them like the tree.</summary>
        public static bool FogDim = true;
        /// <summary>Checks and tuning in Play: lay every tree out again on the next frame (the counts and colours are read at the level start).</summary>
        public static bool Redo;

        // ---- checks
        public static bool ActiveNow; public static int Trees, TreesShown, Balls, Lights, DrawCalls, Rebuilds, PinesWithoutTable;
        public static string LastWhy = "";
        public static string Report() => "xmas " + (On ? "on" : "OFF") + " (" + LastWhy + "): trees " + Trees + " (shown " + TreesShown + "), balls " + Balls + ", lights " + Lights
            + ", draw calls " + DrawCalls + ", rebuilds " + Rebuilds;

        public const string BallMatRes = "OpenZ/FX/Winter/Xmas/M_XmasBall", BulbMatRes = "OpenZ/FX/Winter/Xmas/M_XmasBulb", GlowMatRes = "OpenZ/FX/Winter/Xmas/M_XmasGlow";

        // ------------------------------------------------------------------ the date
        /// <summary>24, 25 and 31 December and 1 January of any year.</summary>
        public static bool IsXmasDate(DateTime d) => (d.Month == 12 && (d.Day == 24 || d.Day == 25 || d.Day == 31)) || (d.Month == 1 && d.Day == 1);

        /// <summary>The small test of the date rule: the four days in three years (a leap year among them) and the days beside them.</summary>
        public static string DateSelfTest()
        {
            int bad = 0, n = 0; var sb = new System.Text.StringBuilder();
            int[] years = { 2026, 2027, 2028 };
            foreach (int y in years)
            {
                Check(new DateTime(y, 12, 24), true, ref bad, ref n, sb); Check(new DateTime(y, 12, 25), true, ref bad, ref n, sb);
                Check(new DateTime(y, 12, 31), true, ref bad, ref n, sb); Check(new DateTime(y, 1, 1), true, ref bad, ref n, sb);
                Check(new DateTime(y, 12, 23), false, ref bad, ref n, sb); Check(new DateTime(y, 12, 26), false, ref bad, ref n, sb);
                Check(new DateTime(y, 12, 30), false, ref bad, ref n, sb); Check(new DateTime(y, 1, 2), false, ref bad, ref n, sb);
                Check(new DateTime(y, 12, 3), false, ref bad, ref n, sb); Check(new DateTime(y, 1, 24), false, ref bad, ref n, sb);
                Check(new DateTime(y, 12, 31, 23, 59, 59), true, ref bad, ref n, sb); Check(new DateTime(y, 1, 1, 0, 0, 0), true, ref bad, ref n, sb);
            }
            return (bad == 0 ? "OK" : "FAIL") + ": xmas date test, " + n + " dates, " + bad + " wrong" + sb;
        }
        static void Check(DateTime d, bool want, ref int bad, ref int n, System.Text.StringBuilder sb)
        {
            n++; if (IsXmasDate(d) != want) { bad++; sb.Append("; ").Append(d.ToString("yyyy-MM-dd")).Append(" should be ").Append(want ? "on" : "off"); }
        }

        // ------------------------------------------------------------------ boot
        static bool hooked, argsRead;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!argsRead)
            {
                argsRead = true;
                try
                {
                    var a = Environment.GetCommandLineArgs();                                          // any build, the release exe too: the owner looks at it on any day
                    for (int i = 0; i + 1 < a.Length; i++)
                        if (string.Equals(a[i], "-ozxmas", StringComparison.OrdinalIgnoreCase)) Force = a[i + 1].Trim() == "0" ? 0 : 1;
                }
                catch { }
                string test = DateSelfTest();
                Debug.Log("[OzXmas] kit xmas16_trees: " + (On ? "on" : "OFF") + ", today " + DateTime.Now.ToString("yyyy-MM-dd") + " = " + (IsXmasDate(DateTime.Now) ? "a Christmas day" : "no Christmas day")
                    + (Force >= 0 ? ", FORCED " + (Force > 0 ? "on" : "off") + " (-ozxmas)" : "") + "; " + (test.StartsWith("OK") ? "date test ok" : test));
            }
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => Attach(); }
            Attach();
        }

        static void Attach()
        {
            if (!On || !ZGame.I) return;                                                              // off, or no game in this scene (the menu): nothing is made
            if (FindFirstObjectByType<OzXmas>()) return;
            new GameObject("OzXmas").AddComponent<OzXmas>();
        }

        // ------------------------------------------------------------------ the trees
        sealed class Tree
        {
            public GameObject root; public Transform lod0; public Renderer r0; public ZObject obj; public Matrix4x4 last; public bool shown; public float light = 1f;
            public int ball0, ballN, bulb0, bulbN;
        }
        sealed class Batch
        {
            public readonly Matrix4x4[] m = new Matrix4x4[Chunk]; public readonly Vector4[] c = new Vector4[Chunk];
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); public int n; public Bounds box;
        }
        const int Chunk = 1023;                                                                        // one instanced draw's most

        readonly List<Tree> trees = new List<Tree>();
        readonly List<Vector4> ballLocal = new List<Vector4>(), ballCol = new List<Vector4>(), bulbLocal = new List<Vector4>(), bulbCol = new List<Vector4>();   // xyz = centre in the LOD0 mesh's space, w = radius; colour + phase
        readonly List<Batch> ballBatches = new List<Batch>(), bulbBatches = new List<Batch>();
        ZWorld world; bool active, failed; int layer;
        Mesh ballMesh, bulbMesh, quadMesh; Material ballMat, bulbMat, glowMat;
        static readonly int IdCol = Shader.PropertyToID("_XmasCol"), IdBulb = Shader.PropertyToID("_XmasBulb"), IdGlow = Shader.PropertyToID("_XmasGlow"), IdGlow2 = Shader.PropertyToID("_XmasGlow2"), IdLit = Shader.PropertyToID("_XmasLit"), IdBulb2 = Shader.PropertyToID("_XmasBulb2");

        // the classic colours (linear), their shares in 16ths
        static readonly Vector3[] BallColours = { new Vector3(0.56f, 0.025f, 0.03f), new Vector3(0.72f, 0.44f, 0.07f), new Vector3(0.62f, 0.65f, 0.70f), new Vector3(0.035f, 0.12f, 0.50f) };
        static readonly int[] BallShare = { 6, 5, 2, 3 };
        // the bulbs: warm white to amber (linear), each bulb its own mix of the two
        public static Vector3 BulbWarm = new Vector3(1.0f, 0.67f, 0.31f), BulbAmber = new Vector3(1.0f, 0.50f, 0.15f);
        // The three materials of Resources, held for the whole run: the copies below are bound only through draw calls and property
        // blocks, and the game's unused-asset sweep after a level load must never take a source asset (or its shader variant) away.
        static Material heldBall, heldBulb, heldGlow;

        void OnDestroy()
        {
            if (ballMat) Destroy(ballMat); if (bulbMat) Destroy(bulbMat); if (glowMat) Destroy(glowMat);
            if (ballMesh) Destroy(ballMesh); if (bulbMesh) Destroy(bulbMesh); if (quadMesh) Destroy(quadMesh);
        }

        // ------------------------------------------------------------------ the frame
        void LateUpdate()
        {
            var g = ZGame.I;
            if (!On || failed || !g || g.World == null) return;
            if (Redo) { Redo = false; world = null; }
            if (!ReferenceEquals(g.World, world))                                                      // a new match (also one started in the same scene): the date is read here, once
            {
                world = g.World;
                try { Bind(g); }
                catch (Exception e) { failed = true; active = false; ActiveNow = false; LastWhy = "stopped: " + e.Message; Debug.LogWarning("[OzXmas] stopped for this match (no ornaments drawn): " + e); }
            }
            if (!active) return;                                                                       // every other day and every other biome: three tests a frame, nothing else
            try { Step(); Draw(); }
            catch (Exception e) { failed = true; LastWhy = "stopped: " + e.Message; Debug.LogWarning("[OzXmas] stopped for this match (no ornaments drawn): " + e); }
        }

        void Bind(ZGame g)
        {
            trees.Clear(); ballLocal.Clear(); ballCol.Clear(); bulbLocal.Clear(); bulbCol.Clear();
            foreach (var b in ballBatches) b.n = 0;
            foreach (var b in bulbBatches) b.n = 0;
            active = false; Trees = TreesShown = Balls = Lights = DrawCalls = Rebuilds = PinesWithoutTable = 0;
            bool snow = OzFogBiomeLooks.BiomeOf(g.level, g.World.Map != null ? g.World.Map.planet : null) == OzFogBiomeLooks.Arctic;
            var now = DateTime.Now; bool day = IsXmasDate(now), want = Force >= 0 ? Force > 0 : day;
            ActiveNow = snow && want;
            LastWhy = (snow ? "snow biome, level " + g.level : "not a snow level (" + g.level + ")") + ", " + now.ToString("yyyy-MM-dd") + (day ? " a Christmas day" : " no Christmas day")
                + (Force >= 0 ? ", forced " + (Force > 0 ? "on" : "off") : "");
            if (!ActiveNow) { if (snow) Debug.Log("[OzXmas] " + LastWhy + ": the pines stay bare"); return; }
            if (!SystemInfo.supportsInstancing) { ActiveNow = false; LastWhy += "; no GPU instancing (a run without graphics)"; return; }

            // the rules' map objects by their view (a pine the rules know: its death is read from the rules' object)
            var byRoot = new Dictionary<GameObject, ZObject>();
            foreach (var o in g.World.Objects)
                if (o != null && o.Kind == ZKind.MapItem && g.StaticViews.TryGetValue(o.Id, out var go) && go) byRoot[go] = o;

            // every pine of the scene: a mesh of the spot table (the LOD0 model; the far copies have other names and follow their tree)
            var filters = FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            layer = 0;
            foreach (var mf in filters)
            {
                var mesh = mf ? mf.sharedMesh : null; if (!mesh) continue;
                string name = mesh.name; int model = Array.IndexOf(SpotMesh, name);
                if (model < 0) { if (name.StartsWith("WIN_pine", StringComparison.Ordinal) && name.IndexOf("_LOD", StringComparison.Ordinal) < 0 && name.IndexOf("fallen", StringComparison.Ordinal) < 0) PinesWithoutTable++; continue; }
                var r = mf.GetComponent<Renderer>(); if (!r) continue;
                var t = new Tree { lod0 = mf.transform, r0 = r, root = mf.gameObject };
                var up = mf.transform;
                for (int k = 0; k < 4 && up; k++, up = up.parent)                                      // the map object's view: the pine model hangs under it
                    if (byRoot.TryGetValue(up.gameObject, out var zo)) { t.root = up.gameObject; t.obj = zo; break; }
                if (t.obj != null && (t.obj.Destroyed || t.obj.KillAt >= 0)) continue;
                var at = t.root.transform.position;
                Layout(t, model, Seed(at));
                if (trees.Count == 0) layer = mf.gameObject.layer;
                trees.Add(t);
            }
            Trees = trees.Count; Balls = ballLocal.Count; Lights = bulbLocal.Count;
            if (Trees == 0) { ActiveNow = false; LastWhy += "; no pine of the spot table in this level"; Debug.Log("[OzXmas] " + LastWhy); return; }

            if (!ballMesh) ballMesh = MakeBall();
            if (!bulbMesh) bulbMesh = MakeBulb();
            if (!quadMesh) quadMesh = MakeQuad();
            if (!ballMat) ballMat = LoadMat(BallMatRes, ref heldBall);
            if (!bulbMat) bulbMat = LoadMat(BulbMatRes, ref heldBulb);
            if (!glowMat) glowMat = LoadMat(GlowMatRes, ref heldGlow);
            while (ballBatches.Count * Chunk < Balls) ballBatches.Add(new Batch());
            while (bulbBatches.Count * Chunk < Lights) bulbBatches.Add(new Batch());
            active = true;
            Debug.Log("[OzXmas] live on " + g.level + " (" + LastWhy + "): " + Trees + " pines decorated, " + Balls + " balls, " + Lights + " lights"
                + (PinesWithoutTable > 0 ? "; " + PinesWithoutTable + " pine models without a spot table stay bare" : ""));
        }

        /// <summary>A copy for this match (the asset in Resources keeps the shader and its instancing variant in builds and is never written).</summary>
        static Material LoadMat(string res, ref Material held)
        {
            var m = held ? held : (held = Resources.Load<Material>(res)); if (!m) throw new InvalidOperationException("material Resources/" + res + " not found");
            var c = new Material(m) { name = m.name + " (xmas)", hideFlags = HideFlags.DontSave }; c.enableInstancing = true; return c;
        }

        /// <summary>The tree's own number from its place on the map (0.1 m steps): the same layout every start.</summary>
        static uint Seed(Vector3 p)
        {
            unchecked
            {
                uint s = (uint)(Mathf.RoundToInt(p.x * 10f) * 73856093) ^ (uint)(Mathf.RoundToInt(p.z * 10f) * 19349663) ^ 0x9E3779B9u;
                return s == 0 ? 1u : s;
            }
        }
        static uint Next(ref uint s) { unchecked { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; } }
        static float Next01(ref uint s) => (Next(ref s) & 0xFFFFFF) / 16777216f;

        static int[] order = new int[0];
        /// <summary>This tree's fixed choice of spots: balls first (well apart), then bulbs between them.</summary>
        void Layout(Tree t, int model, uint seed)
        {
            float[] d = SpotData[model]; int n = d.Length / 6; float H = SpotHeight[model];
            if (order.Length < n) order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--) { int j = (int)(Next(ref seed) % (uint)(i + 1)); int q = order[i]; order[i] = order[j]; order[j] = q; }
            int wantB = Mathf.Max(3, Mathf.RoundToInt(H * BallsPerMetre)), wantL = Mathf.Max(5, Mathf.RoundToInt(H * LightsPerMetre));
            float rb = BallRadiusBase + BallRadiusPerMetre * H, rl = BulbRadiusBase + BulbRadiusPerMetre * H;
            float gapB = BallGapK * H, gapL = BulbGapK * H, gapBL = rb * 1.6f + rl;
            t.ball0 = ballLocal.Count; t.bulb0 = bulbLocal.Count;
            int at = 0;
            for (; at < n && ballLocal.Count - t.ball0 < wantB; at++)
            {
                int k = order[at] * 6; var p = new Vector3(d[k], d[k + 1], d[k + 2]); var nr = new Vector3(d[k + 3], d[k + 4], d[k + 5]);
                float r = rb * (0.88f + 0.24f * Next01(ref seed));
                var c = p + nr * (0.55f * r) + Vector3.down * (0.30f * r);                             // it hangs from the twig: a little out of the needles and a little down
                if (Near(ballLocal, t.ball0, c, gapB)) continue;
                int pick = (int)(Next(ref seed) % 16u), ci = 0; for (int acc = BallShare[0]; pick >= acc && ci < BallShare.Length - 1;) { ci++; acc += BallShare[ci]; }
                ballLocal.Add(new Vector4(c.x, c.y, c.z, r));
                ballCol.Add(new Vector4(BallColours[ci].x, BallColours[ci].y, BallColours[ci].z, Next01(ref seed)));
            }
            for (; at < n && bulbLocal.Count - t.bulb0 < wantL; at++)
            {
                int k = order[at] * 6; var p = new Vector3(d[k], d[k + 1], d[k + 2]); var nr = new Vector3(d[k + 3], d[k + 4], d[k + 5]);
                var c = p + nr * (0.65f * rl);
                if (Near(bulbLocal, t.bulb0, c, gapL) || Near(ballLocal, t.ball0, c, gapBL)) continue;
                float warm = Next01(ref seed); var col = Vector3.Lerp(BulbAmber, BulbWarm, warm);
                bulbLocal.Add(new Vector4(c.x, c.y, c.z, rl * (0.92f + 0.16f * Next01(ref seed))));
                bulbCol.Add(new Vector4(col.x, col.y, col.z, Next01(ref seed)));                      // a = this bulb's phase (and, through it, its speed)
            }
            t.ballN = ballLocal.Count - t.ball0; t.bulbN = bulbLocal.Count - t.bulb0;
        }
        static bool Near(List<Vector4> l, int from, Vector3 c, float gap)
        {
            float g2 = gap * gap;
            for (int i = from; i < l.Count; i++) { var q = l[i]; float dx = q.x - c.x, dy = q.y - c.y, dz = q.z - c.z; if (dx * dx + dy * dy + dz * dz < g2) return true; }
            return false;
        }

        // ------------------------------------------------------------------ every frame: who still stands, who moved
        void Step()
        {
            bool dirty = false; int shown = 0;
            var fog = FogDim ? OzFogOfWar.Mask : null; float fogK = fog != null ? OzFogOfWar.Strength : 0f;   // the cloud on screen now, 0 .. 1 (0: no fog in this match, the briefing, the ending)
            for (int i = 0; i < trees.Count; i++)
            {
                var t = trees[i];
                bool show = t.root && t.lod0 && t.r0 && t.root.activeInHierarchy && t.lod0.gameObject.activeInHierarchy && t.r0.enabled && !t.r0.forceRenderingOff
                    && (t.obj == null || !(t.obj.Destroyed || t.obj.KillAt >= 0));                    // the rules destroyed it (shot, burnt, crushed): the tree falls bare
                if (show)
                {
                    var m = t.lod0.localToWorldMatrix;
                    float sy = Mathf.Sqrt(m.m01 * m.m01 + m.m11 * m.m11 + m.m21 * m.m21);
                    if (sy < 1e-4f || m.m11 / sy < 0.9f) show = false;                                 // leaning more than 25 degrees: it is falling or lies (a shake sways it 10 at most)
                    else if (t.root.TryGetComponent<TeamPaint>(out var tp) && tp.Charred > 0.05f) show = false;   // a charred ruin of it
                    else if (m != t.last) { t.last = m; dirty = true; }
                    if (show)
                    {
                        float light = fogK > 0.001f ? FogLight(fog, fogK, m.m03, m.m23) : 1f;
                        if (light != t.light) { t.light = light; dirty = true; }
                    }
                }
                if (show != t.shown) { t.shown = show; dirty = true; }
                if (show) shown++;
            }
            TreesShown = shown;
            if (dirty) Rebuild();
        }

        /// <summary>1 in explored ground .. 0 under the closed cloud, in 16 steps (the reveal map: a cell a metre, 8 Zod px; x east, -z south;
        /// a pine outside the map takes the nearest border cell).</summary>
        static float FogLight(OzFowMask fog, float fogK, float x, float z)
        {
            int px = Mathf.Clamp(Mathf.RoundToInt(x * 8f), 0, fog.W * OzFowMask.CellPx - 1), py = Mathf.Clamp(Mathf.RoundToInt(-z * 8f), 0, fog.H * OzFowMask.CellPx - 1);
            float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.75f, fog.ShownAtPx(px, py) / 255f));
            return Mathf.Round(Mathf.Lerp(1f, open, fogK) * 16f) / 16f;
        }

        void Rebuild()
        {
            Rebuilds++;
            Fill(ballBatches, ballLocal, ballCol, true);
            Fill(bulbBatches, bulbLocal, bulbCol, false);
        }

        void Fill(List<Batch> batches, List<Vector4> local, List<Vector4> col, bool balls)
        {
            for (int b = 0; b < batches.Count; b++) batches[b].n = 0;
            int bi = 0; Batch cur = batches.Count > 0 ? batches[0] : null; if (cur == null) return;
            for (int i = 0; i < trees.Count; i++)
            {
                var t = trees[i]; if (!t.shown) continue;
                var L = t.last; int from = balls ? t.ball0 : t.bulb0, count = balls ? t.ballN : t.bulbN;
                for (int k = from; k < from + count; k++)
                {
                    if (cur.n == Chunk) { bi++; if (bi >= batches.Count) return; cur = batches[bi]; }
                    var q = local[k]; float r = q.w;
                    Matrix4x4 m;
                    m.m00 = L.m00 * r; m.m10 = L.m10 * r; m.m20 = L.m20 * r; m.m30 = 0f;
                    m.m01 = L.m01 * r; m.m11 = L.m11 * r; m.m21 = L.m21 * r; m.m31 = 0f;
                    m.m02 = L.m02 * r; m.m12 = L.m12 * r; m.m22 = L.m22 * r; m.m32 = 0f;
                    m.m03 = L.m00 * q.x + L.m01 * q.y + L.m02 * q.z + L.m03;
                    m.m13 = L.m10 * q.x + L.m11 * q.y + L.m12 * q.z + L.m13;
                    m.m23 = L.m20 * q.x + L.m21 * q.y + L.m22 * q.z + L.m23; m.m33 = 1f;
                    var c = col[k]; if (!balls && t.light < 1f) { c.x *= t.light; c.y *= t.light; c.z *= t.light; }   // a = the bulb's phase: kept
                    cur.m[cur.n] = m; cur.c[cur.n] = c; cur.n++;
                }
            }
            for (int b = 0; b < batches.Count; b++)
            {
                var bt = batches[b]; if (bt.n == 0) continue;
                Vector3 lo = new Vector3(bt.m[0].m03, bt.m[0].m13, bt.m[0].m23), hi = lo;
                for (int i = 1; i < bt.n; i++) { var p = new Vector3(bt.m[i].m03, bt.m[i].m13, bt.m[i].m23); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                bt.box = new Bounds((lo + hi) * 0.5f, hi - lo + Vector3.one * 4f);                     // explicit: culling never depends on an unset box; 2 m round the outermost halo
                bt.block.SetVectorArray(IdCol, bt.c);                                                  // the whole array every time: its length never changes
            }
        }

        // ------------------------------------------------------------------ the picture: three instanced draws
        void Draw()
        {
            int calls = 0;
            LitNow = Lit(NightGrade.TimeOfDay);
            bulbMat.SetFloat(IdLit, LitNow); glowMat.SetFloat(IdLit, LitNow);
            bulbMat.SetVector(IdBulb, new Vector4(BulbNight, BulbDay, BlinkSeconds, BlinkDepth));
            bulbMat.SetVector(IdBulb2, new Vector4(BulbMinPixels, 0f, 0f, 0f));
            glowMat.SetVector(IdBulb, new Vector4(BulbNight, BulbDay, BlinkSeconds, BlinkDepth));
            glowMat.SetVector(IdGlow, new Vector4(GlowNight, GlowDay, GlowRadiusK, GlowMinPixels));
            glowMat.SetVector(IdGlow2, new Vector4(GlowTowardCamK, 0f, 0f, 0f));
            for (int b = 0; b < ballBatches.Count; b++)
            {
                var bt = ballBatches[b]; if (bt.n == 0) continue;
                var rp = new RenderParams(ballMat) { layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, worldBounds = bt.box, matProps = bt.block };
                Graphics.RenderMeshInstanced(rp, ballMesh, 0, bt.m, bt.n); calls++;
            }
            for (int b = 0; b < bulbBatches.Count; b++)
            {
                var bt = bulbBatches[b]; if (bt.n == 0) continue;
                var rp = new RenderParams(bulbMat) { layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off, worldBounds = bt.box, matProps = bt.block };
                Graphics.RenderMeshInstanced(rp, bulbMesh, 0, bt.m, bt.n); calls++;
                var rg = new RenderParams(glowMat) { layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off, worldBounds = bt.box, matProps = bt.block };
                Graphics.RenderMeshInstanced(rg, quadMesh, 0, bt.m, bt.n); calls++;
            }
            DrawCalls = calls;
        }

        // ------------------------------------------------------------------ the three small meshes (radius 1; the instance matrix sizes them)
        /// <summary>A glass ball with a short brass cap on top. uv.x: 0 the glass, 1 the cap.</summary>
        static Mesh MakeBall()
        {
            const int Seg = 16, Rings = 9, CapSeg = 8;
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            Sphere(vs, ns, uv, tr, Seg, Rings, 1f, 0f);
            int c0 = vs.Count; const float cr = 0.26f, y0 = 0.90f, y1 = 1.20f;
            for (int j = 0; j < CapSeg; j++)
            {
                float a = j / (float)CapSeg * Mathf.PI * 2f; var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vs.Add(dir * cr + Vector3.up * y0); ns.Add(dir); uv.Add(new Vector2(1f, 0f));
                vs.Add(dir * cr + Vector3.up * y1); ns.Add(dir); uv.Add(new Vector2(1f, 1f));
            }
            for (int j = 0; j < CapSeg; j++)
            {
                int a0 = c0 + j * 2, a1 = a0 + 1, b0 = c0 + ((j + 1) % CapSeg) * 2, b1 = b0 + 1;
                tr.Add(a0); tr.Add(a1); tr.Add(b0); tr.Add(b0); tr.Add(a1); tr.Add(b1);
            }
            int top = vs.Count; vs.Add(Vector3.up * (y1 + 0.05f)); ns.Add(Vector3.up); uv.Add(new Vector2(1f, 1f));
            int ring = vs.Count;
            for (int j = 0; j < CapSeg; j++) { float a = j / (float)CapSeg * Mathf.PI * 2f; vs.Add(new Vector3(Mathf.Cos(a) * cr, y1, Mathf.Sin(a) * cr)); ns.Add(Vector3.up); uv.Add(new Vector2(1f, 1f)); }
            for (int j = 0; j < CapSeg; j++) { tr.Add(top); tr.Add(ring + (j + 1) % CapSeg); tr.Add(ring + j); }
            return Build("OzXmasBall", vs, ns, uv, tr, 1.3f);
        }

        /// <summary>A small bulb: a low sphere, a little longer than wide.</summary>
        static Mesh MakeBulb()
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            Sphere(vs, ns, uv, tr, 8, 5, 1f, 0f);
            for (int i = 0; i < vs.Count; i++) { var v = vs[i]; v.y *= 1.2f; vs[i] = v; }
            return Build("OzXmasBulb", vs, ns, uv, tr, 1.3f);
        }

        /// <summary>The halo's card: four corners at the bulb's centre; the shader opens it toward the camera (uv = the corner, -1 .. 1).</summary>
        static Mesh MakeQuad()
        {
            var vs = new List<Vector3> { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero };
            var ns = new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var uv = new List<Vector2> { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };
            var tr = new List<int> { 0, 2, 1, 0, 3, 2 };
            return Build("OzXmasGlow", vs, ns, uv, tr, 8f);
        }

        static void Sphere(List<Vector3> vs, List<Vector3> ns, List<Vector2> uv, List<int> tr, int seg, int rings, float r, float u)
        {
            int b = vs.Count;
            vs.Add(Vector3.up * r); ns.Add(Vector3.up); uv.Add(new Vector2(u, 1f));
            for (int i = 1; i < rings; i++)
            {
                float phi = i / (float)rings * Mathf.PI, y = Mathf.Cos(phi), s = Mathf.Sin(phi);
                for (int j = 0; j < seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s);
                    vs.Add(d * r); ns.Add(d); uv.Add(new Vector2(u, 1f - i / (float)rings));
                }
            }
            int bottom = vs.Count; vs.Add(Vector3.down * r); ns.Add(Vector3.down); uv.Add(new Vector2(u, 0f));
            for (int j = 0; j < seg; j++) { tr.Add(b); tr.Add(b + 1 + (j + 1) % seg); tr.Add(b + 1 + j); }
            for (int i = 0; i < rings - 2; i++)
                for (int j = 0; j < seg; j++)
                {
                    int u0 = b + 1 + i * seg + j, u1 = b + 1 + i * seg + (j + 1) % seg, l0 = u0 + seg, l1 = u1 + seg;
                    tr.Add(u0); tr.Add(u1); tr.Add(l0); tr.Add(u1); tr.Add(l1); tr.Add(l0);
                }
            int last = b + 1 + (rings - 2) * seg;
            for (int j = 0; j < seg; j++) { tr.Add(bottom); tr.Add(last + j); tr.Add(last + (j + 1) % seg); }
        }

        static Mesh Build(string name, List<Vector3> vs, List<Vector3> ns, List<Vector2> uv, List<int> tr, float half)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, uv); m.SetTriangles(tr, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * (2f * half));
            m.UploadMeshData(true);
            return m;
        }
    }
}

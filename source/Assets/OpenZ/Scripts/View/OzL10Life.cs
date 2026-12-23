// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_u7u8 (Unity steps U7 + U8): the level's pines, igloos, blast dents in the
// snow and the far ice voices. View only: no rule reads this file; the rules' map objects (the 26 pines = Zod map objects 2 and 3, the 8 huts)
// keep their hit points, blocked tiles and debris missiles as they are.
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    /// <summary>
    /// Level 10's living map (FLORA_FAUNA.md):
    /// <list type="bullet">
    /// <item>PINES: the scene's map_object2_x_y (big) and map_object3_x_y (small) carry a snowy pine of the models kit (menu OpenZ/L10 The Wall/10).
    /// A shell or blast near a standing pine, or a vehicle driving past it, shakes the snow off its crown: a puff of powder, falling clumps, a
    /// short sway and the snow sound (one puff a pine every 8 s at most). When the rules destroy the pine (CombatView calls <see cref="SimDied"/>)
    /// it cracks at the foot and falls away from the hit about its foot (a rod's hinge fall, th'' = 3g / 2L sin th), lands on its crown in a
    /// burst of snow, lies 40 to 60 s and sinks away into the snow.</item>
    /// <item>IGLOOS: the 8 huts are igloos (models kit). Destroyed: snow blocks fly, powder, the snow crumble, and a low heap of the igloo stays.</item>
    /// <item>DENTS: every blast on snow ground presses a round dent with a thrown rim into the level's trail picture (OzL10Trails.Dent).</item>
    /// <item>ICE VOICES: now and then the frozen lake in the view creaks or sings far away (quiet, one at a time).</item>
    /// </list>
    /// Switches: <see cref="On"/> (all), <see cref="Pines"/>, <see cref="Igloos"/>, <see cref="Dents"/>, <see cref="IceVoices"/>; the hares
    /// (DesertCritters), terns (AmbientLife), snow steps (AudioDirector) and penguin moves (L07HutAnimals.Penguin.cs) have their own.
    /// </summary>
    public sealed class OzL10Life : MonoBehaviour
    {
        public static bool On = true, Pines = true, Igloos = true, Dents = true, IceVoices = true, Hares = true, Terns = true, SnowSteps = true;
        public static OzL10Life I { get; private set; }
        /// <summary>Proof counters.</summary>
        public static int BoundPines, BoundIgloos, Puffs, Falls, Landed, Sunk, IglooBreaks, DentsMade, IceCalls;
        public const string EvPuff = "l10_pine_snow_puff", EvCrack = "l10_pine_crack", EvCreak = "l10_pine_creak", EvLand = "l10_pine_land",
            EvIgloo = "l10_igloo_break", EvIceFar = "l10_ice_far", TernCall = "critter_l10_tern", StepSnow = "rob_step_snow";
        public const string IceMaskRes = "OpenZ/Maps/L10_icemask";

        // ------------------------------------------------------------------ the ice mask per tile (menu 10 writes it from L10_ice_mask.png)
        static byte[] iceTiles; static int iceW, iceH;
        /// <summary>Ice thickness of the environment kit's mask at a place (0 none / open water .. 1 thick), per 2 m tile; -1 = no data.</summary>
        public static float IceAt(float x, float z)
        {
            if (iceTiles == null)
            {
                var ta = Resources.Load<TextAsset>(IceMaskRes);
                if (!ta || ta.bytes.Length < 8) { iceTiles = new byte[0]; return -1f; }
                var b = ta.bytes; iceW = b[0] | b[1] << 8; iceH = b[2] | b[3] << 8;
                iceTiles = new byte[iceW * iceH]; System.Array.Copy(b, 4, iceTiles, 0, Mathf.Min(iceTiles.Length, b.Length - 4));
            }
            if (iceTiles.Length == 0) return -1f;
            int tx = Mathf.FloorToInt(x / 2f), ty = Mathf.FloorToInt(-z / 2f);
            if (tx < 0 || ty < 0 || tx >= iceW || ty >= iceH) return -1f;
            return iceTiles[ty * iceW + tx] / 255f;
        }
        /// <summary>A water tile of the rules without ice on it (the mask under 0.15, U3's rule for ice).</summary>
        public static bool OpenWater(ZGame g, float x, float z)
        {
            if (!g || g.World == null) return false;
            int tx = Mathf.FloorToInt(x / 2f), ty = Mathf.FloorToInt(-z / 2f); var map = g.World.Map;
            if (tx < 0 || ty < 0 || tx >= map.width || ty >= map.height) return false;
            if (g.ConvertedArcticIce != null)
                return (map.ClassAt(tx, ty) is ZClass.Water or ZClass.DeepWater) && g.ConvertedArcticIce.At(tx, ty) < .15f;
            if (map.ClassAt(tx, ty) != ZClass.Water) return false;
            float r = IceAt(x, z); return r >= 0f && r < 0.15f;
        }
        public static bool IceTile(ZGame g, float x, float z)
        {
            if (!g || g.World == null) return false;
            int tx = Mathf.FloorToInt(x / 2f), ty = Mathf.FloorToInt(-z / 2f); var map = g.World.Map;
            if (tx < 0 || ty < 0 || tx >= map.width || ty >= map.height) return false;
            if (g.ConvertedArcticIce != null) return g.ConvertedArcticIce.At(tx, ty) >= .3f;
            if (map.ClassAt(tx, ty) != ZClass.Water) return false;
            return IceAt(x, z) >= 0.3f;
        }

        // ------------------------------------------------------------------ boot
        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => TryAttach(); }
            TryAttach();
        }
        public static void TryAttach()
        {
            if (!On || !OzWinter.View(ZGame.I) || FindFirstObjectByType<OzL10Life>()) return;
            new GameObject("OzL10Life").AddComponent<OzL10Life>();
        }

        sealed class Pine
        {
            public int id; public Transform t; public Vector3 foot; public Quaternion rot0; public float h, cool, sway, swayT; public Vector3 swayAxis;
            public int st; public float ang, angV, timer; public Vector3 axis, away; public System.Random rng;
        }
        sealed class Igloo { public int id; public Transform t; public Vector3 pos; public bool broken, turned; }
        readonly List<Pine> pines = new List<Pine>();
        readonly Dictionary<int, Pine> pineById = new Dictionary<int, Pine>();
        readonly Dictionary<int, Igloo> iglooById = new Dictionary<int, Igloo>();
        ZGame game; Camera cam; bool subscribed; float unitsT, iceT = 12f, clock;
        DetailKit.Bits snow, bark;
        readonly System.Random rng = new System.Random(1010);

        void Awake() { I = this; }

        void Start()
        {
            game = ZGame.I ? ZGame.I : FindFirstObjectByType<ZGame>();
            if (!OzWinter.View(game) || game.World == null) { enabled = false; return; }
            cam = Camera.main;
            BoundPines = BoundIgloos = Puffs = Falls = Landed = Sunk = IglooBreaks = DentsMade = IceCalls = 0;
            snow = new DetailKit.Bits(new[] { new Color(0.93f, 0.95f, 0.98f), new Color(0.82f, 0.87f, 0.94f) });
            bark = new DetailKit.Bits(new[] { new Color(0.30f, 0.22f, 0.15f), new Color(0.16f, 0.25f, 0.17f), new Color(0.90f, 0.93f, 0.97f) });
            foreach (var o in game.World.Objects)
            {
                if (o.Kind != ZKind.MapItem || o.Destroyed || o.Type == null || !game.StaticViews.TryGetValue(o.Id, out var go) || !go) continue;
                if (Pines && (o.Type == "map_object2" || o.Type == "map_object3"))
                {
                    var t = game.ConvertedArcticIce != null ? go.transform.Find("Pine") : go.transform;
                    if (!t) continue;
                    var r = t.GetComponentInChildren<Renderer>();
                    var p = new Pine { id = o.Id, t = t, foot = t.position, rot0 = t.rotation, h = r ? Mathf.Max(2f, r.bounds.max.y - t.position.y) : 6f, rng = new System.Random(o.Id * 977 + 5) };
                    pines.Add(p); pineById[o.Id] = p; BoundPines++;
                }
                else if (Igloos && o.Type == "hut" && go.transform.Find("Igloo"))
                {
                    iglooById[o.Id] = new Igloo { id = o.Id, t = go.transform.Find("Igloo"), pos = go.transform.position }; BoundIgloos++;
                    OzL10LifeR3.DressIgloo(go.transform.Find("Igloo"));   // kit l10_u7u8 round 3: block lines, dark door
                }
            }
            FxManager.Exploded += OnExplosion; subscribed = true;
            Debug.Log($"[OpenZ] L10 life (kit l10_u7u8): {BoundPines} pines, {BoundIgloos} igloos bound; dents {(Dents ? "on" : "off")}, ice voices {(IceVoices ? "on" : "off")}, ice mask {(IceAt(90f, -50f) >= 0f ? "in" : "MISSING")}");
        }

        void OnDestroy()
        {
            if (subscribed) FxManager.Exploded -= OnExplosion;
            if (I == this) I = null;
        }

        static void Fire(string id, Vector3 p, int emitter, float vol = 1f, float pitch = 1f)
        {
            if (AudioDirector.Has(id)) AudioDirector.Fire(id, p, emitter, vol, pitch);
            else OzSoundLog.Add("L10", id, null, "DROP no event", vol, p);
        }

        // ------------------------------------------------------------------ the rules destroyed a map object
        /// <summary>CombatView: a pine falls, an igloo breaks. False when it is not one of ours (the caller goes on as before).</summary>
        public static bool SimDied(ZGame game, ZObject o, Vector3 from)
        {
            if (!I || I.game != game || o == null) return false;
            I.pineById.TryGetValue(o.Id, out var pine);
            I.iglooById.TryGetValue(o.Id, out var igloo);
            if (pine == null && igloo == null) return false;
            if (OzFogOfWar.Covers(o)) game.HideStatic(o.Id);
            else if (pine != null) I.Fall(pine, from);
            else I.BreakIgloo(igloo, o, from);
            return true;
        }

        void Fall(Pine p, Vector3 from)
        {
            if (p.st != 0) return;
            p.away = p.foot - from; p.away.y = 0f;
            if (p.away.sqrMagnitude < 0.04f) { float a = (float)p.rng.NextDouble() * Mathf.PI * 2f; p.away = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
            p.away.Normalize();
            p.axis = Vector3.Cross(Vector3.up, p.away); p.ang = 0.02f; p.angV = 0.45f; p.st = 1; Falls++;
            var crown = p.foot + Vector3.up * p.h * 0.75f;
            bark.Burst(p.foot + Vector3.up * 0.6f, 14, 0, 3f, 0.07f, p.rng);
            snow.Burst(crown, 22, 0, 2.2f, 0.12f, p.rng);
            var fx = OpenZFxPlayer.I; if (fx) { fx.Dust(p.foot + Vector3.up * 0.3f, 0.8f); fx.Dust(crown, 1.1f); }
            Fire(EvCrack, p.foot, p.id, 1f, p.h > 5f ? 0.9f : 1.1f);
            Fire(EvCreak, crown, p.id, 0.9f);
            Debug.Log($"[OpenZ] L10 pine #{p.id} falls toward ({p.away.x:F2}, {p.away.z:F2})");
        }

        void BreakIgloo(Igloo ig, ZObject o, Vector3 from)
        {
            if (ig.broken) return;
            ig.broken = true; IglooBreaks++;
            var c = ig.pos + Vector3.up * 0.7f;
            snow.Burst(c, 30, 0, 3.4f, 0.22f, rng); snow.Burst(c, 18, 1, 2.6f, 0.14f, rng);
            var fx = OpenZFxPlayer.I; if (fx) { fx.Dust(c, 1.4f); fx.DemolitionDust(ig.pos, 2.4f, 2.4f, 0.45f); }
            if (ig.t)
            {   // a low heap of snow blocks stays
                var s = ig.t.localScale; ig.t.localScale = new Vector3(s.x * 1.12f, s.y * 0.28f, s.z * 1.12f);
                ig.t.localRotation = ig.t.localRotation * Quaternion.Euler(4f, 23f, -3f);
            }
            Fire(EvIgloo, c, o.Id, 1f);
        }

        // ------------------------------------------------------------------ blasts: puffs, sways, dents
        void OnExplosion(Vector3 at, float strength)
        {
            if (Dents && OzL10Trails.I && OzL10Trails.Live)
            {
                int tx = Mathf.FloorToInt(at.x / 2f), ty = Mathf.FloorToInt(-at.z / 2f); var map = game.World.Map;
                if (tx >= 0 && ty >= 0 && tx < map.width && ty < map.height &&
                    map.ClassAt(tx, ty) != ZClass.Water &&
                    (game.ConvertedArcticIce == null || map.ClassAt(tx, ty) != ZClass.DeepWater) &&
                    at.y < game.GroundY(at.x, at.z) + 1.5f)
                {
                    float dr = Mathf.Clamp(0.8f + 1.5f * strength, 0.8f, 3.4f);
                    if (OzSnowDents16.Natural) OzL10Trails.I.DentNatural(at, dr); else OzL10Trails.I.Dent(at, dr);
                    DentsMade++;
                }
            }
            float reach = 3f + 4.5f * strength;
            foreach (var p in pines)
            {
                if (p.st != 0) continue;
                var d = p.foot - at; d.y = 0f; float m = d.magnitude;
                if (m < reach) Puff(p, d.sqrMagnitude > 0.01f ? d / m : Vector3.forward, Mathf.Clamp01(1.3f - m / reach));
            }
        }

        void Puff(Pine p, Vector3 dir, float k)
        {
            p.sway = Mathf.Max(p.sway, 4f + 6f * k); p.swayT = 0f; p.swayAxis = Vector3.Cross(Vector3.up, dir);
            if (p.cool > 0f) return;
            p.cool = 8f; Puffs++;
            var crown = p.foot + Vector3.up * p.h * 0.7f;
            snow.Burst(crown, 10 + (int)(14 * k), 0, 1.2f + k, 0.10f, p.rng);
            snow.Burst(p.foot + Vector3.up * p.h * 0.45f, 8, 1, 1.0f, 0.08f, p.rng);
            var fx = OpenZFxPlayer.I; if (fx) { fx.Dust(crown, 0.5f + 0.5f * k); fx.Dust(p.foot + Vector3.up * 0.2f, 0.45f + 0.3f * k); }
            Fire(EvPuff, crown, p.id, 0.7f + 0.3f * k, 0.95f + 0.1f * (float)p.rng.NextDouble());
        }

        // ------------------------------------------------------------------ frame
        void Update()
        {
            if (!game || game.World == null) return;
            if (!cam) cam = Camera.main;
            float dt = game.paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f) * Mathf.Clamp(game.gameSpeed, 0.25f, 2f);
            clock += dt;
            unitsT -= dt;
            if (unitsT <= 0f)
            {   // vehicles driving past a pine shake its snow off
                unitsT = 0.25f;
                foreach (var kv in game.LiveViews)
                {
                    var v = kv.Value; if (!v || v.Dying || v.Obj == null || v.Obj.Kind != ZKind.Vehicle || !v.Obj.IsMoving) continue;
                    var q = v.transform.position;
                    foreach (var p in pines)
                    {
                        if (p.st != 0 || p.cool > 0f) continue;
                        float dx = p.foot.x - q.x, dz = p.foot.z - q.z, d2 = dx * dx + dz * dz;
                        if (d2 < 3.4f * 3.4f) Puff(p, new Vector3(dx, 0f, dz).normalized, 0.55f);
                    }
                }
            }
            foreach (var p in pines) StepPine(p, dt);
            TurnIgloos();
            if (IceVoices && dt > 0f) StepIce(dt);
            snow.StepAndDraw(dt, game); bark.StepAndDraw(dt, game);
        }

        void StepPine(Pine p, float dt)
        {
            if (!p.t || p.st == 4) return;
            p.cool -= dt;
            switch (p.st)
            {
                case 0:
                    if (p.sway > 0.05f)
                    {   // a damped sway after a shake: pivot at the foot
                        p.swayT += dt; float a = p.sway * Mathf.Exp(-2.2f * p.swayT) * Mathf.Sin(p.swayT * 7.5f);
                        p.t.rotation = Quaternion.AngleAxis(a, p.swayAxis) * p.rot0;
                        if (p.swayT > 2.5f) { p.sway = 0f; p.t.rotation = p.rot0; }
                    }
                    return;
                case 1:
                    {   // the hinge fall
                        float g = 9.81f, L = Mathf.Max(2f, p.h);
                        p.angV += 1.5f * g / L * Mathf.Sin(p.ang) * dt; p.ang += p.angV * dt;
                        if (p.ang >= 1.45f)
                        {
                            p.ang = 1.45f; p.st = 2; p.timer = 40f + 20f * (float)p.rng.NextDouble(); Landed++;
                            var hit = p.foot + p.away * L * 0.72f + Vector3.up * 0.4f;
                            snow.Burst(hit, 34, 0, 3.2f, 0.16f, p.rng); snow.Burst(hit, 16, 1, 2.2f, 0.10f, p.rng); bark.Burst(hit, 8, 1, 2f, 0.06f, p.rng);
                            var fx = OpenZFxPlayer.I; if (fx) { fx.Dust(hit, 1.4f); fx.DemolitionDust(p.foot + p.away * L * 0.5f, 1.6f, L * 0.8f, 0.4f); }
                            if (OzL10Trails.I && OzL10Trails.Live)
                            {
                                if (OzSnowDents16.Natural) OzL10Trails.I.DentNatural(p.foot + p.away * L * 0.65f, 1.6f); else OzL10Trails.I.Dent(p.foot + p.away * L * 0.65f, 1.6f);   // kit snow16_plates: the same round stamp lay under a fallen pine's crown
                            }
                            Fire(EvLand, hit, p.id, 1f, p.h > 5f ? 0.92f : 1.08f);
                        }
                        p.t.rotation = Quaternion.AngleAxis(p.ang * Mathf.Rad2Deg, p.axis) * p.rot0;
                        return;
                    }
                case 2:
                    p.timer -= dt;
                    if (p.timer <= 0f) { p.st = 3; p.timer = 0f; }
                    return;
                case 3:
                    p.timer += dt;
                    p.t.position = p.foot + Vector3.down * (p.timer / 4f) * 1.6f;
                    if (p.timer >= 4f) { p.t.gameObject.SetActive(false); p.st = 4; Sunk++; }
                    return;
            }
        }

        /// <summary>Each igloo turns its door to the side the penguins use (L07HutAnimals.DoorOfHut, the hut's first free side).</summary>
        void TurnIgloos()
        {
            if (!L07HutAnimals.I) return;
            foreach (var ig in iglooById.Values)
            {
                if (ig.turned || !ig.t) continue;
                ig.turned = true;
                if (!L07HutAnimals.I.DoorOfHut(ig.id, out var door)) continue;
                var d = door - ig.pos; d.y = 0f; if (d.sqrMagnitude < 0.01f) continue;
                ig.t.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);   // the model's door looks along +Z
            }
        }

        void StepIce(float dt)
        {
            iceT -= dt; if (iceT > 0f) return;
            iceT = 10f + 16f * (float)rng.NextDouble();
            if (!cam) return;
            for (int k = 0; k < 6; k++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(0.15f + 0.7f * (float)rng.NextDouble(), 0.15f + 0.7f * (float)rng.NextDouble(), 0f));
                if (Mathf.Abs(ray.direction.y) < 0.05f) continue;
                float tt = (-0.2f - ray.origin.y) / ray.direction.y; if (tt <= 0f) continue;
                var p = ray.origin + ray.direction * tt;
                if (!IceTile(game, p.x, p.z)) continue;
                Fire(EvIceFar, p, 7001 + k, 0.8f + 0.2f * (float)rng.NextDouble(), 0.85f + 0.3f * (float)rng.NextDouble()); IceCalls++;
                return;
            }
        }

        // ------------------------------------------------------------------ the hares and terns' places (DesertCritters, AmbientLife)
        /// <summary>DesertCritters on level 10: the hares' roam mask (1 m cells: walkable ground of the rules, not by an object) and three burrows
        /// in the deep snow fields by the pines, 30 m apart.</summary>
        public static void HareMask(ZGame g, out bool[] mask, out int w, out int h, ref int cells)
        {
            var map = g.World.Map; w = map.width * 2; h = map.height * 2; mask = new bool[w * h];
            var blocked = new HashSet<int>();
            foreach (var o in g.World.Objects)
                if (!o.Destroyed && (o.Kind == ZKind.MapItem || o.Kind == ZKind.Building || o.Kind == ZKind.Cannon))
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) blocked.Add(((o.LocY >> 4) + dy) * 1000 + (o.LocX >> 4) + dx);
            for (int ty = 0; ty < map.height; ty++)
                for (int tx = 0; tx < map.width; tx++)
                {
                    if (map.ClassAt(tx, ty) != ZClass.Ground || !g.World.Path.TilePassable(tx, ty, true) || blocked.Contains(ty * 1000 + tx)) continue;
                    for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) { mask[(ty * 2 + j) * w + tx * 2 + i] = true; cells++; }
                }
        }

        public static void HareHomes(ZGame g, bool[] mask, int w, int h, out Vector2[] homes, out int[] count, out bool[] snake)
        {
            var picked = new List<Vector2>();
            var aims = new List<Vector2>();
            foreach (var o in g.World.Objects) if (o.Kind == ZKind.MapItem && (o.Type == "map_object2" || o.Type == "map_object3")) aims.Add(new Vector2((o.LocX >> 4) * 2 + 1, -((o.LocY >> 4) * 2 + 1)));
            if (aims.Count == 0) aims.Add(g.ConvertedArcticIce == null
                ? new Vector2(90f, -110f) : new Vector2(w * .5f, -h * .5f));
            bool Free(int cx, int cz, int r) { for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) { int x = cx + i, z = cz + j; if (x < 0 || z < 0 || x >= w || z >= h || !mask[z * w + x]) return false; } return true; }
            foreach (var a in aims)
            {
                if (picked.Count >= 3) break;
                bool far = true; foreach (var q in picked) if ((q - a).sqrMagnitude < 30f * 30f) { far = false; break; }
                if (!far) continue;
                Vector2 best = Vector2.zero; float bd = float.MaxValue;
                for (int z = 0; z < h; z += 2)
                    for (int x = 0; x < w; x += 2)
                    {
                        var c = new Vector2(x + 0.5f, -(z + 0.5f)); float d = (c - a).sqrMagnitude;
                        if (d < 6f * 6f || d > 22f * 22f || d >= bd || !Free(x, z, 4)) continue;
                        bd = d; best = c;
                    }
                if (bd < float.MaxValue) picked.Add(best);
            }
            homes = picked.ToArray(); count = new int[homes.Length]; snake = new bool[homes.Length];
            for (int i = 0; i < count.Length; i++) count[i] = 2;
            Debug.Log($"[OpenZ] {g.level} hares: {homes.Length} burrows at " + string.Join(", ", System.Array.ConvertAll(homes, v => $"({v.x:F0}, {v.y:F0})")));
        }

        /// <summary>The hare's white winter coat (the desert hare's own model and moves).</summary>
        public static void HareCoat(Material fur, Material burrow)
        {
            if (fur && OzL10LifeR3.HareLook) { DetailKit.F(fur, "_UseVertexColor", 1f); DetailKit.C(fur, "_BaseColor", Color.white); }   // kit l10_u7u8 round 3: its own markings, recoloured per hare (OzL10LifeR3.HareDress)
            else if (fur) { DetailKit.F(fur, "_UseVertexColor", 0f); DetailKit.C(fur, "_BaseColor", new Color(0.78f, 0.78f, 0.76f, 1f)); }   // a warm off-white: pure white vanished on the snow at 35 m (27 Nov Play)
            if (burrow) { DetailKit.F(burrow, "_UseVertexColor", 0f); DetailKit.C(burrow, "_BaseColor", new Color(0.80f, 0.85f, 0.92f, 1f)); }
        }

        static Vector4[] tPerch; static Vector3[] tCircle; static int[] tHome; static bool[] tStart; static bool saved;
        /// <summary>AmbientLife's seagull places: level 17's quays everywhere but on level 10, where the white terns circle over the open
        /// water and land on the shore beside it. The first call keeps level 17's own arrays; every other level gets them back.</summary>
        // Each stored shoreline point is a dry map tile with a dry approach
        // and a tested flight direction out over the adjoining channel.
        static bool Shores(string level,ref Vector4[] perches,ref Vector3[] circles,
                            ref int[] home,ref bool[] startPerched)
        {
            switch(level)
            {
                case "L09":
                    perches=new[]{new Vector4(41f,-57f,1f,0f),
                        new Vector4(155f,-81f,-1f,0f),
                        new Vector4(105f,-143f,0f,1f),
                        new Vector4(51f,-59f,-1f,0f),
                        new Vector4(147f,-79f,1f,0f),
                        new Vector4(109f,-135f,-1f,0f),
                        new Vector4(47f,-49f,0f,-1f),
                        new Vector4(145f,-87f,1f,0f),
                        new Vector4(117f,-139f,1f,0f),
                        new Vector4(59f,-65f,0f,-1f),
                        new Vector4(149f,-69f,1f,0f),
                        new Vector4(93f,-129f,-1f,0f)};
                    circles=new[]{new Vector3(45f,-63f,10f), new Vector3(151f,-81f,9f), new Vector3(105f,-137f,9f)};
                    break;
                case "L11":
                    perches=new[]{new Vector4(51f,-61f,0f,-1f),
                        new Vector4(145f,-101f,0f,1f),
                        new Vector4(53f,-183f,1f,0f),
                        new Vector4(41f,-65f,1f,0f),
                        new Vector4(153f,-101f,0f,1f),
                        new Vector4(61f,-193f,0f,1f),
                        new Vector4(49f,-79f,0f,1f),
                        new Vector4(149f,-93f,0f,-1f),
                        new Vector4(65f,-183f,-1f,0f),
                        new Vector4(45f,-55f,-1f,0f),
                        new Vector4(157f,-93f,-1f,0f),
                        new Vector4(51f,-191f,1f,0f)};
                    circles=new[]{new Vector3(47f,-67f,10f), new Vector3(145f,-99f,8f), new Vector3(59f,-185f,10f)};
                    break;
                case "L12":
                    perches=new[]{new Vector4(47f,-127f,0f,1f),
                        new Vector4(77f,-105f,0f,-1f),
                        new Vector4(49f,-85f,0f,-1f),
                        new Vector4(39f,-123f,1f,0f),
                        new Vector4(79f,-117f,0f,1f),
                        new Vector4(55f,-93f,-1f,0f),
                        new Vector4(55f,-125f,0f,1f),
                        new Vector4(71f,-113f,1f,0f),
                        new Vector4(41f,-81f,0f,-1f),
                        new Vector4(35f,-107f,1f,0f),
                        new Vector4(85f,-107f,0f,-1f),
                        new Vector4(33f,-81f,0f,-1f)};
                    circles=new[]{new Vector3(45f,-121f,10f), new Vector3(77f,-111f,10f), new Vector3(47f,-89f,9f)};
                    break;
                case "L18":
                    perches=new[]{new Vector4(63f,-79f,1f,0f),
                        new Vector4(179f,-101f,1f,0f),
                        new Vector4(147f,-137f,0f,1f),
                        new Vector4(73f,-79f,-1f,0f),
                        new Vector4(189f,-97f,-1f,0f),
                        new Vector4(137f,-135f,0f,1f),
                        new Vector4(73f,-87f,-1f,0f),
                        new Vector4(179f,-93f,1f,0f),
                        new Vector4(157f,-135f,0f,1f),
                        new Vector4(73f,-71f,-1f,0f),
                        new Vector4(189f,-121f,-1f,0f),
                        new Vector4(149f,-103f,0f,-1f)};
                    circles=new[]{new Vector3(67f,-79f,9f), new Vector3(185f,-103f,9f), new Vector3(147f,-127f,14f)};
                    break;
                case "L19":
                    perches=new[]{new Vector4(91f,-45f,0f,-1f),
                        new Vector4(169f,-179f,0f,-1f),
                        new Vector4(217f,-107f,-1f,0f),
                        new Vector4(79f,-53f,0f,1f),
                        new Vector4(169f,-193f,0f,1f),
                        new Vector4(207f,-105f,1f,0f),
                        new Vector4(83f,-41f,0f,-1f),
                        new Vector4(163f,-185f,1f,0f),
                        new Vector4(207f,-113f,1f,0f),
                        new Vector4(89f,-53f,0f,1f),
                        new Vector4(177f,-179f,0f,-1f),
                        new Vector4(217f,-99f,-1f,0f)};
                    circles=new[]{new Vector3(85f,-49f,10f), new Vector3(169f,-185f,11f), new Vector3(213f,-105f,9f)};
                    break;
                default:return false;
            }
            home=new[]{0,0,1,1,2};
            startPerched=new[]{true,false,true,false,false};
            Debug.Log($"[OpenZ] {level} {(OzFrontier.Polar(level)?"terns":"gulls")}: {circles.Length} circles, {perches.Length} shoreline perches");
            return true;
        }

        public static bool TernPlaces(ZGame g, string level, ref Vector4[] perches, ref Vector3[] circles, ref int[] home, ref bool[] startPerched)
        {
            if (!saved) { saved = true; tPerch = perches; tCircle = circles; tHome = home; tStart = startPerched; }
            perches = tPerch; circles = tCircle; home = tHome; startPerched = tStart;
            if (!Terns || !On || !OzWinter.View(g) || g.World == null) return false;
            var map = g.World.Map;
            var aims = new[] { new Vector2(90f, -50f), new Vector2(150f, -160f), new Vector2(30f, -150f) };
            if (g.ConvertedArcticIce != null)
                for (int i = 0; i < aims.Length; i++)
                    aims[i] = Vector2.Scale(aims[i], new Vector2(map.width / 90f, map.height / 110f));
            var cs = new List<Vector3>(); var ps = new List<Vector4>();
            foreach (var a in aims)
            {
                Vector2 best = Vector2.zero; float bd = float.MaxValue;
                for (int ty = 1; ty < map.height - 1; ty++)
                    for (int tx = 1; tx < map.width - 1; tx++)
                    {
                        var c = new Vector2(tx * 2 + 1, -(ty * 2 + 1)); float d = (c - a).sqrMagnitude;
                        if (d < bd && OpenWater(g, c.x, c.y)) { bd = d; best = c; }
                    }
                if (bd < 60f * 60f && (g.ConvertedArcticIce == null ||
                    !cs.Exists(c => (new Vector2(c.x, c.y) - best).sqrMagnitude < 24f * 24f)))
                    cs.Add(new Vector3(best.x, best.y, 12f));
            }
            if (cs.Count == 0) return false;
            var dirs = new[] { new Vector2Int(0, 1), new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(-1, 0) };
            foreach (var c in cs)
            {
                int got = 0;
                for (int r = 2; r < 30 && got < 4; r++)
                    for (int ty = Mathf.FloorToInt(-c.y / 2f) - r; ty <= Mathf.FloorToInt(-c.y / 2f) + r && got < 4; ty += Mathf.Max(1, r))
                        for (int tx = Mathf.FloorToInt(c.x / 2f) - r; tx <= Mathf.FloorToInt(c.x / 2f) + r && got < 4; tx += Mathf.Max(1, r))
                        {
                            if (tx < 1 || ty < 1 || tx >= map.width - 1 || ty >= map.height - 1 || map.ClassAt(tx, ty) != ZClass.Ground || !g.World.Path.TilePassable(tx, ty, true)) continue;
                            foreach (var d in dirs)
                            {
                                float wx = (tx + d.x) * 2 + 1, wz = -((ty + d.y) * 2 + 1);
                                if (!OpenWater(g, wx, wz)) continue;
                                var face = new Vector2(d.x, -d.y);
                                var pt = new Vector2(tx * 2 + 1 + face.x * 0.7f, -(ty * 2 + 1) + face.y * 0.7f);
                                for (int s = 0; s < 10 && g.GroundY(pt.x, pt.y) < 0.15f; s++) pt -= face * 0.4f;   // inland onto dry ground (the shore runs down under the water line)
                                if (g.GroundY(pt.x, pt.y) < 0.15f) continue;
                                bool near = false; foreach (var q in ps) if ((new Vector2(q.x, q.y) - pt).sqrMagnitude < 8f * 8f) { near = true; break; }
                                if (near) continue;
                                ps.Add(new Vector4(pt.x, pt.y, face.x, face.y)); got++; break;
                            }
                        }
            }
            circles = cs.ToArray(); perches = ps.ToArray();
            home = new int[5]; startPerched = new bool[5];
            for (int i = 0; i < 5; i++) { home[i] = i % circles.Length; startPerched[i] = i % 2 == 0; }
            Debug.Log($"[OpenZ] L10 terns (kit l10_u7u8): {circles.Length} circles over open water, {perches.Length} shore perches");
            return perches.Length > 0;
        }

        // ------------------------------------------------------------------ the dent stamp (OzL10Trails, kind Dent)
        static Texture2D dentH, dentP;
        /// <summary>A blast dent: a bowl 0.30 m deep at the centre with a thrown rim (+0.07 m) at 0.85-1.15 of the radius, packed in the
        /// bowl; the stamp spans 1.25 radii each side (s = 0.5 + h / 0.8, the trail picture's code). Made once, in code.</summary>
        public static Texture2D DentStamp(bool packed)
        {
            if (packed ? dentP : dentH) return packed ? dentP : dentH;
            const int N = 128;
            var th = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { name = "L10_Dent_h", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var tp = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { name = "L10_Dent_packed", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var ch = new Color32[N * N]; var cp = new Color32[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float x = (i + 0.5f) / N * 2.5f - 1.25f, y = (j + 0.5f) / N * 2.5f - 1.25f;
                    float ang = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y) * (1f + 0.06f * Mathf.Sin(ang * 5f + 1.3f) + 0.04f * Mathf.Sin(ang * 9f));
                    float bowl = r < 1f ? -0.30f * (1f - r * r) * (1f - r * r) : 0f;
                    float rim = 0.07f * Mathf.Exp(-Mathf.Pow((r - 1.0f) / 0.14f, 2f));
                    float edge = Mathf.Clamp01((1.25f - r) / 0.12f);
                    float s = Mathf.Clamp01(0.5f + (bowl + rim) * edge / 0.8f);
                    byte b = (byte)Mathf.RoundToInt(s * 255f);
                    ch[j * N + i] = new Color32(b, b, b, 255);
                    byte pk = (byte)Mathf.RoundToInt(Mathf.Clamp01(r < 1f ? 0.55f * (1f - r) + 0.1f : 0f) * 255f);
                    cp[j * N + i] = new Color32(pk, pk, pk, 255);
                }
            th.SetPixels32(ch); th.Apply(false, true); tp.SetPixels32(cp); tp.Apply(false, true);
            dentH = th; dentP = tp;
            return packed ? dentP : dentH;
        }

        public static string Status() => I ? $"[L10 life] pines {BoundPines} (puffs {Puffs}, falls {Falls}, landed {Landed}, sunk {Sunk}), igloos {BoundIgloos} (broken {IglooBreaks}), dents {DentsMade}, ice calls {IceCalls}" : "L10 life not running";
    }
}

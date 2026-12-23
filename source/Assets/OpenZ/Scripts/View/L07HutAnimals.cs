// OpenZ (GPL-3.0) - version 1.3, item 12 part B: the animals of level 7's stone huts. View only: no rule reads this file.
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                          
                                                                                                                                         
                                                                              
                            
                                                                                                                                               
                                                                                                                                            
                                                                             
                                                                                                                                            
                                                                                                             
                                                                                                                                              
                                                                                                      
                                                                                                                                             
                                                                                                                                         
                                                        
               
                                                                                                                                           
                                                                                                                                              
                                                                                                                                            
                                                                                                                                               
                                                                                                     
                  
    [DefaultExecutionOrder(76)]
    public sealed partial class L07HutAnimals : MonoBehaviour   // 1.6 kit l10_u7u8: + L07HutAnimals.Penguin.cs
    {
        public static L07HutAnimals I { get; private set; }
        public static bool AutoBoot = true;
        /// <summary>1.6 kit l10_u3: penguins on level 10 (3 to 5 per igloo, colonies on the shore); off = no animals there.</summary>
        public static bool Penguins = true;
        public const string Res = "OpenZ/Critters/";
        public bool playSounds = true;
        public int perHut = 2, seed = 1996;
        public float fleeRobot = 7f, fleeVehicle = 12f;
        [Tooltip("seconds an animal stays in (random in range); x 1/3 while the camera looks at its hut")] public Vector2 inside = new Vector2(10f, 35f);
        public Vector2 respawn = new Vector2(100f, 200f);
                                                                                                      
        public static int Out, CameOut, WentHome, Ran, Looked, Killed;
        /// <summary>What this run could not load: one line each, empty when all is in.</summary>
        public static readonly List<string> Missing = new List<string>();

        public enum Kind { Raptor, MiniRaptor, PigDino, YellowWorm, Penguin }
        const float Fps = 24f, LieFor = 5f, SinkFor = 1f;

                                                                                                                                             
                                                                        
        sealed class Spec
        {
            public string name, model, tex, head, tail, sndWalk, sndRun, sndLook, sndDie;
            public float scale, walk, run, walkRate = 1f, runRate = 1f, roam, pitch = 1f, smooth;
                                                                                                                                                         
                                                                                                                                                              
            public float[] walkFeet, runFeet;
            public int wa, wb, ra, rb, la, lb, ia, ib, da, db;
                                                                                                                           
            public int last;
        }
        static Spec Biped(string name, string tex, float scale, float rate, float pitch) => new Spec
        {
            name = name, model = "Raptor", tex = tex, head = "head", tail = "tail_2", scale = scale, walk = 0.9f, run = 4f, walkRate = rate, runRate = rate, roam = 10f, pitch = pitch,
            walkFeet = new[] { 0f, 0.5f }, runFeet = new[] { 0f }, smooth = 0.2f, sndWalk = "critter_l07_walk", sndRun = "critter_l07_run", sndLook = "critter_l07_raptor_look", sndDie = "critter_l07_raptor_die",
            wa = 1, wb = 25, ra = 31, rb = 43, la = 51, lb = 110, ia = 111, ib = 170, da = 181, db = 200
        };
        static readonly Spec[] Kinds =
        {
            Biped("raptor", "raptor_tex", 1f, 1f, 1f),
            Biped("mini raptor", "raptor_mini_tex", 0.55f, 1.3f, 1.35f),
            new Spec
            {
                name = "pig dino", model = "PigDino", tex = "pigdino_tex", head = "head", tail = "tail_2", scale = 1f, walk = 0.36f, run = 1.57f, roam = 8f, walkFeet = new[] { 0f, 0.25f, 0.5f, 0.75f }, runFeet = new[] { 0f }, smooth = 0.14f,
                sndWalk = "critter_l07_walk", sndRun = "critter_l07_run", sndLook = "critter_l07_pig_look", sndDie = "critter_l07_pig_die",
                wa = 1, wb = 25, ra = 31, rb = 43, la = 51, lb = 110, ia = 111, ib = 170, da = 181, db = 200
            },
            new Spec
            {
                name = "yellow worm", model = "YellowWorm", tex = "yellowworm_tex", head = "head", tail = "body_01", scale = 1f, walk = 0.22f, run = 0.22f, runRate = 3f, roam = 5f, walkFeet = new[] { 0f, 0.5f }, runFeet = new[] { 0f, 0.5f }, smooth = 0.3f,
                sndWalk = "critter_l07_worm_crawl", sndRun = "critter_l07_worm_crawl", sndLook = "critter_l07_worm_look", sndDie = "critter_l07_worm_die",
                wa = 1, wb = 49, ra = 1, rb = 49, la = 61, lb = 100, ia = 61, ib = 61, da = 111, db = 125
            },
            new Spec   // 1.6 kit l10_u3: the level 10 penguin (penguin kit: waddle 0.267 m/s, panic 1.067 m/s, feet at 0 and 0.5 of each loop)
            {
                name = "penguin", model = "Penguin", tex = "penguin_tex", head = "head", tail = "tail_1", scale = OzL10LifeR3.PenguinScale /* kit l10_u7u8 round 3: 1.45, readable at 35-70 m */, walk = 0.267f, run = 1.067f, roam = 7f, pitch = 1.3f,
                walkFeet = new[] { 0f, 0.5f }, runFeet = new[] { 0f, 0.5f }, smooth = 0.2f, sndWalk = "critter_l10_penguin_step", sndRun = "critter_l10_penguin_step", sndLook = "critter_l10_penguin_look", sndDie = "critter_l10_penguin_die",   /* 1.6 kit l10_u7u8: its own sounds (snow steps, calls) */
                wa = 1, wb = 25, ra = 31, rb = 43, la = 51, lb = 110, ia = 111, ib = 170, da = 181, db = 200, last = 340                                                                         
            },
        };

        ZGame game; Camera cam; RtsCamera rts; Transform root; DetailKit.Bits bits; float clock, unitsT; bool subscribed;
        readonly List<Vector3> unitPos = new List<Vector3>(); readonly List<bool> unitVeh = new List<bool>(); readonly List<Vector3> obs = new List<Vector3>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        Vector3 lastBlast; float lastBlastT = -99f; Vector3 shotA, shotB; float shotT = -99f;

        sealed class Hut { public int id, tx, ty; public Vector3 pos, door; public bool broken, colony, outside; }   // 1.6 kit l10_u3: colony = a penguin colony's place (no hut)
        readonly List<Hut> huts = new List<Hut>();

        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => TryAttach(); }
            TryAttach();
        }

        public static void TryAttach()
        {
            if (!AutoBoot || !ZGame.I || !(OzVolcanic.Is(ZGame.I.level) || Penguins && (OzWinter.Is(ZGame.I.level) || OzFrontier.Polar(ZGame.I.level))) || FindFirstObjectByType<L07HutAnimals>()) return;   // 1.6 kit l10_u3
            new GameObject("L07HutAnimals").AddComponent<L07HutAnimals>();
        }

        void Awake() { I = this; }

        void Start()
        {
            game = ZGame.I ? ZGame.I : FindFirstObjectByType<ZGame>();
            if (!game || game.World == null || !(OzVolcanic.Is(game.level) || Penguins && (OzWinter.Is(game.level) || OzFrontier.Polar(game.level)))) { enabled = false; return; }   // 1.6 kit l10_u3
            bool winter = OzWinter.Is(game.level) || OzFrontier.Polar(game.level);
            cam = Camera.main; rts = cam ? cam.GetComponent<RtsCamera>() : FindFirstObjectByType<RtsCamera>();
            root = new GameObject("L07HutAnimals_Root").transform; root.SetParent(transform, false);
            Out = CameOut = WentHome = Ran = Looked = Killed = 0; Missing.Clear();
            bits = new DetailKit.Bits(new[] { new Color(0.42f, 0.30f, 0.20f), new Color(0.32f, 0.44f, 0.16f), new Color(0.74f, 0.62f, 0.2f) });
            foreach (var o in game.World.Objects)
            {
                if (o.Kind != ZKind.MapItem || o.Type != "hut" || o.Destroyed) continue;
                var h = new Hut { id = o.Id, tx = o.LocX >> 4, ty = o.LocY >> 4 };
                h.pos = new Vector3(h.tx * 2f + 1f, 0f, -(h.ty * 2f + 1f)); h.pos.y = game.GroundY(h.pos.x, h.pos.z);
                if (OzFrontier.Polar(game.level))
                {
                    if(!OzFrontier.RestingPlace(game,h.pos,out var yard))continue;
                    h.pos=yard;
                    h.tx=Mathf.FloorToInt(yard.x*.5f);
                    h.ty=Mathf.FloorToInt(-yard.z*.5f);
                    h.door=yard; h.outside=true;
                }
                else h.door = DoorOf(h);
                huts.Add(h);
            }
            if (winter) AddColonies();   // 1.6 kit l10_u3
            Missing.AddRange(FileFaults());
            foreach (var line in Missing) Debug.LogWarning("[OpenZ] L07HutAnimals MISSING: " + line + ": those animals stay out, check menu OpenZ/L07 Lava/Checks/Hut animal files fails");
            for (int i = 0; i < huts.Count; i++)
                for (int k = 0, per = winter ? (OzFrontier.Polar(game.level) ? (huts[i].colony ? 4+i%2 : 2+i%2) : huts[i].colony ? 6 + i % 3 : 3 + i % 3) : perHut; k < per; k++)   // 1.6 kit l10_u3: penguins 3-5 per igloo, 6-8 per colony
                {
                    var kind = winter ? Kind.Penguin : (Kind)((i % 2) * 2 + k % 2);                                                // hut 0 raptor + mini, hut 1 pig + worm, and on
                    var a = NewAnimal(i, kind, all.Count); if (a != null) all.Add(a);
                }
            if (winter) PenguinSetup();   // 1.6 kit l10_u7u8: shore places, far copy, no skinning off screen
            if (winter) foreach(var a in all)
                if(huts[a.hut].outside)ComeOut(a,huts[a.hut]);
            if (winter) foreach (var a in all) if (huts[a.hut].colony) { ComeOut(a, huts[a.hut]); if (PenColonyFlat(a)) { PenCalmScatter(a, huts[a.hut]); continue; } a.pos += new Vector3(Rf(a.rng, -2.5f, 2.5f), 0f, Rf(a.rng, -2.5f, 2.5f)); a.pos.y = Ground(a.pos.x, a.pos.z); if (PenColonyFlat(a)) { a.leg = 0; a.yaw = a.drawYaw = Rf(a.rng, 0f, 360f); Set(a, St.Idle, Rf(a.rng, 0.5f, 4f)); } }   // 1.6 kit l10_u3: a colony is out from the start; kit l10_polish_life: idle where it stands (it no longer walks back to the middle first)
            FxManager.Exploded += OnExplosion; subscribed = true;
            Debug.Log($"[OpenZ] L07HutAnimals: {all.Count} animals in {huts.Count} huts, {Missing.Count} files missing");
        }

        void OnDestroy()
        {
            if (subscribed) FxManager.Exploded -= OnExplosion;
            foreach (var a in all) a.rig.Dispose();
            if (root) Destroy(root.gameObject);
            foreach (var m in mats.Values) if (m) Destroy(m);
            if (I == this) I = null;
        }

        /// <summary>The door side of a hut: the hut model has its door toward the game camera (-Z, the huts stand at yaw 0); where that
        /// tile is shut, the next free side.</summary>
        Vector3 DoorOf(Hut h)
        {
            foreach (var d in new[] { Vector3.back, Vector3.right, Vector3.left, Vector3.forward })
            {
                var p = h.pos + d * 1.7f;
                if (WalkTile(h, p.x, p.z)) { p.y = game.GroundY(p.x, p.z); return p; }
            }
            return h.pos + Vector3.back * 1.7f;
        }

        static float Rf(System.Random g, float a, float b) => a + (float)g.NextDouble() * (b - a);

                                                                                                                                     
                                                                                                                                         
                                                                                                                                        
                                                                            
        void AddColonies()
        {
            var map = game.World.Map; var cand = new List<Vector2Int>();
            for (int ty = 2; ty < map.height - 2; ty++)
                for (int tx = 2; tx < map.width - 2; tx++)
                {
                    if (map.ClassAt(tx, ty) != ZClass.Ground || !game.World.Path.TilePassable(tx, ty, true)) continue;
                    int w = 0;
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (map.ClassAt(tx + dx, ty + dy) == ZClass.Water) w++;
                    if (w >= 7 && w <= 16 && (!OzFrontier.Polar(game.level) ||
                    (!ZIceRun.Near(tx*2+1,-ty*2-1,4.5f) || game.level!="L09") &&
                    OzFrontier.Active && OzFrontier.Active.Peninsula(tx*2+1,-ty*2-1))) cand.Add(new Vector2Int(tx, ty));
                }
            var picked = new List<Vector3>();
            var aims = new[] { new Vector3(90f, 0f, -50f), new Vector3(150f, 0f, -60f), new Vector3(30f, 0f, -70f), new Vector3(90f, 0f, -165f), new Vector3(150f, 0f, -160f), new Vector3(30f, 0f, -150f) };
            if(OzFrontier.Polar(game.level))
            {
                // Three widely separated families, in addition to the animals in each hut.
                aims=new[]{new Vector3(map.width*.43f,0,-map.height*.54f),
                           new Vector3(map.width*1.52f,0,-map.height*.99f),
                           new Vector3(map.width*.72f,0,-map.height*1.54f)};
            }
            foreach (var aim in aims)
            {
                Vector3 best = Vector3.zero; float bd = float.MaxValue; int bt = -1;
                for (int c = 0; c < cand.Count; c++)
                {
                    var p = new Vector3(cand[c].x * 2f + 1f, 0f, -(cand[c].y * 2f + 1f));
                    bool ok = true;
                    foreach (var q in picked) if (Flat(p, q) < 30f * 30f) { ok = false; break; }
                    if (ok) foreach (var h in huts) if (Flat(p, h.pos) < 14f * 14f) { ok = false; break; }
                    float d = Flat(p, aim);
                    if (ok && d < bd) { bd = d; best = p; bt = c; }
                }
                if (bt < 0 || bd > 45f * 45f) continue;
                picked.Add(best);
                var hc = new Hut { id = -1, tx = cand[bt].x, ty = cand[bt].y, pos = best, colony = true };
                hc.pos.y = game.GroundY(hc.pos.x, hc.pos.z); hc.door = hc.pos;
                huts.Add(hc);
            }
            Debug.Log($"[OpenZ] L10 penguins (kit l10_u3): {picked.Count} colonies at " + string.Join(", ", picked.ConvertAll(p => $"({p.x:F0}, {p.z:F0})")));
        }
        static float Flat(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return dx * dx + dz * dz; }
        float Ground(float x, float z) => game.GroundY(x, z);
        bool Visible(Vector3 p) => DetailKit.OnScreen(cam, p, 0.1f) && (!rts || rts.height < 140f);

        // ------------------------------------------------------------------ files
        /// <summary>The files the animals need, checked by loading them: one line per fault, none when all is in. Also called by the check
        /// menu outside Play.</summary>
        public static List<string> FileFaults()
        {
            var bad = new List<string>(); var seen = new HashSet<string>();
            foreach (var s in Kinds)
            {
                if (!Resources.Load<Texture2D>(Res + s.tex)) bad.Add("picture Resources/" + Res + s.tex);
                if (!seen.Add(s.model)) continue;
                var prefab = Resources.Load<GameObject>(Res + s.model);
                if (!prefab) { bad.Add("model Resources/" + Res + s.model + ".fbx"); continue; }
                if (!L16AnimalKit.Find(prefab.transform, s.head)) bad.Add(s.model + ": bone " + s.head);
                if (!L16AnimalKit.Find(prefab.transform, s.tail)) bad.Add(s.model + ": bone " + s.tail);
                var clip = TakeOf(s.model);
                if (!clip) bad.Add(s.model + ": no take");
                else if (clip.length < (s.db - 1) / Fps - 0.05f) bad.Add(s.model + ": take " + clip.length.ToString("F2") + " s, needs " + ((s.db - 1) / Fps).ToString("F2") + " s");
            }
            return bad;
        }

        static AnimationClip TakeOf(string model)
        {
            foreach (var c in Resources.LoadAll<AnimationClip>(Res + model)) if (c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        Material MatOf(Spec s)
        {
            if (mats.TryGetValue(s.tex, out var m)) return m;
            m = new Material(DetailKit.Lit) { name = "L07Animal_" + s.tex, hideFlags = HideFlags.DontSave };
            var tex = Resources.Load<Texture2D>(Res + s.tex);
            if (tex) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); else m.mainTexture = tex; }
            DetailKit.F(m, "_UseVertexColor", 0f); DetailKit.F(m, "_TeamMode", 0f); DetailKit.F(m, "_Degreen", 0f); DetailKit.F(m, "_Stylize", 1f); DetailKit.F(m, "_Degrime", 0f); DetailKit.F(m, "_FlatShade", 0f);
            DetailKit.F(m, "_SoftFill", 0.2f); DetailKit.F(m, "_AmbientBoost", 1f); DetailKit.F(m, "_Smoothness", s.smooth); DetailKit.F(m, "_Metallic", 0f); DetailKit.F(m, "_RimPower", 3.4f); DetailKit.F(m, "_NightClass", 0f);
            DetailKit.F(m, "_SnowOff", 1f);   // 1.6 kit l10_u3: no snow layer on animals
            DetailKit.C(m, "_KeyWarm", new Color(1.06f, 1f, 0.92f, 1f)); DetailKit.C(m, "_RimColor", new Color(0.5f, 0.46f, 0.38f, 1f));
            DetailKit.C(m, "_BaseColor", Color.white); DetailKit.C(m, "_EmissionColor", Color.black);
            mats[s.tex] = m;
            return m;
        }

        // ------------------------------------------------------------------ a model posed by time (L16AnimalKit.Rig with one take)
        sealed class Rig
        {
            public Transform root, orient, model; public Renderer[] rends; public float len, shift;
            // The rig root is only written here. A stationary colony should not dirty
            // all of its hidden bones and shadows on every frame. Still advance motion,
            // fleeing, sounds and animation phases even over the far edge of the camera.
            Vector3 lastPos;
            float lastPitch, lastYaw, lastScale;
            bool placed;
            public void Place(Vector3 pos, float pitch, float yaw, float size)
            {
                if (!placed || !pos.Equals(lastPos) || yaw != lastYaw || pitch != lastPitch)
                    root.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, 0f));
                if (!placed || size != lastScale) root.localScale = Vector3.one * size;
                lastPos = pos; lastPitch = pitch; lastYaw = yaw; lastScale = size; placed = true;
            }
            PlayableGraph graph; AnimationMixerPlayable mix; AnimationClipPlayable a, b; bool shown = true;

            public static Rig Make(Spec s, string name, Transform parent, Material mat)
            {
                var prefab = Resources.Load<GameObject>(Res + s.model); var clip = TakeOf(s.model);
                if (!prefab || !clip) return null;
                var r = new Rig { root = new GameObject(name).transform, len = clip.length };
                r.root.SetParent(parent, false);
                // the turn that makes a file face +Z lives on its own node: the take keys the model's own root
                r.orient = new GameObject("Orient").transform; r.orient.SetParent(r.root, false);
                var go = Instantiate(prefab, r.orient, false); go.name = "Model"; r.model = go.transform;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
                r.rends = go.GetComponentsInChildren<Renderer>(true);
                foreach (var rd in r.rends)
                {
                    var arr = new Material[Mathf.Max(1, rd.sharedMaterials.Length)];
                    for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                    rd.sharedMaterials = arr; rd.receiveShadows = true; rd.shadowCastingMode = ShadowCastingMode.On;
                    if (rd is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                }
                var head = L16AnimalKit.Find(r.model, s.head); var tail = L16AnimalKit.Find(r.model, s.tail);
                if (head && tail)
                {   // whatever the axis import did: head ahead of the tail along +Z, to the nearest quarter turn
                    var d = r.root.InverseTransformPoint(head.position) - r.root.InverseTransformPoint(tail.position);
                    float turn = Mathf.Round(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg / 90f) * 90f;
                    r.orient.localRotation = Quaternion.Euler(0f, -turn, 0f);
                }
                int lastF = PenguinCalm && s.last > 0 ? s.last : s.db;                                                                                                                                                         
                r.shift = Mathf.Max(0f, Mathf.Round((clip.length - (lastF - 1) / Fps) * Fps));                 // the take starts a frame early on some imports (AmbientLife.MakeRig)
                var an = go.GetComponent<Animator>(); if (!an) an = go.AddComponent<Animator>();
                an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                r.graph = PlayableGraph.Create("OpenZ." + name);
                r.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(r.graph, "L07Animal", an);
                r.mix = AnimationMixerPlayable.Create(r.graph, 2);
                r.a = AnimationClipPlayable.Create(r.graph, clip); r.b = AnimationClipPlayable.Create(r.graph, clip);
                r.a.SetApplyFootIK(false); r.b.SetApplyFootIK(false); r.a.SetSpeed(0.0); r.b.SetSpeed(0.0);
                r.graph.Connect(r.a, 0, r.mix, 0); r.graph.Connect(r.b, 0, r.mix, 1);
                r.mix.SetInputWeight(0, 1f); r.mix.SetInputWeight(1, 0f);
                output.SetSourcePlayable(r.mix);
                r.graph.Play();
                return r;
            }

            public void Show(bool on) { if (on == shown) return; shown = on; for (int i = 0; i < rends.Length; i++) if (rends[i]) rends[i].enabled = on; }

            /// <summary>The take at time t, mixed with the moment it came from (share wFrom): state changes blend over 0.18 s.</summary>
            float poseA, poseB, poseWeight;
            bool poseReady;
            public void Pose(float t, float tFrom, float wFrom)
            {
                float at=Mathf.Clamp(t,0f,len),bt=Mathf.Clamp(tFrom,0f,len);
                if(poseReady && poseA==at && poseWeight==wFrom && (wFrom==0f || poseB==bt)) return;
                poseA=at; poseB=bt; poseWeight=wFrom; poseReady=true;
                a.SetTime(at); if(wFrom>0f)b.SetTime(bt);
                mix.SetInputWeight(0, 1f - wFrom); mix.SetInputWeight(1, wFrom);
                graph.Evaluate(0f);
            }

            public void Dispose() { if (graph.IsValid()) graph.Destroy(); }
        }

        // ------------------------------------------------------------------ an animal
        enum St { Hidden, Walk, Look, Idle, Alert, Run, Die, Gone, Slide, Dive, Under, Dizzy }   // 1.6 kit l10_u7u8: the penguin's own states
        sealed class Animal
        {
            public int hut, idx, leg; public Kind kind; public Spec s; public System.Random rng; public St st; public Rig rig;
            public float t, dur, animT, fromT, lastT, fade, yaw, drawYaw, pitch;
            public Vector3 pos, goal, threat;
        }
        // leg: 0 free, 1 out of the door, 2 on the way to the door, 3 in through the door
        readonly List<Animal> all = new List<Animal>();

        Animal NewAnimal(int hut, Kind kind, int idx)
        {
            var s = Kinds[(int)kind];
            var rig = Rig.Make(s, s.model + idx, root, MatOf(s));
            if (rig == null) return null;
            var a = new Animal { hut = hut, idx = idx, kind = kind, s = s, rig = rig, rng = new System.Random(seed * 41 + idx * 7919 + 17), st = St.Hidden, pos = huts[hut].pos };
            a.t = 2f + (float)a.rng.NextDouble() * 20f;
            rig.root.localScale = Vector3.one * s.scale; rig.Show(false);
            return a;
        }

        /// <summary>Walkable ground: a ground or road tile the rules call free for robots, or the hut's own tile.</summary>
        bool WalkTile(Hut h, float x, float z)
        {
            int tx = Mathf.FloorToInt(x / 2f), ty = Mathf.FloorToInt(-z / 2f);
            if (OzFrontier.ShelterAt(x,z))return false;
            if (tx == h.tx && ty == h.ty) return true;
            var map = game.World.Map;
            if (tx < 0 || ty < 0 || tx >= map.width || ty >= map.height) return false;
            var c = map.ClassAt(tx, ty);
            return (c == ZClass.Ground || c == ZClass.Road) && !map.LavaAt(tx, ty) && game.World.Path.TilePassable(tx, ty, true);
        }

        bool Walk(Animal a, Hut h, float x, float z)
        {
            if (!WalkTile(h, x, z)) return false;
            if (PenCalmHere(a) && !PenCalmDry(x, z)) return false;                                                                       
            float reach = a.s.roam + 6f;
            if (Flat(new Vector3(x, 0f, z), h.pos) > reach * reach) return false;
            if (PenFlee2Here(a)) return PenFlee2Keep(a, x, z);   // kit l10_penguin_flee2 (N34): a calm penguin may step away from a standing unit, never deeper into its flee circle
            for (int i = 0; i < obs.Count; i++) if (Flat(obs[i], new Vector3(x, 0f, z)) < 1.8f * 1.8f) return false;
            return true;
        }

        bool WalkLine(Animal a, Hut h, Vector3 from, Vector3 to)
        {
            var d = to - from; d.y = 0f; int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / 0.5f));
            for (int k = 1; k <= n; k++) { var p = from + d * (k / (float)n); if (!Walk(a, h, p.x, p.z)) return false; }
            return true;
        }

        bool HutGone(Hut h)
        {
            if (h.colony) return false;   // 1.6 kit l10_u3: a colony never breaks
            if (h.broken) return true;
            var o = game.World.Get(h.id);
            if (o == null || o.Destroyed) h.broken = true;
            return h.broken;
        }

        bool ThreatNear(Vector3 p, out Vector3 at)
        {
            at = Vector3.zero; float best = float.MaxValue; bool hit = false;
            for (int i = 0; i < unitPos.Count; i++)
            {
                float d = Flat(unitPos[i], p), r = unitVeh[i] ? fleeVehicle : fleeRobot;
                if (d < r * r && d < best) { best = d; at = unitPos[i]; hit = true; }
            }
            return hit;
        }

        void Set(Animal a, St st, float dur = 0f)
        {
            a.fromT = a.lastT; a.fade = 1f; a.animT = 0f; a.t = 0f; a.dur = dur; a.st = st;
        }

        void ComeOut(Animal a, Hut h)
        {
            a.pos = h.pos; a.leg = 1; a.goal = h.door; a.yaw = a.drawYaw = Mathf.Atan2(h.door.x - h.pos.x, h.door.z - h.pos.z) * Mathf.Rad2Deg;
            a.rig.Show(true); CameOut++; Set(a, St.Walk);
            if(h.outside)PenCalmScatter(a,h);
        }

        void Hide(Animal a) { a.st = St.Hidden; a.leg = 0; a.t = Rf(a.rng, inside.x, inside.y); a.rig.Show(false); }

        void Wander(Animal a, Hut h)
        {
            if (PenCalmHere(a)) { PenCalmWander(a, h); return; }                                                                             
            a.leg = 0;
            for (int k = 0; k < 12; k++)
            {
                float ang = Rf(a.rng, 0f, Mathf.PI * 2f), d = Rf(a.rng, 2f, PenRoam(a));   // 1.6 kit l10_u7u8: a colony huddles in a storm
                var g = h.pos + new Vector3(Mathf.Cos(ang) * d, 0f, Mathf.Sin(ang) * d);
                if (WalkLine(a, h, a.pos, g)) { a.goal = g; Set(a, St.Walk); return; }
            }
            Set(a, St.Idle, Rf(a.rng, 2f, 6f));
        }

        void GoHome(Animal a, St how) { a.leg = 2; a.goal = huts[a.hut].door; Set(a, how); }

        void Next(Animal a, Hut h)
        {
            if (PenCalmHere(a)) { PenCalmNext(a, h); return; }                                
            double r = a.rng.NextDouble();
            if (r < 0.2 && !h.colony && !h.outside && !HutGone(h)) GoHome(a, St.Walk);   // 1.6 kit l10_u3: a colony's penguins stay out
            else if (r < 0.55) StartLook(a);
            else if (r < 0.75) Set(a, St.Idle, Rf(a.rng, 2f, 6f));
            else Wander(a, h);
        }

        void StartLook(Animal a)
        {
            Set(a, St.Look, (a.s.lb - a.s.la) / Fps); Looked++;
            if (Visible(a.pos)) Snd(a, a.s.sndLook, 1f);
        }

        void StartRun(Animal a, Hut h)
        {
            var away = a.pos - a.threat; away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            var toDoor = h.door - a.pos; toDoor.y = 0f; Ran++;
            if (!h.colony && !h.outside && !HutGone(h) && toDoor.magnitude < 14f && (toDoor.magnitude < 1f || Vector3.Dot(toDoor.normalized, away) > -0.2f)) { GoHome(a, St.Run); return; }
            if (PenFlee2Here(a)) { PenFlee2Run(a, h); return; }   // kit l10_penguin_flee2 (N34): the way out round the full circle, own ground first
            if (a.kind == Kind.Penguin && PenguinMoves && !PenguinSimple && PenguinFlee(a, h)) return;   // 1.6 kit l10_u7u8: a penguin slides (to the water and dives, or away); kit l10_owner28b: not in the simple mode
            a.leg = 0;
            for (int k = 0; k < 7; k++)
            {
                var g = a.pos + Quaternion.Euler(0f, (k % 2 == 1 ? 1 : -1) * ((k + 1) / 2) * 30f, 0f) * away * Mathf.Min(9f, a.s.roam);
                if (WalkLine(a, h, a.pos, g)) { a.goal = g; Set(a, St.Run); return; }
            }
            Set(a, St.Idle, Rf(a.rng, 2f, 6f));
        }

        /// <summary>One step toward the goal. True on arrival, or when the way is shut.</summary>
        bool Move(Animal a, Hut h, float speed, float dt)
        {
            var to = a.goal - a.pos; to.y = 0f; float d = to.magnitude;
            if (d < 0.12f) return true;
            var dir = to / d;
            if (PenCalmHere(a) && d > 0.35f) speed *= PenFaceK(a, dir);                                                                                                                                                                                                                          
            var p = a.pos + dir * Mathf.Min(speed * dt, d);
            if (a.leg == 0 && !Walk(a, h, p.x, p.z)) return true;
            if (a.leg == 0 && PenCalmHere(a) && PenSepBlocked(a, p)) { PenSepStops++; return true; }                                                                          
            p.y = Ground(p.x, p.z); a.pos = p; if (a.kind != Kind.Penguin || !PenguinEase || d > 0.35f) a.yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;   // 1.6 kit l10_owner28: no new heading in the last 0.35 m
            return false;
        }

        void Arrived(Animal a, Hut h)
        {
            switch (a.leg)
            {
                case 1: Wander(a, h); return;
                case 2: if (HutGone(h)) { a.leg = 0; Next(a, h); } else { a.leg = 3; a.goal = h.pos; } return;
                case 3: Hide(a); WentHome++; return;
            }
            if (a.st == St.Run) { if (PenCalmHere(a)) PenCalmIdle(a, false); else Set(a, St.Idle, Rf(a.rng, 2f, 6f)); } else Next(a, h);                                                           
        }

        void Step(Animal a, float dt)
        {
            var h = huts[a.hut]; var s = a.s;
            a.animT += dt; a.fade = Mathf.Max(0f, a.fade - dt / 0.18f);
            if (a.kind == Kind.Penguin && penWater != null && PenguinStep(a, h, dt)) return;   // 1.6 kit l10_u7u8: slide, dive, under water, dizzy
            switch (a.st)
            {
                case St.Gone: a.t -= dt; if (a.t <= 0f) { a.st = St.Hidden; a.t = 1f; } return;
                case St.Hidden:
                    a.t -= dt * (Visible(h.pos) ? 3f : 1f);                                                // sooner while the camera looks at the hut
                    if (a.t > 0f) return;
                    if ((h.colony || h.outside) && Visible(h.pos)) { a.t = 2f; return; }   // 1.6 kit l10_u3: a colony's new penguin never pops in on screen
                    if (HutGone(h)) { a.t = 9999f; return; }
                    if (PenFlee2HoldIn(a, h)) { a.t = 4f + Rf(a.rng, 0f, 6f); return; }   // kit l10_penguin_flee2 (N34): stays inside while a robot / vehicle stands by the igloo door
                    if (ThreatNear(h.pos, out _) || clock - lastBlastT < 8f && Flat(lastBlast, h.pos) < 22f * 22f) { a.t = 4f + Rf(a.rng, 0f, 6f); return; }
                    ComeOut(a, h);
                    return;
                case St.Die:
                    if (a.animT >= LieFor + SinkFor) { a.rig.Show(false); a.st = St.Gone; a.t = Rf(a.rng, respawn.x, respawn.y); }
                    return;
            }
            if (a.leg != 1 && a.leg != 3 && (a.st == St.Walk || a.st == St.Look || a.st == St.Idle))
            {
                Vector3 th; bool byUnit = PenFlee2Here(a) ? PenFlee2Near(a, out th) : ThreatNear(a.pos, out th);   // kit l10_penguin_flee2 (N34): a standing robot / vehicle alerts a calm penguin too
                if (byUnit || (clock - lastBlastT < 0.3f && Flat(lastBlast, a.pos) < 16f * 16f) || (clock - shotT < 0.3f && DetailKit.DistPointSegment(a.pos + Vector3.up * 0.3f, shotA, shotB) < 3.5f))
                {
                    if (!byUnit) th = clock - lastBlastT < 0.3f ? lastBlast : shotA;
                    a.threat = th; a.leg = 0; Set(a, St.Alert, PenCalmHere(a) ? Rf(a.rng, 0.8f, 1.4f) : Rf(a.rng, 0.25f, 0.6f)); Looked++;                                                                  
                    if (Visible(a.pos)) Snd(a, s.sndLook, 1f);
                }
            }
            switch (a.st)
            {
                case St.Look:
                case St.Idle:
                    if (PenCalmHere(a) && PenSepPushApart(a, h)) break;                                                                                          
                    a.t += dt; if (a.t >= a.dur) Next(a, h);
                    break;
                case St.Alert:
                    a.t += dt;
                    if (!PenCalmHere(a)) { var d = a.threat - a.pos; d.y = 0f; if (d.sqrMagnitude > 0.01f) a.yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }   // 1.6 kit l10_polish_life: a calm penguin does not turn to the threat first
                    if (a.t >= a.dur) StartRun(a, h);
                    break;
                case St.Walk:
                case St.Run:
                    if (a.st == St.Run && PenFleeFastHere(a)) { PenFleeStep(a, h, dt); break; }   // kit l10_penguin_flee_speed: a scared penguin runs (quick start, eased stop, feet on the ground speed)
                    bool run = a.st == St.Run && !(a.kind == Kind.Penguin && PenguinSimple);   // kit l10_owner28b: a simple penguin flees at its walk (calm)
                    float rate = run ? s.runRate : s.walkRate, loop = (run ? s.rb - s.ra : s.wb - s.wa) / Fps;
                    bool foot = FootDown(run ? s.runFeet : s.walkFeet, a.animT > dt ? (a.animT - dt) * rate : -0.001f, a.animT * rate, loop);   // on the gait's first frame its first foot lands
                    if (Move(a, h, (run ? s.run * s.runRate : s.walk * s.walkRate) * s.scale, dt)) Arrived(a, h);
                    if (foot && a.st != St.Hidden && Visible(a.pos)) Snd(a, run ? s.sndRun : s.sndWalk, 1f);
                    break;
            }
        }

                                                                                                                                                                           
        static bool FootDown(float[] feet, float t0, float t1, float loop)
        {
            for (int i = 0; i < feet.Length; i++) if (Mathf.Floor(t1 / loop - feet[i]) > Mathf.Floor(t0 / loop - feet[i])) return true;
            return false;
        }

        static float Loop(Rig r, int first, int last, float t) => (first - 1 + r.shift) / Fps + Mathf.Repeat(t, (last - first) / Fps);
        static float Once(Rig r, int first, int last, float t) => (first - 1 + r.shift) / Fps + Mathf.Clamp(t, 0f, (last - first) / Fps);

        void Pose(Animal a, float dt)
        {
            if (a.st == St.Hidden || a.st == St.Gone || a.st == St.Under) return;   // 1.6 kit l10_u7u8
            var s = a.s; var r = a.rig; float k = a.animT;
            if (a.kind == Kind.Penguin && PenguinEase && penWater != null) PenTurn(a, dt); else   // 1.6 kit l10_owner28: eased turn
            a.drawYaw = Mathf.MoveTowardsAngle(a.drawYaw, a.yaw, (a.st == St.Run ? 540f : 280f) * dt);
            float near = Mathf.Sqrt(Flat(a.pos, huts[a.hut].pos));                                         // through the low door: small at the hut, full size out of it
            bool flat = PenColonyFlat(a) || huts[a.hut].outside;                                                                  // 1.6 kit l10_polish_life: a colony has no hut door, mound or pit
            float size = flat ? s.scale : s.scale * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01((near - 0.4f) / 1.3f));
            float sink = a.st == St.Die ? Mathf.Clamp01((k - LieFor) / SinkFor) * 0.6f * s.scale : 0f;
            if (!flat) sink -= Mathf.Clamp01((1.25f - near) / 0.6f) * 0.24f;                              // nests: up on the mound
            if (!flat && (a.leg == 1 || a.leg == 3)) sink += (1f - Mathf.Clamp01(near / 0.46f)) * 0.75f * s.scale;   // nests: out of the pit at the centre
            if (a.kind == Kind.Penguin) sink += PenguinSink(a);   // 1.6 kit l10_u7u8: coming up after a dive
            bool eased = a.kind == Kind.Penguin && PenguinEase && penWater != null;
            var drawAt = eased ? (PenCalmHere(a) ? PenCalmDrawPos(a, dt) : PenDrawPos(a, dt)) : a.pos;
            r.Place(drawAt + Vector3.down * sink, a.pitch, a.drawYaw, size);
            if (!Visible(a.pos)) return;
            if (a.kind == Kind.Penguin) PenguinLodPick(a);
            // The custom ice pitch has its own ground sampler. Never perform the
            // two fallback terrain probes only to throw their results away.
            if (eased) a.pitch = PenCalmHere(a) ? PenCalmPitch(a, dt) : PenPitch(a, dt);
            else
            {
                var f = Quaternion.Euler(0f, a.drawYaw, 0f) * Vector3.forward * 0.8f * s.scale;
                float slope = Mathf.Atan2(Ground(a.pos.x - f.x, a.pos.z - f.z) - Ground(a.pos.x + f.x, a.pos.z + f.z), 1.6f * s.scale) * Mathf.Rad2Deg;
                a.pitch = Mathf.MoveTowards(a.pitch, Mathf.Clamp(slope, -18f, 18f), 60f * dt);
            }
            float t;
            switch (a.st)
            {
                case St.Walk: t = Loop(r, s.wa, s.wb, k * s.walkRate); break;
                case St.Run: t = a.kind == Kind.Penguin && PenguinSimple ? Loop(r, s.wa, s.wb, k * s.walkRate) : Loop(r, s.ra, s.rb, k * s.runRate); break;   // kit l10_owner28b: the walk take
                case St.Idle: t = s.ia == s.ib ? Once(r, s.ia, s.ib, 0f) : Loop(r, s.ia, s.ib, k); break;
                case St.Die: t = Once(r, s.da, s.db, k); break;
                case St.Slide: t = Loop(r, PenSlideA, PenSlideB, k); break;   // 1.6 kit l10_u7u8: the penguin kit's takes
                case St.Dive: t = Once(r, PenDiveA, PenDiveB, k); break;
                case St.Dizzy: t = k < SpinFor ? Loop(r, PenSlideA, PenSlideB, k) : Once(r, PenDizzyA, PenDizzyB, k - SpinFor); break;
                default: t = Once(r, s.la, s.lb, k); break;
            }
            if (a.st == St.Run && PenFleeFastHere(a)) { PenFleePose(a, r); return; }   // kit l10_penguin_flee_speed: waddle / panic take by the ground speed
            a.lastT = t;
            r.Pose(t, a.fromT, a.fade);
        }

        void Snd(Animal a, string id, float vol)
        {
            if (!playSounds || string.IsNullOrEmpty(id)) return;   // 1.6 kit l10_u3: the penguin's look / die sounds are not made yet
            if (AudioDirector.Has(id)) AudioDirector.Fire(id, a.pos, a.idx, vol, a.s.pitch);
            else OzSoundLog.Add("L07", id, null, "DROP event or clips missing", vol, a.pos);
        }

        void Kill(Animal a)
        {
            if (a.st == St.Die || a.st == St.Gone || a.st == St.Hidden || a.st == St.Under) return;   // 1.6 kit l10_u7u8: under water it is safe
            var p = a.pos + Vector3.up * 0.25f * a.s.scale;
            var fx = OpenZFxPlayer.I; if (fx) fx.Dust(p, 0.4f * a.s.scale); else FxManager.I?.Dust(p, 0.4f * a.s.scale);
            byte col = (byte)(a.kind == Kind.MiniRaptor ? 1 : a.kind == Kind.YellowWorm ? 2 : 0);
            bits.Burst(p, 10, col, 1.8f, 0.05f * Mathf.Max(a.s.scale, 0.8f), a.rng);
            Snd(a, a.s.sndDie, 1f);
            a.leg = 0; Set(a, St.Die); Killed++;
        }

        void OnExplosion(Vector3 at, float strength)
        {
            lastBlast = at; lastBlastT = clock;
            float reach = 1.2f + 2.4f * strength + 0.3f;
            foreach (var a in all) if (Flat(a.pos, at) < reach * reach) Kill(a);
            PenguinBlast(at, reach);   // 1.6 kit l10_u7u8: the ones it did not kill spin off and sit dizzy
        }

        void RefreshUnits()
        {
            unitPos.Clear(); unitVeh.Clear(); obs.Clear(); penStill.Clear(); penStillVeh.Clear();   // kit l10_penguin_flee2 (N34)
            foreach (var kv in game.LiveViews)
            {
                var v = kv.Value; if (!v || v.Dying || !v.gameObject.activeInHierarchy || v.Obj == null) continue;
                var o = v.Obj; if (o.Kind != ZKind.Robot && o.Kind != ZKind.Vehicle && o.Kind != ZKind.Cannon) continue;
                var p = v.transform.position;
                if (o.IsMoving && o.Kind != ZKind.Cannon) { unitPos.Add(p); unitVeh.Add(o.Kind == ZKind.Vehicle); }
                else { obs.Add(p); if (o.Kind != ZKind.Cannon) { penStill.Add(p); penStillVeh.Add(o.Kind == ZKind.Vehicle); } }   // kit l10_penguin_flee2 (N34): standing robots / vehicles, read by the calm penguins and the counters
            }
            for (int i = 0; i < unitPos.Count; i++)                                                    // a moving vehicle rolling over an animal
            {
                if (!unitVeh[i]) continue;
                foreach (var a in all) if (a.leg != 1 && a.leg != 3 && Flat(a.pos, unitPos[i]) < 1.1f * 1.1f) Kill(a);
            }
        }

        void ReadShots()
        {
            var ev = game.World.Events;
            for (int i = 0; i < ev.Count; i++)
            {
                var e = ev[i];
                if (e.type != ZEventType.Hitscan || !DetailKit.ShotSegment(game, e, out var p, out var q)) continue;
                shotA = p; shotB = q; shotT = clock;
                foreach (var a in all) if (DetailKit.DistPointSegment(a.pos + Vector3.up * 0.4f * a.s.scale, p, q) < 0.35f * a.s.scale) Kill(a);
            }
        }

        void Update()
        {
            if (!game || game.World == null) return;
            if (!cam) { cam = Camera.main; if (cam && !rts) rts = cam.GetComponent<RtsCamera>(); }
            float dt = game.paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f) * Mathf.Clamp(game.gameSpeed, 0.25f, 2f);
            clock += dt;
            unitsT -= dt; if (unitsT <= 0f) { unitsT = 0.2f; RefreshUnits(); }
            ReadShots();                                                                               // before CombatView (LateUpdate) clears the events
            if (dt > 0f) foreach (var a in all) Step(a, dt);
            PenFlee2Watch(dt);   // kit l10_penguin_flee2 (N34): counters only (level 10), on and off alike
            int n = 0;
            foreach (var a in all) { Pose(a, dt); if (a.st != St.Hidden && a.st != St.Gone) n++; }
            Out = n;
            bits.StepAndDraw(dt, game);
        }

        /// <summary>AudioDirector's level 7 branch: the standing hut nearest to a place, if it is closer than the square root of sqrReach.</summary>
        public static bool LiveHutNear(Vector3 p, float sqrReach, out Vector3 at)
        {
            at = Vector3.zero;
            if (!I) return false;
            float best = sqrReach; bool hit = false;
            foreach (var h in I.huts)
            {
                float d = (h.pos - p).sqrMagnitude;
                if (d < best && !I.HutGone(h)) { best = d; at = h.pos; hit = true; }
            }
            return hit;
        }

        // ------------------------------------------------------------------ checks (OzL07HutAnimalsCheck)
        public int Animals => all.Count;
        public int Huts => huts.Count;
        public int OfKind(Kind k) { int n = 0; foreach (var a in all) if (a.kind == k) n++; return n; }
        public Transform RootNode => root;
        public int InBrokenHuts { get { int n = 0; foreach (var a in all) if ((a.st == St.Hidden || a.st == St.Gone) && HutGone(huts[a.hut])) n++; return n; } }

        /// <summary>Check: every hidden animal steps out now, threat or not.</summary>
        public void ProofAllOut() { foreach (var a in all) if (a.st == St.Hidden && !HutGone(huts[a.hut])) ComeOut(a, huts[a.hut]); }

        Animal First(Kind k) { foreach (var a in all) if (a.kind == k && a.st != St.Gone && a.st != St.Die) return a; return null; }

        /// <summary>Check: the hut of the first animal of a kind (the camera goes there).</summary>
        public bool ProofPlace(Kind k, out Vector3 at) { var a = First(k); at = a != null ? huts[a.hut].pos : Vector3.zero; return a != null; }

        /// <summary>Check: the first animal of a kind does one thing now: 0 walks, 1 looks round, 2 runs, 3 dies.</summary>
        public bool ProofDo(Kind k, int what)
        {
            var a = First(k); if (a == null) return false;
            var h = huts[a.hut];
            if (a.st == St.Hidden) ComeOut(a, h);
            switch (what)
            {
                case 0: Wander(a, h); break;
                case 1: a.leg = 0; StartLook(a); break;
                case 2: a.leg = 0; a.threat = a.pos + Vector3.forward * 3f; StartRun(a, h); break;
                default: Kill(a); break;
            }
            return true;
        }

        public static string Status()
        {
            if (!I) return "L07HutAnimals not running (not level 7)";
            return $"[L07HutAnimals] {I.all.Count} animals in {I.huts.Count} huts: {Out} out now; came out {CameOut}, went home {WentHome}, looked {Looked}, ran {Ran}, killed {Killed}; missing {Missing.Count}";
        }
    }
}

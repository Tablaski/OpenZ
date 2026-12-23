using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                          
                                                                                                                                
                                                                                                                                           
                                                                                                                          
                                                                                                                                 
                                                                                                                      
                                                                                                       
                  
    [DefaultExecutionOrder(120)]
    public partial class LegacyEngineAudio : MonoBehaviour   // 1.4 speed-up 2 (perf_garbage): + View/LegacyEngineAudio.NoGarbage.cs
    {
        public static LegacyEngineAudio I { get; private set; }
        public int maxAudible = 3;                                                             // bundle_exe2_audio_endings (6b): 4 -> 3 (engine idles never pile up)
        public float reselectEvery = 0.12f;
        public const float GainSelectedMoving = 0.48f, GainSelectedIdle = 0.16f, GainCrewed = 0.20f;
                                                                                                                                     
                                                                                                                     
        public const float GainCrewedMoving = 0.30f, GainCrewedIdle = 0.13f;
                                                                                                                                             
                                                                                                                                    
                                                                                                                                  
        public const float ParkAfter = 2f, GainParked = 0.04f, GainParkedSelected = 0.08f;
        readonly Dictionary<int, float> movedAt = new Dictionary<int, float>();

        class Loop { public AudioSource s; public AudioLowPassFilter lp; public int id = -1; public float target, cur; public string bank; }
        readonly List<Loop> loops = new List<Loop>();
        readonly List<UnitView> cand = new List<UnitView>();
        readonly HashSet<int> audible = new HashSet<int>();
        readonly Dictionary<int, (Vector3 last, float travel, int phase)> mech = new Dictionary<int, (Vector3, float, int)>();
        float nextSel;
        PlayerInput input; RtsCamera rts;
        public int ActiveLoops { get; private set; }
        internal AudioSource BikeSource(int id)
        {
            foreach (var l in loops) if (l.id == id && l.target > 0f && l.s && l.s.isPlaying) return l.s;
            return null;
        }

        void Awake()
        {
            I = this;
            for (int i = 0; i < maxAudible; i++)
            {
                var go = new GameObject("Engine" + i); go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>(); a.playOnAwake = false; a.loop = true; a.dopplerLevel = 0; a.spread = 60f; a.priority = 150;
                loops.Add(new Loop { s = a, lp = go.AddComponent<AudioLowPassFilter>() });
            }
        }

        static string Clip(CombatAudio au, string bank) => au.HasClip(bank + "-loop") ? bank + "-loop" : bank;   // gapless WAV first

        /// <summary>task_performance_pass: the loop already on this engine, else the first free / silent one: exactly
        /// loops.Find(x => x.id == id) ?? loops.Find(x => x.id < 0 || (x.cur < 0.002f && !audible.Contains(x.id))), without allocating
        /// two closures per audible engine every frame.</summary>
        Loop FindLoop(int id)
        {
            for (int i = 0; i < loops.Count; i++) if (loops[i].id == id) return loops[i];
            for (int i = 0; i < loops.Count; i++) { var x = loops[i]; if (x.id < 0 || (x.cur < 0.002f && !audible.Contains(x.id))) return x; }
            return null;
        }

        void LateUpdate()
        {
            var game = ZGame.I; var au = CombatAudio.I;
            if (!game || game.World == null || !au) return;
            if (!input) input = FindFirstObjectByType<PlayerInput>();
            if (!rts) rts = FindFirstObjectByType<RtsCamera>();
            Vector3 focus = rts ? rts.focus : (Camera.main ? Camera.main.transform.position : Vector3.zero);
            float dt = Time.deltaTime;

            if (Time.time >= nextSel)
            {   // world.js:477-483: nearest 4 to the camera ground focus, the player's own first
                nextSel = Time.time + reselectEvery;
                cand.Clear();
                foreach (var v in game.LiveViewValues)
                {
                    if (!v || !v.isActiveAndEnabled || v.Dying || v.Obj == null || v.Obj.Destroyed) continue;
                    if (v.Obj.Kind != ZKind.Vehicle || CaptureHold.Shown(v.Obj) == Team.Neutral) continue;   // boarding_nb_v1 NB17
                    if (LegacyMatch.EngineLoop(v.Obj) == null) continue;
                    if (v.Obj.IsGeneralBike && (OzFogOfWar.Covers(v.Obj) || ZodBriefing.EndingHides(v))) continue;
                    cand.Add(v);
                }
                cand.Sort(ByScore(focus));   // 1.4 speed-up 2 (perf_garbage): the same comparison, kept once
                audible.Clear();
                for (int i = 0; i < cand.Count && i < maxAudible; i++) audible.Add(cand[i].Obj.Id);
            }

            foreach (var l in loops) l.target = 0f;
            foreach (var id in audible)
            {
                if (!game.Views.TryGetValue(id, out var v) || !v || v.Obj == null) continue;
                if (v.Dying || v.Obj.Destroyed || !v.isActiveAndEnabled || CaptureHold.Shown(v.Obj) == Team.Neutral) continue;   // task_stuck_loops: dead / despawned / crew out = fade now, not on the next reselect
                if (v.Obj.IsGeneralBike && (OzFogOfWar.Covers(v.Obj) || ZodBriefing.EndingHides(v))) continue;
                var bank = LegacyMatch.EngineLoop(v.Obj); if (bank == null) continue;
                var l = FindLoop(id);                                                                  // task_performance_pass: no closures
                if (l == null) continue;
                if (l.id != id || l.bank != bank || !l.s.isPlaying)
                {
                    var clip = au.Clip(Clip(au, bank)); if (!clip) continue;
                    l.id = id; l.bank = bank; l.cur = 0f;
                    l.s.clip = clip; l.s.pitch = OzSoundV3.Enabled ? OzSoundV3.EnginePitch(v.Obj) : 1f;   // sound_v3: heavy .82, MLRS .92, APC / crane 1.08
                    l.s.time = (Mathf.Abs(id * 7919) % 997) / 997f * clip.length;                            // combat-audio.ts:630-632
                    au.Configure(l.s, l.lp, CombatAudio.Profile.Field, 85f * au.RangeScale);
                    l.s.Play();
                }
                l.s.transform.position = v.transform.position + Vector3.up;
                // Keep one shared, distance-mixed voice. Follow drawn travel, so
                // turns in place, coast and braking retain natural changes in pitch.
                var bike = v.Obj.IsGeneralBike ? v.GetComponent<OzGeneralBikeView>() : null;
                if (bike)
                {
                    float rpm = .975f + .72f * bike.Throttle + .44f * bike.Launch;
                    float response = rpm > l.s.pitch ? 16f : 6f;
                    l.s.pitch = Mathf.Lerp(l.s.pitch, rpm, 1f - Mathf.Exp(-dt * response));
                }
                bool sel = input && input.Selection.Contains(v.Obj);
                bool moving = v.Obj.IsMoving;
                if (moving || !movedAt.ContainsKey(id)) movedAt[id] = Time.time;
                bool parked = !moving && Time.time - movedAt[id] > ParkAfter;
                l.target = moving ? (sel ? GainSelectedMoving : GainCrewedMoving)                                        // audio_v2: moving .30
                                  : parked ? (sel ? GainParkedSelected : GainParked) : (sel ? GainSelectedIdle : GainCrewedIdle);   // audio_v2: short stop .13
                // Let the selected rider accelerate out of the mix. Parked, offscreen and
                // other vehicle gains still follow the normal RTS distance and idle falloff.
                if (bike && (moving || bike.Launch > .08f || bike.Throttle > .08f))
                    l.target = Mathf.Lerp(sel ? .79f : .45f, sel ? .99f : .69f, bike.Launch);
                float reach = bike ? (sel ? 168f : 122f) : 85f;
                l.s.maxDistance = Mathf.Max(8f, reach * au.RangeScale);
            }
            int active = 0;
            foreach (var l in loops)
            {
                l.cur = Mathf.Lerp(l.cur, l.target, 1f - Mathf.Exp(-dt / (l.target > 0f ? 0.08f : 0.12f)));   // setTargetAtTime .08 / stop .12
                if (l.target <= 0f && l.cur <= 0.002f) { if (l.s.isPlaying) l.s.Stop(); l.id = -1; continue; }
                l.s.volume = l.cur * au.LoopBusGain * au.LevelTrim(OzGcCache.NameOf(l.s.clip)) * OzMixTrim.CaLin("engine_loop");   // tank-loop -12 LUFS -> leveller   // 1.4 speed-up 2 (perf_garbage): the clip's name read once
                active++;
            }
            ActiveLoops = active;
            MechSteps(game, au);
        }

                                                                                                                                            
                                                                                                
        public int AuditLines(System.Text.StringBuilder sb, HashSet<AudioSource> known, Vector3 listener, bool full, ref int n)
        {
            int stale = 0; var game = ZGame.I;
            foreach (var l in loops)
            {
                if (!l.s) continue;
                known.Add(l.s);
                if (!l.s.isPlaying || l.target <= 0f && l.cur < 0.01f) continue;
                n++;
                UnitView v = null; if (game != null && l.id >= 0) game.Views.TryGetValue(l.id, out v);
                bool bad = !v || v.Obj == null || v.Dying || v.Obj.Destroyed || !v.isActiveAndEnabled || CaptureHold.Shown(v.Obj) == Team.Neutral;
                if (bad) { stale++; l.target = 0f; audible.Remove(l.id); }
                if (!(full || bad)) continue;
                string state = "vehicle gone #" + l.id;
                if (v && v.Obj != null)
                {
                    float t; bool parked = movedAt.TryGetValue(l.id, out t) && Time.time - t > ParkAfter;
                    state = (bad ? "" : "ok ") + v.Obj.Owner + " " + v.Obj.Type + " #" + v.Obj.Id + " " + (v.Obj.IsMoving ? "moving" : parked ? "parked idle" : "idle");
                }
                sb.Append("\n  ").Append(bad ? "STALE " : "").Append("engine ").Append(l.s.name).Append(" | ").Append(l.s.clip ? l.s.clip.name : "-")
                  .Append(" | vol ").Append(l.s.volume.ToString("0.000")).Append(" | ").Append(Vector3.Distance(listener, l.s.transform.position).ToString("0")).Append(" m | ").Append(state);
            }
            return stale;
        }

        float Score(UnitView v, Vector3 focus)
        {
            float d = (new Vector2(v.transform.position.x - focus.x, v.transform.position.z - focus.z)).sqrMagnitude;
            if (v.Obj.IsGeneralBike && input && input.Selection.Contains(v.Obj)) return d - 1.1e6f;
            return input && input.Selection.Contains(v.Obj) ? d - 1e6f : d;
        }

        readonly Dictionary<int, int> plantIdx = new Dictionary<int, int>();
        /// <summary>bundle_tail_legs_last: one mech foot plant (MechWalk's touch-down frame): the shooter project's metal step (mech_step, the same bank,
        /// gain and rate) at the planted foot, then MechFoley's servo / stomp now and then. No extra thud: the existing banks, now on
        /// the real contact frame instead of a Travel phase (steps in place when turning included).</summary>
        public void MechPlant(UnitView v, int leg, Vector3 at)
        {
            var au = CombatAudio.I;
            if (!au || !v || v.Obj == null || v.Obj.Type != "medium" || v.Dying || !v.isActiveAndEnabled) return;
            plantIdx.TryGetValue(v.Obj.Id, out int n); n++; plantIdx[v.Obj.Id] = n;
            // bundle_tail_legs_last + sfx_batch_v1 (A/B of the old metal-land bank FAILED: not heavy, one bank on every surface): the heavy plant
            // takes by the surface under the planted foot (sand / concrete / L17 steel deck; L02 wooden deck -> concrete)
            au.PlayPitched("mech_step", at, LegacyMatch.GainMechStep * Random.Range(0.90f, 1.02f), 0.3f, v.Obj.Id, Random.Range(OzFoleyV1.PlantPitchMin, OzFoleyV1.PlantPitchMax), PlantBank(at));
            MechFoley.Plant(v, n, at, au);
        }

        /// <summary>The OzFoleyV1 mech plant bank for the ground under a planted foot (the robot-step surface rule).</summary>
        public static string[] PlantBank(Vector3 at)
        {
            var g = ZGame.I; bool city = g && OzCity.Is(g.level), deck = false, road = false;
            var tm = TrackMarks.I; if (tm && tm.Surface != null) tm.Surface.Sample(at.x, at.z, out float gy, out deck);
            var map = g && g.World != null ? g.World.Map : null;
            if (map != null) { var px = ZGame.WorldToPx(at); road = map.ClassAt(px.x >> 4, px.y >> 4) == ZClass.Road; }
            return OzFoleyV1.BankMechPlant(OzFoleyV1.SurfaceFor(deck, city, road, g && AudioDirector.JungleLevel(g.level)));
        }

        /// <summary>Mech (medium tank) footfalls: a step every half stride (phase = floor(travel x 3.2 / pi)).</summary>
        void MechSteps(ZGame game, CombatAudio au)
        {
            foreach (var v in game.LiveViewValues)
            {
                if (!v || v.Obj == null || v.Obj.Type != "medium" || v.Dying || !v.isActiveAndEnabled) continue;
                var mwd = MechFoley.Walk(v); if (mwd && mwd.Drives) { mech.Remove(v.Obj.Id); continue; }   // bundle_tail_legs_last: its plant events step (MechPlant)
                var p = v.transform.position;
                if (!mech.TryGetValue(v.Obj.Id, out var m)) { mech[v.Obj.Id] = (p, 0f, 0); continue; }
                float step = new Vector2(p.x - m.last.x, p.z - m.last.z).magnitude;
                if (step > 5f) step = 0f;                                                                        // teleport / respawn
                m.travel += step; m.last = p;
                var mw = MechFoley.Walk(v); if (mw) m.travel = mw.Travel;                                   // vehicles_nb_v1 NB26: the legs' own stride (footfalls on the foot plants)
                int phase = Mathf.FloorToInt(m.travel * OpenZFxCatalog.MechStepPhase / Mathf.PI);
                if (phase != m.phase)
                {
                    m.phase = phase;
                    au.PlayPitched("mech_step", p, LegacyMatch.GainMechStep * Random.Range(0.78f, 1.02f), 0.3f, v.Obj.Id,
                        Random.Range(0.78f, 1.10f), PlantBank(p));                                    // bundle_final_leftovers_pass (orchestrator): Foot IK OFF steps on the same surface plant bank as ON, so the A/B compares only the legs
                    MechFoley.Footfall(v, phase, p, au);                                                  // vehicles_nb_v1 NB26: servo whirs / heavy stomps now and then, on screen
                }
                mech[v.Obj.Id] = m;
            }
        }
    }
}

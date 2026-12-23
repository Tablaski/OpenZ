                                                                                                                                                
                                                                                                                                            
                                                                                                                                    
                                                                                                                                           
                                                                                                                                             
                                                                                                                                      
                                                                                                                                           
                                                                                                                                            
                                                                                                                                       
                                                                                                                                              
                                                                                                                                           
                                                                                     
                                                                                                                                          
                                                                                                                               
                                                                                                                                            
                                                                                                                                        
                                                                                                                                  
                                                                                                                                    
                                                                                                                                          
                                                                                                                                           
                                                                                                                                          
                                                                                          
                                                                                                                                 
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace OpenZ
{
    [DefaultExecutionOrder(200)]                                                                      // LateUpdate after the briefing has flown the camera
    public sealed partial class OzL10BriefingStage : MonoBehaviour   // 1.6 kit l10_brief_redo: + OzL10BriefingStage.Redo.cs
    {
        public static OzL10BriefingStage I { get; private set; }
        public static bool Sounds = true;
        /// <summary>Play checks: flights staged, releases, sounds started, cans thrown, penguins built, level penguins hidden, chunks, the last warning.</summary>
        public static int Flights, Released, SoundsStarted, CansThrown, PenguinsBuilt, PenguinsHidden, Chunks, VideoSeeks, WreckHidden;
        public static string LastWarning = "", Built = "not built";
        /// <summary>Tuning (Play): the world sounds' gains (linear, x the world bus), the window sounds' dB under the voice, the duck under a line.</summary>
        public static float GainLoop = 0.55f, GainCough = 0.35f, GainWhoosh = 0.8f, GainSmash = 1f, GainCrash = 1f, GainSkid = 0.7f, GainHiss = 0.6f, GainClank = 0.8f, GainHonk = 0.45f, VoiceDuck = 0.35f;
        public static float CabinBedDb = -16f, Jolt1Db = -12f, Jolt2Db = -10f, KlaxonDb = -14f;
        /// <summary>The level's penguins nearer than this to the stage colony are hidden while the stage plays (m); the stage's own count.</summary>
        public static float ColonyHide = 16f; public static int PenguinCount = 11;
        /// <summary>Round 4: the height of the two cans past the lens (m; round 3 had 0.48, they read large near the lens).</summary>
        public static float LensCanTall = 0.30f;
        /// <summary>Round 4: how far a stage penguin's body turns away from the penguin lens (deg; 90 = full profile).</summary>
        public static float PenFaceMax = 80f;
        public const string Src = "L10B", SrcWin = "L10R";
        const string A = "OpenZ/Audio/", SF = "OpenZ/Audio/Sfx/";

        ZGame game; bool staged, built, buildFailed; float tw = -99f, prevTw = -99f, tl = float.NaN, prevTl = -99f;
        Transform root, ship; Vector3 shipBoundsMin, shipBoundsMax; readonly List<(Transform t, Vector3 rest)> legs = new List<(Transform, Vector3)>();
        Transform mkExhaust, mkTop, mkPadL;
        GameObject boulder; Mesh boulderMesh; Material[] boulderMats; Vector3 boulderScale; float boulderTop;
        readonly List<GameObject> chunks = new List<GameObject>(), props = new List<GameObject>();
        readonly List<OzFuelCan.Batch> batches = new List<OzFuelCan.Batch>();
        Transform[] lensCans = new Transform[2]; Transform loneCan;
        VideoPlayer vp; RenderTexture camRt; bool camClip;
        AudioSource flightLoop, cabinBed, skidLoop; readonly List<AudioSource> pool = new List<AudioSource>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<(Renderer r, bool was)> hiddenLevel = new List<(Renderer, bool)>();
        float nextPuff, duck = 1f;
                                                                                                                                              
                                                                                                                                                 
                                                                                                                                           
        OzShuttleJets jets; Light[] jetLights; OzShuttleLights shipLights; OzShuttleExhaust shipExhaust; float engPeriod0 = 3.2f; Vector2 engGain0 = new Vector2(1.2f, 2.6f); bool jetsDown;
        readonly List<Transform> legPivots = new List<Transform>(); readonly List<(Renderer src, Renderer dst)> footLamps = new List<(Renderer, Renderer)>();
        MaterialPropertyBlock lampMpb; bool legsWhined, legsLocked;
        /// <summary>Polish28 tuning: the folded legs' height share; the unfold (after the boulder, locked before the touchdown, s); the crash
        /// landing's squash share; the pods' underside (root m); the stall alarm's and the window sounds' dB; the bigger snow.</summary>
        public static float LegFolded = 0.1f, LegUnfoldFrom = 11.86f, LegUnfoldTo = 12.22f, LegCrash = 0.55f, LegCutY = 1.0f, AlarmDb = -9f, SnowK = 2.6f;
        const string CutSfx = "OpenZ/L10Cut/Sfx/";

        /// <summary>The DEATH CAM picture for the window (null = no video in the build: the window shows NO SIGNAL).</summary>
        public static RenderTexture CamFeed => I && I.camClip ? I.camRt : null;
        public static bool Staged => I && I.staged;
        public static float Clock => I && I.staged ? I.tw : -99f;

        // ------------------------------------------------------------------------------------------------ attach (level 10, red side, switch on)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { I = null; Flights = Released = SoundsStarted = CansThrown = PenguinsBuilt = PenguinsHidden = Chunks = VideoSeeks = WreckHidden = 0; LastWarning = ""; Built = "not built"; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AfterFirstScene() { TryAttach(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) TryAttach(s); }

        /// <summary>ZodBriefing.ShuttleHostBegin: the stage exists before the window asks for its picture.</summary>
        public static void Ensure() { if (!I) TryAttach(SceneManager.GetActiveScene()); }

        static void TryAttach(Scene s)
        {
            if (!Application.isPlaying || I || !OzL10Briefing.On || OzPlayBlue.Active) return;
            var g = ZGame.I ? ZGame.I : FindFirstObjectByType<ZGame>();
            if (!g || !OzWinter.Is(g.level)) return;
            var go = new GameObject("OzL10BriefingStage");
            if (s.IsValid() && go.scene != s) SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<OzL10BriefingStage>();
        }

        void Awake()
        {
            I = this; game = ZGame.I ? ZGame.I : FindFirstObjectByType<ZGame>();
            PrepareVideo();
        }

        void Start() { Prepare(); }

        void OnDestroy()
        {
            if (I == this) I = null;
            try { if (staged) Release("the scene goes"); Scrap(); } catch (Exception e) { Debug.LogException(e); }
            if (camRt) { camRt.Release(); Destroy(camRt); }
        }

        static void Warn(string s) { if (LastWarning == s) return; LastWarning = s; Debug.LogWarning("[OpenZ L10 briefing] " + s); }
        float Ground(Vector3 p) => game ? game.TerrainY(p.x, p.z) : 0f;

        // ------------------------------------------------------------------------------------------------ the DEATH CAM video
        void PrepareVideo()
        {
#if UNITY_STANDALONE_LINUX
            string resource = OzL10Briefing.DeathCamRes + (OzMenuVideo.NoH264 ? OzMenuVideo.LinuxSuffix : "");
            var clip = Resources.Load<VideoClip>(resource);
#else
            var clip = Resources.Load<VideoClip>(OzL10Briefing.DeathCamRes);
#endif
            camRt = new RenderTexture(800, 600, 0, RenderTextureFormat.ARGB32) { name = "L10_DeathCam", useMipMap = false };
            camRt.Create();
            var was = RenderTexture.active; RenderTexture.active = camRt; GL.Clear(true, true, Color.black); RenderTexture.active = was;
#if UNITY_STANDALONE_LINUX
            if (!clip) { camClip = false; Warn("the DEATH CAM video Resources/" + resource + " is missing: the window shows NO SIGNAL (BRIEFING_L10.md 6: render + encode, then apply the kit again)"); return; }
#else
            if (!clip) { camClip = false; Warn("the DEATH CAM video Resources/" + OzL10Briefing.DeathCamRes + " is missing: the window shows NO SIGNAL (BRIEFING_L10.md 6: render + encode, then apply the kit again)"); return; }
#endif
            camClip = true;
            vp = gameObject.AddComponent<VideoPlayer>();
            vp.playOnAwake = false; vp.source = VideoSource.VideoClip; vp.clip = clip; vp.isLooping = false;
            vp.renderMode = VideoRenderMode.RenderTexture; vp.targetTexture = camRt; vp.audioOutputMode = VideoAudioOutputMode.None;
            vp.waitForFirstFrame = true; vp.skipOnDrop = false;
            vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;                                       // round 3: on the game's clock (the audio clock stalls in the frame-locked take: 208 re-seeks, a black window)
            vp.Prepare();
        }

        void TickVideo(bool paused)
        {
            if (!vp) return;
            bool on = !float.IsNaN(tl) && !float.IsInfinity(tl) && tl < OzL10Briefing.CamEnd;
            if (!on) { if (vp.isPlaying) vp.Pause(); return; }
            double want = Math.Max(0.0, tl + OzL10Briefing.RedOpen);                                      // the clip's frame 0 is the window's opening (-0.90 s)
            if (paused) { if (vp.isPlaying) vp.Pause(); return; }
            if (!vp.isPrepared) return;
            if (!vp.isPlaying) { vp.time = want; vp.Play(); VideoSeeks++; return; }
            if (Math.Abs(vp.time - want) > 0.5) { vp.time = want; VideoSeeks++; }                          // round 3: only a gross slip (a pause) re-seeks; chasing 2 frames re-seeked every frame and the window stayed black
        }

        // ------------------------------------------------------------------------------------------------ frame
        void LateUpdate()
        {
            tl = ZodBriefing.L10LineClock;
            bool paused = ZodBriefing.L10Paused;
            TickVideo(paused);
            // the window runs on the line's clock whatever the world part does (a failed build still breaks up and folds the window)
            if (float.IsNaN(tl)) { prevTl = -99f; if (cabinBed) StopLoop(ref cabinBed, "l10_cabin_rattle", "no line"); }
            else
            {
                if (prevTl < -98f) prevTl = tl - 0.001f;
                bool lineForward = !float.IsInfinity(tl) && tl >= prevTl && tl - prevTl < 0.5f;
                TickWindow(lineForward, paused);
                if (!float.IsInfinity(tl)) prevTl = tl;
            }
            var fly = ZodFlyover.Live;
            string shot = null; float into = 0f, dur = 0f, t = float.NaN;
            bool on = fly != null && fly.Active && fly.Cine && fly.CineShown(out shot, out into, out dur) && game && OzWinter.Is(game.level);
            if (on) t = OzL10Briefing.RedClock(shot, into, dur);
            on &= !float.IsNaN(t) && !float.IsNaN(tl);
            if (!on) { if (staged) Release("the flight handed the camera back"); return; }
            if (built && !staged && builtRedo != OzL10Redo.On) Scrap();   // 1.6 kit l10_brief_redo: the boulder and the legs are the other film's
            if (!built) { Prepare(); if (!built) return; }
            if (!staged) { fitsAtStage = false; passMin = 99f; washNext = 0f; ploughAcc = 0f;   // 1.6 kit l10_brief_redo
                           staged = true; firedAt.Clear(); Flights++; prevTw = t - 0.001f; Show(true); HideLevelPenguins(true);
                           if (builtRedo) { tw = t; RealStage(); if (real) RealPose(t, paused); }   // 1.6 kit l10_brief_redo round 4: the game's own shuttle takes the stage ship's place (OzL10BriefingStage.Real.cs)
                           Debug.Log($"[OpenZ L10 briefing] staged at {t:F2} s ({shot})"); }
            tw = t;
            bool forward = tw >= prevTw && tw - prevTw < 0.5f;
            duck = LineDuck(builtRedo ? OzL10Redo.Lines : OzL10Briefing.RedLines, tl);   // 1.6 kit l10_brief_redo
            if (builtRedo) { TickShipRedo(forward, paused); TickCans(forward); TickPenguinsRedo(forward); TickLoopsRedo(paused); }   // 1.6 kit l10_brief_redo: the redone film's stage (OzL10BriefingStage.Redo.cs)
            else
            {
            TickShip(forward, paused);
            TickCans(forward);
            TickPenguins(forward);
            TickLoops(paused);
            }
            HideLevelPenguins(true);
            prevTw = tw;
        }

        // round 3: each moment fires ONCE per flight (the flight clock stepped back and forth round the touchdown in the take: the touchdown
        // sounds, the snow burst and the cans fired 15 times in 0.5 s)
        readonly HashSet<float> firedAt = new HashSet<float>();
        bool Crossed(float at, bool forward) { if (!(forward && prevTw < at && tw >= at) || firedAt.Contains(at)) return false; firedAt.Add(at); return true; }
        bool LineCrossed(float at, bool forward) => forward && prevTl < at && tl >= at;

        static float LineDuck(float[] lines, float c)
        {
            float k = 1f;
            if (float.IsNaN(c) || float.IsInfinity(c)) return k;
            for (int i = 0; i + 1 < lines.Length; i += 2)
            {
                float s = lines[i] - 0.15f, e = lines[i + 1] + 0.25f, d;
                if (c < s - 0.15f || c > e + 0.4f) continue;
                if (c < s) d = Mathf.Lerp(1f, VoiceDuck, Mathf.SmoothStep(0f, 1f, (c - (s - 0.15f)) / 0.15f));
                else if (c <= e) d = VoiceDuck;
                else d = Mathf.Lerp(VoiceDuck, 1f, Mathf.SmoothStep(0f, 1f, (c - e) / 0.4f));
                k = Mathf.Min(k, d);
            }
            return k;
        }

        // ------------------------------------------------------------------------------------------------ the window (the line's clock)
        void TickWindow(bool forward, bool paused)
        {
            if (float.IsNaN(tl) || float.IsInfinity(tl)) { if (cabinBed) StopLoop(ref cabinBed, "l10_cabin_rattle", "the line is over"); return; }
            if (ZodBriefing.L10Skipping && cabinBed) StopLoop(ref cabinBed, "l10_cabin_rattle", "the briefing is skipped");
            ZodBriefing.L10Speaker(OzL10Briefing.RedSpeakerAt(tl) ?? OzL10Briefing.RedSpeakers[0]);
            float vg = ZodBriefing.L10VoiceGain;
            if (tl < OzL10Briefing.Intercept && !ZodBriefing.L10Skipping)
            {   // the cabin's rattle under the window: the hover loop with a 4 Hz tremolo
                if (!cabinBed) cabinBed = Loop("l10_cabin_rattle", A + "Shuttle/shuttle_hover_loop", 1.35f, SrcWin);
                if (cabinBed) cabinBed.volume = paused ? 0f : vg * Db(CabinBedDb) * (0.75f + 0.25f * Mathf.Sin(tl * 4f * Mathf.PI * 2f));
            }
            else if (cabinBed) StopLoop(ref cabinBed, "l10_cabin_rattle", "the intercept");
            if (LineCrossed(OzL10Briefing.Jolt1, forward)) Win("l10_jolt1", SF + "Foley/sd_can_clatter_a", Jolt1Db, 1f);
            if (LineCrossed(OzL10Briefing.Jolt2, forward)) { Win("l10_jolt2", SF + "Foley/sd_can_clatter_c", Jolt2Db, 1f); Win("l10_jolt2_clink", SF + "Foley/sd_can_clink_b", Jolt2Db - 2f, 1.05f); }
            if (LineCrossed(OzL10Briefing.Intercept, forward)) ZodBriefing.L10Burst();
            if (LineCrossed(OzL10Briefing.WindowClose, forward)) ZodBriefing.L10CloseWindow();
            if (OzL10Briefing.Polish28)
            {                                                                                                                                       
                if (LineCrossed(6.12f, forward)) Win("l10_stall_alarm", CutSfx + "l10_stall_alarm", AlarmDb, 1f);
                return;
            }
                                                                                        
            if (LineCrossed(6.20f, forward)) Win("l10_pullup_chirp_1", SF + "sd_alarm_klaxon", KlaxonDb, 1.1f, 0.45f);
            if (LineCrossed(7.35f, forward)) Win("l10_pullup_chirp_2", SF + "sd_alarm_klaxon", KlaxonDb, 1.1f, 0.45f);
        }

        // ------------------------------------------------------------------------------------------------ the ship (the flight's clock)
        void TickShip(bool forward, bool paused)
        {
            if (!ship) return;
            OzL10Briefing.ShuttlePose(tw, Ground, out var p, out var q, out var v);
            ship.SetPositionAndRotation(p, q);
            Vector3 fwd = q * Vector3.forward;
            if (legPivots.Count > 0) TickLegsFold(forward, paused, p, v);
            else
            {   // the struts pushed into their pods on the crash landing (as the playable shuttle's own crash)
                float push = Mathf.Clamp01((tw - OzL10Briefing.Touchdown) / 0.08f) * OzL10Briefing.LandSink;
                foreach (var l in legs) if (l.t) l.t.localPosition = l.rest + Vector3.up * push / Mathf.Max(0.01f, ship.lossyScale.y);
            }
            // damage smoke from the right engine, three puffs a second, each with the engine's cough (fewer, softer after the crash)
            if (!paused && forward && tw >= nextPuff)
            {
                bool flying = tw < OzL10Briefing.Touchdown;
                nextPuff = tw + (flying ? 0.33f : 0.6f);
                Vector3 at = mkExhaust ? mkExhaust.position : p - fwd * OzL10Camera.ShipHalf * 0.8f + q * Vector3.right * 1.6f;
                Puff(at, -v * 0.15f + Vector3.up * (flying ? 1.2f : 1.8f), flying ? 1.6f : 2.2f, flying ? 1.6f : 2.6f, 0.5f, new Color(0.16f, 0.16f, 0.18f));
                if (flying) World("l10_engine_cough", A + "Shuttle/shuttle_spool_up", GainCough * UnityEngine.Random.Range(0.8f, 1f), UnityEngine.Random.Range(0.75f, 0.86f), 0.25f);
            }
            // the wall crest: snow off the block tops, the scrape
            if (Crossed(OzL10Briefing.Crest, forward))
            {
                World("l10_wall_scrape", A + "Shuttle/shuttle_skid_scrape", GainSkid, 1.1f, 0.5f); World("l10_wall_whoosh", SF + "demo-flyby-whoosh", GainWhoosh, 1f);
                SnowBurst(p + Vector3.down * 1.5f, 10, 3.5f, 1.6f);
            }
            if (Crossed(OzL10Briefing.Jolt2, forward)) World("l10_lurch_whoosh", SF + "SoundV3/s3_toss_whoosh_b", GainWhoosh * 0.7f, 0.6f);
            if (Crossed(OzL10Briefing.OverPenguins - 0.25f, forward)) World("l10_flyover_roar", SF + "demo-flyby-whoosh", GainWhoosh * 1.2f, 0.85f);
            if (Crossed(OzL10Briefing.Smash, forward)) Smash(p, q, v);
            if (Crossed(OzL10Briefing.Touchdown, forward))
            {
                if (OzL10Briefing.Polish28)
                {                                                                                                                       
                    World("l10_crash_impact", CutSfx + "l10_crash_impact", GainCrash, 1f);
                    World("l10_crash_skid", CutSfx + "l10_crash_skid", GainSkid * 1.2f, 1f);
                    SnowBurst(p, Mathf.RoundToInt(16 * SnowK), 5f * 1.7f, 2.2f * 1.9f);
                    SnowBurst(p + Vector3.up * 0.8f, 20, 3f, 3.6f);
                }
                else
                {
                    World("l10_touchdown", A + "Shuttle/shuttle_crash_fall", GainCrash, 1f);
                    World("l10_touchdown_metal", SF + "sd_door_heavy_close_a", GainCrash * 0.7f, 0.7f);
                    SnowBurst(p, 16, 5f, 2.2f);
                }
                ThrowCans(p, q, v, 7, "touchdown", 2);
                if (!skidLoop && !OzL10Briefing.Polish28) { skidLoop = Loop("l10_skid", A + "Shuttle/shuttle_skid_scrape", 0.9f, Src, 2500f); }
            }
            if (tw > OzL10Briefing.Touchdown && tw < OzL10Briefing.Stop && !paused && forward)
            {   // the skid: white snow spray off both sides at the tail, less as it slows
                float k = Mathf.Clamp01(v.magnitude / 12f), big = OzL10Briefing.Polish28 ? 1.6f : 1f;
                Vector3 side = q * Vector3.right, tail = p - fwd * OzL10Camera.ShipHalf * 0.6f;
                for (int s = -1; s <= 1; s += 2)
                    Puff(tail + side * s * 2.4f, side * s * (2f + 3f * k) * big + Vector3.up * (1.2f + 2f * k), (1.2f + 1.2f * k) * big, 1.4f * big, 0.55f * k + 0.1f, OzWinter.DustSnow);
            }
            if (Crossed(OzL10Briefing.Stop, forward))
            {
                StopLoop(ref skidLoop, "l10_skid", "the stop");
                World("l10_stop_hiss", SF + "L16/sd_fire_dying_hiss", GainHiss * 0.45f, 1f);                                                             
                Vector3 top = mkTop ? mkTop.position : p + Vector3.up * 2.5f;
                for (int i = 0; i < 5; i++) Puff(top + UnityEngine.Random.insideUnitSphere * 0.8f, Vector3.up * 1.6f, 1.6f, 2.4f, 0.45f, new Color(0.92f, 0.93f, 0.95f));
            }
            if (Crossed(OzL10Briefing.RampOpen, forward))
            {                                                          
                World("l10_ramp_open", A + "Shuttle/shuttle_door_open", GainClank, 1f);
                World("l10_ramp_clang", SF + "sd_door_heavy_close_a", GainClank, 0.95f, 0.6f);
                Vector3 rear = p - fwd * OzL10Camera.ShipHalf + Vector3.up * 1.2f;
                for (int i = 0; i < 6; i++) Puff(rear + UnityEngine.Random.insideUnitSphere * 0.6f, -fwd * 1.5f + Vector3.up * 1.2f, 1.5f, 2f, 0.5f, new Color(0.92f, 0.93f, 0.95f));
            }
        }

        // ------------------------------------------------------------------------------------------------ polish28: legs and jets (the flight's clock)
        static float Ease5(float u) { u = Mathf.Clamp01(u); return u * u * u * (u * (u * 6f - 15f) + 10f); }   // the game's leg ease (smootherstep)

        /// <summary>The legs' height share at stage second t: folded in flight, dropped after the boulder (locked before the touchdown), squashed
        /// on the crash landing. A pure function of t.</summary>
        public static float LegShare(float t)
        {
            float s = Mathf.Lerp(LegFolded, 1f, Ease5(Mathf.InverseLerp(LegUnfoldFrom, LegUnfoldTo, t)));
            if (t >= OzL10Briefing.Touchdown) s = Mathf.Lerp(1f, LegCrash, Mathf.Clamp01((t - OzL10Briefing.Touchdown) / 0.08f));
            return s;
        }

        void TickLegsFold(bool forward, bool paused, Vector3 p, Vector3 v)
        {
            float s = LegShare(tw);
            foreach (var pv in legPivots) if (pv) pv.localScale = new Vector3(1f, s, 1f);
            // the game's own leg sounds (OzPlayableShuttle.LegsFold: the whine as the unfold starts, the clunk as they lock)
            if (Crossed(LegUnfoldFrom, forward) && Sounds && AudioDirector.Has("shuttle_leg_retract")) AudioDirector.Fire("shuttle_leg_retract", p, -1, OzPlayableShuttle.LegsWhineVol, OzPlayableShuttle.LegsWhinePitchUnfold);
            if (Crossed(LegUnfoldTo, forward) && Sounds && AudioDirector.Has("shuttle_leg_thud")) AudioDirector.Fire("shuttle_leg_thud", p, -1, OzPlayableShuttle.LegsClunkLockVol, OzPlayableShuttle.LegsClunkLockPitch);
            lampMpb ??= new MaterialPropertyBlock();
            foreach (var f in footLamps)
            {   // the pads' lamps and neon blink as the ship's own (OzShuttleLights drives the source renderers)
                if (!f.src || !f.dst) continue;
                if (f.src.HasPropertyBlock()) { f.src.GetPropertyBlock(lampMpb); f.dst.SetPropertyBlock(lampMpb); }
                f.dst.enabled = f.src.enabled;
            }
            if (jets == null) return;
            bool air = tw < OzL10Briefing.Touchdown;
            if (!air && !jetsDown) { jetsDown = true; jets.Touchdown(); }
            if (air && jetsDown) { jetsDown = false; jets.TakeOff(); }
            float feet = p.y - Ground(p);
            var st = air ? (tw > OzL10Briefing.Smash - 0.8f || (tw > OzL10Briefing.Intercept && tw < OzL10Briefing.Crest + 0.4f) ? Sim.ZShuttleState.Descend : Sim.ZShuttleState.Cruise) : Sim.ZShuttleState.Landed;
            jets.Step(paused ? 0f : Time.deltaTime, st, air ? 1f : 0f, air, feet, v);
            if (shipLights)
            {   // the engine glow's flight pulse, as the game's ship (OzPlayableShuttle: period to 0.35 s, gain x 2.2 in the air), out after the crash
                float upk = air ? 1f : Mathf.Clamp01(1f - (tw - OzL10Briefing.Touchdown) / 0.8f);
                shipLights.enginePeriod = Mathf.Lerp(engPeriod0, 0.35f, upk); shipLights.engineGain = Vector2.Lerp(engGain0, engGain0 * 2.2f, upk);
            }
            if (shipExhaust && shipExhaust.enabled == air) shipExhaust.enabled = !air;
        }

        void BuildFlightLook(GameObject go)
        {
            if (!OzL10Briefing.Polish28 && !builtRedo) return;   // 1.6 kit l10_brief_redo
            try
            {
                jetLights = new Light[2];
                for (int i = 0; i < 2; i++) { var lg = new GameObject("L10_ThrusterGlow" + i); lg.transform.SetParent(ship, false); jetLights[i] = lg.AddComponent<Light>(); jetLights[i].type = LightType.Point; }
                jets = new OzShuttleJets(ship, builtRedo ? BuildRedoDoor(go) : null, jetLights);   // 1.6 kit l10_brief_redo round 3: the game's rear door kit (nozzles) on the redone film's ship
                shipLights = go.GetComponent<OzShuttleLights>(); if (shipLights) { engPeriod0 = shipLights.enginePeriod; engGain0 = shipLights.engineGain; }
                shipExhaust = go.GetComponent<OzShuttleExhaust>();
                if (builtRedo && BuildRedoLegs(go)) return;   // 1.6 kit l10_brief_redo: the game's own suspension + fold rig on the stage ship (OzPlayableShuttle.L10Stage.cs)
                // the legs: each on a pivot at its pod's underside, level with the ship (its y = the ship's up), so a scale in y folds it up
                var centres = new List<Vector3>();
                foreach (var l in legs)
                {
                    var lmf = l.t ? l.t.GetComponent<MeshFilter>() : null; if (!lmf || !lmf.sharedMesh) continue;
                    Vector3 c = ship.InverseTransformPoint(l.t.TransformPoint(lmf.sharedMesh.bounds.center));   // the mesh's own bounds (the stage is built hidden)
                    var pv = new GameObject("L10_LegFold_" + l.t.name).transform;
                    pv.SetParent(l.t.parent, false);
                    pv.SetPositionAndRotation(ship.TransformPoint(new Vector3(c.x, LegCutY, c.z)), ship.rotation);
                    l.t.SetParent(pv, true);
                    legPivots.Add(pv); centres.Add(c);
                }
                foreach (var n in new[] { "SH_LampsA", "SH_LampsB", "SH_NeonBlink" }) SplitFeet(L16AnimalKit.Find(ship, n), centres);
            }
            catch (Exception e) { Debug.LogException(e); Warn("the flight look (jets, folding legs) failed: " + e.Message); }
        }

        /// <summary>The pad-level triangles (all three corners under 0.55 m of the ship's root) of a lamp part become a part of their own on the
        /// nearest leg's pivot (same materials), so the folded leg takes its lamps along (the game's SplitFootParts, on the stage copy).</summary>
        void SplitFeet(Transform src, List<Vector3> centres)
        {
            if (!src || centres.Count == 0) return;
            var mf = src.GetComponent<MeshFilter>(); var mr = src.GetComponent<MeshRenderer>();
            if (!mf || !mr || !mf.sharedMesh || !mf.sharedMesh.isReadable) return;
            var m = mf.sharedMesh; var vtx = m.vertices; int subs = m.subMeshCount;
            var toRoot = ship.worldToLocalMatrix * src.localToWorldMatrix;
            var keep = new List<int>[subs]; var feet = new List<int>[centres.Count, subs]; int moved = 0;
            for (int s = 0; s < subs; s++)
            {
                keep[s] = new List<int>(); var tri = m.GetTriangles(s);
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    Vector3 a = toRoot.MultiplyPoint3x4(vtx[tri[i]]), b = toRoot.MultiplyPoint3x4(vtx[tri[i + 1]]), c = toRoot.MultiplyPoint3x4(vtx[tri[i + 2]]);
                    if (a.y < 0.55f && b.y < 0.55f && c.y < 0.55f)
                    {
                        Vector3 mid = (a + b + c) / 3f; int best = 0; float bd = float.MaxValue;
                        for (int k = 0; k < centres.Count; k++) { float d = new Vector2(mid.x - centres[k].x, mid.z - centres[k].z).sqrMagnitude; if (d < bd) { bd = d; best = k; } }
                        (feet[best, s] ??= new List<int>()).AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] }); moved++;
                    }
                    else keep[s].AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
                }
            }
            if (moved == 0) return;
            var km = Instantiate(m); km.name = m.name + "_L10NoFeet";
            for (int s = 0; s < subs; s++) km.SetTriangles(keep[s], s);
            mf.sharedMesh = km;
            for (int k = 0; k < centres.Count; k++)
            {
                var fm = Instantiate(m); fm.name = m.name + "_L10Foot" + k; bool any = false;
                for (int s = 0; s < subs; s++) { var l = feet[k, s] ?? new List<int>(); any |= l.Count > 0; fm.SetTriangles(l, s); }
                if (!any) { Destroy(fm); continue; }
                var go = new GameObject(src.name + "_L10Foot" + k) { layer = src.gameObject.layer };
                go.transform.SetParent(legPivots[k], false); go.transform.SetPositionAndRotation(src.position, src.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = fm;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mr.sharedMaterials; r.shadowCastingMode = mr.shadowCastingMode;
                footLamps.Add((mr, r));
            }
        }

        void Smash(Vector3 p, Quaternion q, Vector3 v)
        {
            World("l10_smash_break", SF + "v3-rock-break-a", GainSmash, 1f);
            World("l10_smash_crash", SF + "sd_rock_crash_large_b", GainSmash, 1f);
            World("l10_smash_rain", SF + "sd_debris_rain_a", GainSmash * 0.7f, 1f);
            Vector3 c = boulder ? boulder.transform.position + Vector3.up * boulderTop * 0.6f : OzL10Briefing.BoulderAt;
            if (OzL10Briefing.Polish28)
            {                                                                                              
                World("l10_smash_metal", CutSfx + "l10_smash_metal", GainSmash, 1f);
                SnowBurst(c, Mathf.RoundToInt(14 * SnowK), 5f * 1.6f, 2.4f * 1.8f);
                Vector3 foot = c; foot.y = Ground(c) + 0.5f; SnowBurst(foot, 22, 4f, 3.4f);
            }
            else SnowBurst(c, 14, 5f, 2.4f);
            ThrowCans(p, q, v, 5, "smash", 1);
            if (!boulder || !boulderMesh) return;
            boulder.SetActive(false);
            var rnd = new System.Random(1010);
            float R() => (float)rnd.NextDouble();
            var size = Vector3.Scale(boulderMesh.bounds.size, boulderScale);
            int n = 12;
            for (int i = 0; i < n; i++)
            {   // chunks of the same stone: real bodies on the debris layer (they touch the world, never units)
                var go = new GameObject("L10_BoulderChunk" + i) { layer = BuildingBreaker.DebrisLayer };
                go.transform.SetParent(root, true);
                float s = Mathf.Lerp(0.16f, 0.3f, R());
                go.transform.localScale = boulderScale * s;
                var off = new Vector3((R() - 0.5f) * size.x * 0.7f, R() * size.y * 0.8f, (R() - 0.5f) * size.z * 0.7f);
                go.transform.SetPositionAndRotation(boulder.transform.position + off, UnityEngine.Random.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = boulderMesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = boulderMats;
                var box = go.AddComponent<BoxCollider>(); box.center = boulderMesh.bounds.center; box.size = boulderMesh.bounds.size * 0.9f;
                var rb = go.AddComponent<Rigidbody>(); rb.mass = 40f * s; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                Vector3 outward = off; outward.y = 0f; outward = outward.sqrMagnitude > 1e-3f ? outward.normalized : UnityEngine.Random.onUnitSphere;
                rb.linearVelocity = outward * Mathf.Lerp(3f, 7f, R()) + Vector3.up * Mathf.Lerp(3f, 7f, R()) + v * 0.25f;
                rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 8f;
                chunks.Add(go); Chunks++;
            }
        }

        // ------------------------------------------------------------------------------------------------ the cans
        void ThrowCans(Vector3 p, Quaternion q, Vector3 v, int count, string how, int seed)
        {
            if (!OzFuelCan.Enabled) return;
            var rnd = new System.Random(4100 + seed);
            float R() => (float)rnd.NextDouble();
            var at = new List<Vector3>(); var rot = new List<Quaternion>(); var vel = new List<Vector3>(); var spin = new List<Vector3>(); var crushed = new List<bool>();
            Vector3 fwd = q * Vector3.forward, side = q * Vector3.right; float half = OzL10Camera.ShipHalf;
            for (int i = 0; i < count; i++)
            {   // out of the open rear and the broken plating: the ship's own speed, a spray to the sides and up
                at.Add(p - fwd * half * Mathf.Lerp(0.5f, 0.95f, R()) + side * (R() - 0.5f) * 2.2f + Vector3.up * Mathf.Lerp(0.8f, 1.8f, R()));
                rot.Add(UnityEngine.Random.rotation);
                vel.Add(v * 0.55f + side * (R() - 0.5f) * 9f + Vector3.up * Mathf.Lerp(3f, 6.5f, R()) - fwd * Mathf.Lerp(0.5f, 3f, R()));
                spin.Add(UnityEngine.Random.insideUnitSphere * Mathf.Lerp(8f, 15f, R()));
                crushed.Add(R() < OzFuelCan.CrushedShare);
            }
            float dieIn = Mathf.Max(2f, OzL10Briefing.RedHandBack - tw + 2f);
            var b = OzFuelCan.Throw(-1010 - seed, "l10 briefing " + how, false, p, new List<Collider>(), at, rot, vel, spin, crushed, dieIn, 4100 + seed);
            if (b != null) { batches.Add(b); CansThrown += b.count; }
        }

        void TickCans(bool forward)
        {
            // two cans fly past the lens in Brad's pause, on set lines beside it (0.8 m and 1.4 m), in the chase camera's own frame
            for (int i = 0; i < 2; i++)
            {
                var c = lensCans[i]; if (!c) continue;
                float t0 = OzL10Briefing.CansPastLens[i], s = (tw - t0) / 0.55f;
                bool on = s >= 0f && s <= 1f;
                if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
                if (!on) continue;
                OzL10Camera.Red(builtRedo ? "r_cans" : "chase_cans", tw, 0f, Ground, Vector3.zero, Quaternion.identity, 32f, out var cp, out var cr, out _);   // 1.6 kit l10_brief_redo
                OzL10Briefing.ShuttlePose(t0, Ground, out var sp, out var sq, out _);
                OzL10Camera.Red(builtRedo ? "r_cans" : "chase_cans", t0, 0f, Ground, Vector3.zero, Quaternion.identity, 32f, out var cp0, out var cr0, out _);   // 1.6 kit l10_brief_redo
                Vector3 a = Quaternion.Inverse(cr0) * (sp - sq * Vector3.forward * OzL10Camera.ShipHalf + Vector3.up * 0.6f - cp0);   // the ramp, in the lens's frame
                Vector3 b = new Vector3(i == 0 ? -1.7f : 2.2f, i == 0 ? 0.35f : 0.55f, -2.5f);                                          // past the lens, behind it (round 4: wider, they read large)
                float e = Mathf.Pow(s, 1.3f);
                Vector3 local = Vector3.Lerp(a, b, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.6f;
                c.SetPositionAndRotation(cp + cr * local, Quaternion.Euler(tw * 620f + i * 90f, tw * 410f, tw * 250f));
                if (Crossed(t0 + 0.38f, forward)) { World("l10_can_whoosh_" + i, SF + "SoundV3/s3_toss_whoosh_b", GainWhoosh, 1.1f + 0.1f * i); World("l10_can_clink_" + i, SF + "Foley/sd_can_clink_a", GainWhoosh * 0.6f, 1f + 0.08f * i); }
            }
            // the lone can: off the hull top, down its side, into the snow on 13.76 s
            if (loneCan)
            {
                float from = builtRedo ? OzL10RedoData.Stop + 0.25f : 13.40f, to = builtRedo ? OzL10RedoData.Stop + 0.80f : OzL10Briefing.LoneClink;   // 1.6 kit l10_brief_redo
                bool on = tw >= from;
                if (loneCan.gameObject.activeSelf != on) loneCan.gameObject.SetActive(on);
                if (on)
                {
                    OzL10Briefing.ShuttlePose((builtRedo ? OzL10RedoData.Stop + 2.5f : OzL10Briefing.Stop + 1f), Ground, out var sp, out var sq, out _);   // 1.6 kit l10_brief_redo
                    Vector3 top = mkTop ? mkTop.position : sp + Vector3.up * 2.5f, side = sq * Vector3.right;
                    Vector3 land = sp + side * (OzL10Camera.ShipHalf * 0.45f + 1.2f) - sq * Vector3.forward * 1.5f; land.y = Ground(land) + 0.1f;
                    float s = Mathf.Clamp01((tw - from) / (to - from)), e = s * s;
                    Vector3 pos = Vector3.Lerp(top, land, e) + Vector3.up * Mathf.Sin(s * Mathf.PI) * 0.4f;
                    loneCan.SetPositionAndRotation(pos, s < 1f ? Quaternion.Euler(0f, 30f, s * 540f) : Quaternion.Euler(0f, 30f, 90f));
                }
                if (Crossed(to, forward) && !OzL10Briefing.Polish28) World("l10_lone_clink", SF + "Foley/sd_can_clink_tub", GainClank * 0.8f, 1f);   // polish28: no comic clink over the crash
            }
        }

        // ------------------------------------------------------------------------------------------------ the penguins
        sealed class Pen { public Transform root, model; public PlayableGraph graph; public AnimationClipPlayable play, play2; public AnimationMixerPlayable mix; public float yaw, phase, delay; public bool scuttle; public Vector3 home;
            public Vector3 printAt; public float printAcc; public bool printLeft, printInit; }   // 1.6 kit l10_brief_redo round 4: its footprints in the level's trail picture
        readonly List<Pen> pens = new List<Pen>();
        const float PenFps = 24f;
        static readonly Vector3 PassPoint = new Vector3(74f, 0f, -127f);                                  // the route's point at OverPenguins
        bool levelScanned;

        void BuildPenguins()
        {
            var prefab = Resources.Load<GameObject>(L07HutAnimals.Res + "Penguin");
            AnimationClip clip = null;
            foreach (var c in Resources.LoadAll<AnimationClip>(L07HutAnimals.Res + "Penguin")) if (c && !c.name.StartsWith("__preview__")) { clip = c; break; }
            if (!prefab || !clip) { Warn("no penguin model / take in Resources/" + L07HutAnimals.Res + "Penguin: the colony shot has no penguins of the stage"); return; }
            var mat = new Material(DetailKit.Lit) { name = "L10Brief_Penguin", hideFlags = HideFlags.DontSave };
            var tex = Resources.Load<Texture2D>(L07HutAnimals.Res + "penguin_tex");
            if (tex) { if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex); else mat.mainTexture = tex; }
            DetailKit.F(mat, "_UseVertexColor", 0f); DetailKit.F(mat, "_TeamMode", 0f); DetailKit.F(mat, "_Stylize", 1f); DetailKit.F(mat, "_SoftFill", 0.2f); DetailKit.F(mat, "_AmbientBoost", 1f);
            DetailKit.F(mat, "_Smoothness", 0.2f); DetailKit.F(mat, "_Metallic", 0f); DetailKit.F(mat, "_NightClass", 0f); DetailKit.F(mat, "_SnowOff", 1f);
            DetailKit.C(mat, "_BaseColor", Color.white); DetailKit.C(mat, "_EmissionColor", Color.black);
            var rnd = new System.Random(77);
            float R() => (float)rnd.NextDouble();
            var colony = OzL10Briefing.Colony;
            for (int i = 0, tries = 0; i < PenguinCount && tries < 200; tries++)
            {
                float ang = R() * Mathf.PI * 2f, rad = Mathf.Lerp(1.2f, 4.8f, R());
                var at = colony + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                if (OpenZFxPlayer.IsWaterTile(at)) continue;                                                   // on the snow and the ice edge's land, never on the lake sheet
                { var lens = OzL10Briefing.PenguinCam; lens.y = 0f; if ((new Vector3(at.x, 0f, at.z) - lens).sqrMagnitude < 3.4f * 3.4f) continue; }   // round 4: none nearer the lens than 3.4 m (a dark wall of feathers)
                bool near = false; foreach (var o in pens) if ((o.home - at).sqrMagnitude < 0.9f * 0.9f) near = true;
                if (near) continue;
                at.y = Ground(at);
                var pen = new Pen { root = new GameObject("L10_Penguin" + i).transform, home = at, yaw = R() * 360f, phase = R() * 2.4f, delay = R() * 0.25f, scuttle = i == 2 || i == 7 };
                pen.root.SetParent(root, false); pen.root.position = at;
                var orient = new GameObject("Orient").transform; orient.SetParent(pen.root, false);
                var go = Instantiate(prefab, orient, false); go.name = "Model"; pen.model = go.transform;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var rd in go.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = new Material[Mathf.Max(1, rd.sharedMaterials.Length)]; for (int k = 0; k < arr.Length; k++) arr[k] = mat; rd.sharedMaterials = arr;
                    if (rd is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                }
                var head = L16AnimalKit.Find(pen.model, "head"); var tail = L16AnimalKit.Find(pen.model, "tail_1");
                if (head && tail)
                {   // head ahead of the tail along +Z, to the nearest quarter turn (as the level's own penguins)
                    var d = pen.root.InverseTransformPoint(head.position) - pen.root.InverseTransformPoint(tail.position);
                    orient.localRotation = Quaternion.Euler(0f, -Mathf.Round(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg / 90f) * 90f, 0f);
                }
                var an = go.GetComponent<Animator>(); if (!an) an = go.AddComponent<Animator>();
                an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                pen.graph = PlayableGraph.Create("OpenZ.L10Penguin" + i);
                pen.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(pen.graph, "L10Penguin", an);
                pen.play = AnimationClipPlayable.Create(pen.graph, clip); pen.play.SetApplyFootIK(false); pen.play.SetSpeed(0.0);
                // 1.6 kit l10_brief_redo round 4: a second sample of the same take and a mixer, so a change of take and the run's loop seam are cross-faded (never a one-frame jump)
                pen.play2 = AnimationClipPlayable.Create(pen.graph, clip); pen.play2.SetApplyFootIK(false); pen.play2.SetSpeed(0.0);
                pen.mix = AnimationMixerPlayable.Create(pen.graph, 2); pen.graph.Connect(pen.play, 0, pen.mix, 0); pen.graph.Connect(pen.play2, 0, pen.mix, 1);
                pen.mix.SetInputWeight(0, 1f); pen.mix.SetInputWeight(1, 0f);
                output.SetSourcePlayable(pen.mix);
                pen.graph.Play();
                pens.Add(pen); i++; PenguinsBuilt++;
            }
        }

        void TickPenguins(bool forward)
        {
            if (pens.Count == 0) return;
            OzL10Briefing.ShuttlePose(tw, Ground, out var sp, out _, out _);
            for (int i = 0; i < pens.Count; i++)
            {
                var p = pens[i]; if (!p.root) continue;
                float look0 = 9.0f + p.delay, frame;
                Vector3 pos = p.home;
                if (tw < look0) frame = 111f + Mathf.Repeat(tw + p.phase, (170f - 111f) / PenFps) * PenFps;                         // idle
                else if (p.scuttle && tw >= 9.75f && tw < 11.2f) frame = 31f + Mathf.Repeat(tw - 9.75f, (43f - 31f) / PenFps) * PenFps;   // two of them panic and scuttle off
                else frame = Mathf.Min(110f, 51f + (tw - look0) * PenFps);                                                          // the look: heads up, following it
                if (p.scuttle && tw >= 9.75f)
                {   // away from the point the ship roared over, at the penguin's own panic pace (1.067 m/s), for 1.45 s
                    Vector3 away = p.home - PassPoint; away.y = 0f; away = away.sqrMagnitude > 1e-3f ? away.normalized : Vector3.right;
                    pos = p.home + away * 1.067f * Mathf.Min(tw - 9.75f, 1.45f);
                }
                pos.y = Ground(pos);
                // the body turns to the ship once it is heard (a quick waddle-turn, at most 240 deg/s)
                float want = p.yaw;
                if (tw >= look0 - 0.3f) { Vector3 d = sp - pos; d.y = 0f; if (d.sqrMagnitude > 1f) want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
                if (!(p.scuttle && tw >= 9.75f))
                {                                                                                                                                    
                                                                                                                                              
                    Vector3 tc = OzL10Briefing.PenguinCam - pos; tc.y = 0f;
                    if (tc.sqrMagnitude > 0.01f) { float camYaw = Mathf.Atan2(tc.x, tc.z) * Mathf.Rad2Deg; want = camYaw + Mathf.Clamp(Mathf.DeltaAngle(camYaw, want), -PenFaceMax, PenFaceMax); }
                }
                else want += 180f;
                float dt = Mathf.Clamp(tw - prevTw, 0f, 0.1f);
                p.yaw = Mathf.MoveTowardsAngle(p.yaw, want, 240f * dt);
                p.root.SetPositionAndRotation(pos, Quaternion.Euler(0f, p.yaw, 0f));
                if (p.graph.IsValid()) { p.play.SetTime(frame / PenFps); p.graph.Evaluate(0f); }
            }
            // three honks of surprise as it roars over them
            if (Crossed(9.72f, forward)) Honk(0, 1.0f);
            if (Crossed(9.86f, forward)) Honk(1, 1.08f);
            if (Crossed(10.05f, forward)) Honk(2, 0.94f);
        }

        void Honk(int i, float pitch)
        {
            string own = OzL10Briefing.HonkRes + (char)('a' + i);
            if (Clip(own)) { World("l10_penguin_honk_" + i, own, GainHonk, pitch); return; }
            World("l10_penguin_honk_" + i + "_standin", A + "Ambience/sd_gull_call_" + (i % 2 == 0 ? "a" : "b"), GainHonk * 0.7f, 0.62f * pitch);   // STAND-IN until the penguin honks exist (BRIEFING_L10.md 7.3)
        }

        void HideLevelPenguins(bool on)
        {
            if (on)
            {
                if (levelScanned) { foreach (var h in hiddenLevel) if (h.r) h.r.enabled = false; foreach (var w in wreckHid) if (w) w.forceRenderingOff = true; return; }
                levelScanned = true;
                var ha = L07HutAnimals.I;
                if (ha)
                    foreach (var r in ha.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!r || (r.transform.position - OzL10Briefing.Colony).sqrMagnitude > ColonyHide * ColonyHide) continue;
                        hiddenLevel.Add((r, r.enabled)); r.enabled = false; PenguinsHidden++;
                    }
                HideWreckNeighbours();
            }
            else { foreach (var h in hiddenLevel) if (h.r) h.r.enabled = h.was; hiddenLevel.Clear(); foreach (var w in wreckHid) if (w) w.forceRenderingOff = false; wreckHid.Clear(); levelScanned = false; }
        }

                                                                                                                                               
                                                                                                                                             
                                                                                                                                        
                                                  
        readonly List<Renderer> wreckHid = new List<Renderer>();
        void HideWreckNeighbours()
        {
            if (OzL10Briefing.WreckClear <= 0f) return;
            Vector3 a = OzL10Briefing.StopAt, b = builtRedo ? OzL10RedoData.Boulder : OzL10Briefing.BoulderAt; float r2 = OzL10Briefing.WreckClear * OzL10Briefing.WreckClear;
            var names = new List<string>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (root && r.transform.IsChildOf(root)) continue;
                var tr = r.transform.root; string rn = tr ? tr.name : "";
                if (rn == "Environment" || rn == "L10_Outer" || rn == "L10_U2b" || rn == "SKIRT" || rn == "OZ_TowerMounts_Baked" || rn.StartsWith("L10_")) continue;
                var bd = r.bounds; if (Mathf.Max(bd.size.x, Mathf.Max(bd.size.y, bd.size.z)) > 7f) continue;
                Vector3 c = bd.center; c.y = 0f; Vector3 fa = a, fb = b; fa.y = fb.y = 0f;
                if ((c - fa).sqrMagnitude > r2 && (c - fb).sqrMagnitude > r2) continue;
                wreckHid.Add(r); r.forceRenderingOff = true; WreckHidden++;                                   // not enabled = false: OpenZDamageStates turns a living unit's gear back on
                if (names.Count < 10 && !names.Contains(r.transform.parent ? r.transform.parent.name : r.name)) names.Add(r.transform.parent ? r.transform.parent.name : r.name);
            }
            Debug.Log($"[OpenZ L10 briefing] round 4: {WreckHidden} renderers hidden round the wreck ({string.Join(", ", names)})");
        }

        // ------------------------------------------------------------------------------------------------ build (hidden, in the level's first frame)
        void Prepare()
        {
            if (built || buildFailed || !game || OzPlayBlue.Active) return;
            try
            {
                builtRedo = OzL10Redo.On;   // 1.6 kit l10_brief_redo
                root = new GameObject("L10BriefingActors").transform; root.SetParent(transform, false);
                BuildShip();
                BuildBoulder();
                BuildPenguins();
                BuildCans();
                foreach (var f in WarmClips) Clip(f);
                if (builtRedo) { foreach (var f in WarmRedo) Clip(f); MeasureFits(); }   // 1.6 kit l10_brief_redo
                built = true; Show(false);
                Built = $"ship {(ship ? "yes" : "NO")}, half length {OzL10Camera.ShipHalf:F1} m, {legs.Count} struts, boulder {(boulder ? "yes, top " + boulderTop.ToString("F1") + " m" : "NO")}, {pens.Count} penguins, video {(camClip ? "yes" : "NO SIGNAL")}";
                Debug.Log("[OpenZ L10 briefing] built: " + Built);
            }
            catch (Exception e) { Debug.LogException(e); buildFailed = true; Scrap(); Warn("the stage could not be built: nothing of it stays in the level"); }
        }

        void BuildShip()
        {
            var prefab = Resources.Load<GameObject>(OzPlayableShuttle.UnitPrefabPath);
            if (!prefab) { Warn("the shuttle view prefab Resources/" + OzPlayableShuttle.UnitPrefabPath + " is missing: no ship"); return; }
            var hold = new GameObject("L10_ShipHold"); hold.SetActive(false);                               // nothing of the copy wakes before it is stripped
            var go = Instantiate(prefab, hold.transform);
            var dec = go.GetComponent<L16Shuttle>();
            if (dec)
            {
                foreach (var pc in dec.pieces) if (pc) foreach (var r in pc.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                if (dec.wreck) dec.wreck.gameObject.SetActive(false);
                DestroyImmediate(dec);
            }
            var dp = go.GetComponent<DetailProp>(); if (dp) DestroyImmediate(dp);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;              // a picture, not a body
            go.name = "L10_Shuttle";
            go.transform.SetParent(root, false); go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            Destroy(hold);
            var tp = go.GetComponent<TeamPaint>(); if (tp) tp.Team = Team.Red;
            var lt = go.GetComponent<OzShuttleLights>(); if (lt) lt.SetTeam(TeamColors.Shown(Team.Red));
            ship = go.transform;
            // its size in its own frame: the chase distances start behind its tail
            bool any = false; Bounds b = new Bounds();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                var lb = r.bounds; var lc = ship.InverseTransformPoint(lb.center);
                var ext = lb.extents; var bb = new Bounds(lc, ext * 2f);
                if (!any) { b = bb; any = true; } else b.Encapsulate(bb);
            }
            if (any) { shipBoundsMin = b.min; shipBoundsMax = b.max; OzL10Camera.ShipHalf = Mathf.Clamp(b.extents.z, 2f, 14f); }
            foreach (var n in new[] { "SH_Leg_FL", "SH_Leg_FR", "SH_Leg_BL", "SH_Leg_BR" }) { var l = L16AnimalKit.Find(ship, n); if (l) legs.Add((l, l.localPosition)); }
            mkExhaust = L16AnimalKit.Find(ship, "MK_Exhaust_R"); mkTop = L16AnimalKit.Find(ship, "MK_Top"); mkPadL = L16AnimalKit.Find(ship, "MK_Pad_BL");
            BuildFlightLook(go);
        }

        void BuildBoulder()
        {
            MeshFilter src = null;
            foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (!mf || !mf.sharedMesh || mf.transform.IsChildOf(transform)) continue;
                string n = mf.gameObject.name;
                if (n.StartsWith("WIN_rock_boulders_a") && !n.Contains("LOD1") && !n.Contains("LOD2")) { src = mf; break; }
                if (!src && n.IndexOf("boulder", StringComparison.OrdinalIgnoreCase) >= 0 && !n.Contains("LOD")) src = mf;
            }
            var srcR = src ? src.GetComponent<MeshRenderer>() : null;
            if (!src || !srcR) { Warn("no boulder of the level found (WIN_rock_boulders_a): the smash has no rock to break"); return; }
            if (builtRedo) { BuildBoulderRedo(src, srcR); return; }   // 1.6 kit l10_brief_redo
            boulderMesh = src.sharedMesh; boulderMats = srcR.sharedMaterials;
            boulderScale = src.transform.lossyScale * OzL10Briefing.BoulderScale;
            boulder = new GameObject("L10_StageBoulder");                                                   // a stage copy: never a rock of the map
            boulder.transform.SetParent(root, false);
            boulder.transform.localScale = boulderScale;
            boulder.AddComponent<MeshFilter>().sharedMesh = boulderMesh;
            boulder.AddComponent<MeshRenderer>().sharedMaterials = boulderMats;
            var at = OzL10Briefing.BoulderAt; float g = Ground(at);
            float bottom = boulderMesh.bounds.min.y * boulderScale.y;
            boulder.transform.SetPositionAndRotation(new Vector3(at.x, g - bottom - 0.15f, at.z), Quaternion.Euler(0f, 37f, 0f));
            boulderTop = boulderMesh.bounds.size.y * boulderScale.y;
            // the ship's flight clips its top: the route's smash point sits so that the ship's lowest point meets the boulder's top
            float drop = any3(shipBoundsMin) ? -shipBoundsMin.y : 1.5f;
            int k = Array.FindIndex(OzL10Briefing.Route, r => Mathf.Abs(r.x - OzL10Briefing.Smash) < 0.01f);
            if (k >= 0 && k + 1 < OzL10Briefing.Route.Length)
            {
                var r0 = OzL10Briefing.Route[k]; OzL10Briefing.Route[k] = new Vector4(r0.x, r0.y, boulderTop + drop - 0.35f, r0.w);
                var r1 = OzL10Briefing.Route[k + 1]; OzL10Briefing.Route[k + 1] = new Vector4(r1.x, r1.y, boulderTop + drop + 1.1f, r1.w);
            }
        }
        static bool any3(Vector3 v) => v.sqrMagnitude > 1e-6f;

        void BuildCans()
        {
            var kit = AnticKit.Get();
            if (!kit || !kit.can) { Warn("no rocket fuel can in the antics kit: no cans past the lens"); return; }
            Transform Make(string name)
            {
                float tall = name.StartsWith("L10_LensCan") ? LensCanTall : 0.32f * 1.5f;                    // round 4: the two past the lens at the can's own size
                var h = AnticFx.Make(kit.can, name, kit.canMat); if (!h) return null;
                h.SetParent(root, true);
                var mf = h.GetComponentInChildren<MeshFilter>(true);
                if (mf && mf.sharedMesh) { var s = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale); float m = Mathf.Max(s.x, Mathf.Max(s.y, s.z)); if (m > 1e-4f) h.localScale *= tall / m; }
                foreach (var c in h.GetComponentsInChildren<Collider>(true)) Destroy(c);
                h.gameObject.SetActive(false); props.Add(h.gameObject);
                return h;
            }
            lensCans[0] = Make("L10_LensCan0"); lensCans[1] = Make("L10_LensCan1"); loneCan = Make("L10_LoneCan");
        }

        static readonly string[] WarmClips =
        {
            A + "Shuttle/shuttle_hover_loop", A + "Shuttle/shuttle_spool_up", A + "Shuttle/shuttle_skid_scrape", A + "Shuttle/shuttle_crash_fall", A + "Shuttle/shuttle_door_open",
            SF + "Foley/sd_can_clatter_a", SF + "Foley/sd_can_clatter_c", SF + "Foley/sd_can_clink_a", SF + "Foley/sd_can_clink_b", SF + "Foley/sd_can_clink_tub",
            SF + "SoundV3/s3_toss_whoosh_b", SF + "sd_alarm_klaxon", SF + "demo-flyby-whoosh", SF + "v3-rock-break-a", SF + "sd_rock_crash_large_b", SF + "sd_debris_rain_a",
            SF + "L16/sd_fire_dying_hiss", SF + "sd_door_heavy_close_a", A + "Ambience/sd_gull_call_a", A + "Ambience/sd_gull_call_b",
            CutSfx + "l10_stall_alarm", CutSfx + "l10_crash_impact", CutSfx + "l10_crash_skid", CutSfx + "l10_smash_metal",
        };

        void Show(bool on)
        {
            if (!root) return;
            root.gameObject.SetActive(on);
            foreach (var g in props) if (g && !on) g.SetActive(false);
        }

        // ------------------------------------------------------------------------------------------------ release: nothing survives the hand-back
        void Release(string why)
        {
            if (!staged) return;
            staged = false; Released++;
            StopLoop(ref flightLoop, "l10_flight_loop", why); StopLoop(ref cabinBed, "l10_cabin_rattle", why); StopLoop(ref skidLoop, "l10_skid", why);
            foreach (var s in pool) if (s && s.isPlaying) s.Stop();
            if (vp && vp.isPlaying) vp.Stop();
            HideLevelPenguins(false);
            ZodBriefing.L10Release();
            Scrap();
            Debug.Log($"[OpenZ L10 briefing] released ({why}): {Leftovers()} stage objects left in the world");
        }

        /// <summary>Every object of the stage goes (a failed build, a release, the scene's end). Nothing of it stays in the level.</summary>
        void Scrap()
        {
            foreach (var b in batches) if (b != null) foreach (var c in b.cans) if (c && c.Of == b) c.gameObject.SetActive(false);
            batches.Clear();
            foreach (var g in chunks) if (g) Destroy(g);
            chunks.Clear(); props.Clear();
            foreach (var p in pens) if (p.graph.IsValid()) p.graph.Destroy();
            pens.Clear();
            if (jets != null) { jets.Dispose(); jets = null; }
            RealEnd();   // 1.6 kit l10_brief_redo round 4: the film's real shuttle leaves the rules and the world
            OzL10StartShuttle.HandBack(game);   // 1.6 kit l10_start_shuttle: the SHUTTLE box ship stands on its spot (nothing if the box did not ask)
            RedoLookRelease();   // 1.6 kit l10_brief_redo round 3: the game's camera rule and the film's blur volume back
            legPivots.Clear(); footLamps.Clear(); shipLights = null; shipExhaust = null; jetsDown = false; stageRig = null;   // 1.6 kit l10_brief_redo
            if (root) Destroy(root.gameObject);
            root = null; ship = null; boulder = null; legs.Clear(); lensCans = new Transform[2]; loneCan = null;
            built = false;
        }

        /// <summary>Play check after the hand-back: objects of the stage still in the world (0 is the only good answer).</summary>
        public static int Leftovers()
        {
            int n = 0;
            if (I && I.root) n += I.root.GetComponentsInChildren<Transform>(true).Length;
            if (I) foreach (var g in I.chunks) if (g) n++;
            if (I) foreach (var b in I.batches) if (b != null) foreach (var c in b.cans) if (c && c.gameObject.activeInHierarchy) n++;
            return n;
        }

        // ------------------------------------------------------------------------------------------------ snow and smoke (the game's puff channel)
        static void Puff(Vector3 at, Vector3 vel, float size, float life, float alpha, Color c)
        {
            var d = DustTrails.I; if (!d) return;
            d.Emit(at, vel, size, life, alpha, c);
        }
        // 1.6 kit l10_brief_redo round 2 (29 Nov): shares of a burst's puff size, life and number, 1 but while the redone film's stage sets
        // them for one call (OzL10BriefingStage.Redo.cs, the boulder's burst). At 1 every burst is exactly as before.
        static float burstSizeK = 1f, burstLifeK = 1f, burstCountK = 1f;
        static void SnowBurst(Vector3 at, int n, float speed, float size)
        {
            if (burstCountK != 1f) n = Mathf.Max(4, Mathf.RoundToInt(n * burstCountK));
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0.35f + 0.4f * Mathf.Abs(Mathf.Sin(a * 3f)), Mathf.Sin(a));
                Puff(at + dir * 0.6f, dir * speed * UnityEngine.Random.Range(0.6f, 1f), size * burstSizeK * UnityEngine.Random.Range(0.8f, 1.3f), UnityEngine.Random.Range(1.6f, 2.6f) * burstLifeK, 0.7f, OzWinter.DustSnow);
            }
        }

        // ------------------------------------------------------------------------------------------------ sounds
        static float Db(float db) => Mathf.Pow(10f, db / 20f);
        static float Bus() => CombatAudio.I ? CombatAudio.I.volume * CombatAudio.BusGain(CombatAudio.Bus.World) : 0.55f;

        AudioClip Clip(string res)
        {
            if (!clips.TryGetValue(res, out var c)) clips[res] = c = Resources.Load<AudioClip>(res);
            return c;
        }

        AudioSource Free()
        {
            foreach (var s in pool) if (s && !s.isPlaying) return s;
            var n = gameObject.AddComponent<AudioSource>();
            n.playOnAwake = false; n.spatialBlend = 0f; n.dopplerLevel = 0f; n.bypassReverbZones = true; n.priority = 60; n.ignoreListenerPause = false;
            pool.Add(n);
            return n;
        }

        AudioSource One(string src, string id, string res, float vol, float pitch, float maxLen)
        {
            if (!Sounds) return null;
            var clip = Clip(res);
            if (!clip) { OzSoundLog.Add(src, id, null, "DROP clip missing (" + res + ")"); Warn("silent cue " + id + ": Resources/" + res + " is missing"); return null; }
            var s = Free();
            s.clip = clip; s.loop = false; s.pitch = pitch; s.volume = Mathf.Clamp01(vol);
            s.Play();
            if (maxLen > 0f) s.SetScheduledEndTime(AudioSettings.dspTime + maxLen / Mathf.Max(0.1f, pitch));
            SoundsStarted++; OzSoundLog.Add(src, id, clip.name, "PLAY 2D briefing " + (src == SrcWin ? "window" : OzL10Camera.Now) + (duck < 0.999f && src == Src ? " (under the voice)" : ""), s.volume);
            return s;
        }
        void World(string id, string res, float gain, float pitch, float maxLen = 0f) => One(Src, id, res, gain * Bus() * duck, pitch, maxLen);
        void Win(string id, string res, float db, float pitch, float maxLen = 0f) => One(SrcWin, id, res, ZodBriefing.L10VoiceGain * Db(db), pitch, maxLen);

        AudioSource Loop(string id, string res, float pitch, string src, float lowPass = 0f)
        {
            if (!Sounds) return null;
            var clip = Clip(res);
            if (!clip) { OzSoundLog.Add(src, id, null, "DROP clip missing (" + res + ")"); return null; }
            var host = gameObject;
            if (lowPass > 0f) { host = new GameObject(id); host.transform.SetParent(transform, false); }   // the filter on its own object: it muffles this loop only (the snow)
            var s = host.AddComponent<AudioSource>();
            if (lowPass > 0f) { var lp = host.AddComponent<AudioLowPassFilter>(); if (lp) lp.cutoffFrequency = lowPass; }   // 28 Nov exe gate: the player refuses a low-pass filter on an object without an AudioSource (NullReferenceException at the L10 red touchdown in the IL2CPP exe): the source first, then the filter
            s.playOnAwake = false; s.spatialBlend = 0f; s.dopplerLevel = 0f; s.bypassReverbZones = true; s.priority = 50; s.loop = true; s.clip = clip; s.pitch = pitch; s.volume = 0f;
            s.Play();
            SoundsStarted++; OzSoundLog.Add(src, id, clip.name, "LOOP 2D briefing");
            return s;
        }
        void StopLoop(ref AudioSource s, string id, string why)
        {
            if (!s) return;
            s.Stop(); OzSoundLog.Add(Src, id, s.clip ? s.clip.name : null, "STOP loop (" + why + ")");
            if (s.gameObject != gameObject) Destroy(s.gameObject); else Destroy(s);
            s = null;
        }

        void TickLoops(bool paused)
        {
            // the ship's flight loop under shots 1-5 (pitch up, a 2 Hz wobble), the doppler of the pass over the penguins; gone at the touchdown
            if (tw < OzL10Briefing.Touchdown)
            {
                if (!flightLoop) flightLoop = Loop("l10_flight_loop", A + "Shuttle/shuttle_hover_loop", 1.15f, Src);
                if (flightLoop)
                {
                    float pitch = 1.15f + 0.04f * Mathf.Sin(tw * 2f * Mathf.PI * 2f), vol = GainLoop;
                    if (OzL10Camera.Now == "penguin_cam")
                    {   // heard from the ground: louder as it comes, the pitch falls as it passes
                        OzL10Briefing.ShuttlePose(tw, Ground, out var sp, out _, out var sv);
                        var cam = OzL10Briefing.PenguinCam; Vector3 to = cam - sp; float dist = to.magnitude;
                        float closing = dist > 0.1f ? Vector3.Dot(sv, to / dist) : 0f;
                        pitch *= Mathf.Clamp(343f / Mathf.Max(200f, 343f - closing), 0.85f, 1.2f);
                        vol *= Mathf.Clamp(24f / Mathf.Max(8f, dist), 0.25f, 1.6f);
                    }
                    flightLoop.pitch = pitch; flightLoop.volume = paused ? 0f : Mathf.Clamp01(vol * Bus() * duck);
                }
            }
            else if (flightLoop)
            {
                flightLoop.volume = Mathf.MoveTowards(flightLoop.volume, 0f, Time.unscaledDeltaTime / 0.3f);
                if (flightLoop.volume <= 0.001f) StopLoop(ref flightLoop, "l10_flight_loop", "the touchdown");
            }
            if (skidLoop)
            {
                OzL10Briefing.ShuttlePose(tw, Ground, out _, out _, out var v);
                skidLoop.volume = paused ? 0f : Mathf.Clamp01(GainSkid * Mathf.Clamp01(v.magnitude / 10f + 0.2f) * Bus() * duck);
            }
        }

        /// <summary>Play check: the stage in one line.</summary>
        public static string Status()
        {
            if (!I) return "L10 briefing stage: none (not level 10, PLAY AS BLUE, or oz_l10_brief = 0)";
            return $"L10 briefing stage: {(I.staged ? "staged" : "idle")} at {I.tw:F2} s (line {I.tl:F2} s), shot {OzL10Camera.Now}, built: {Built}, flights {Flights}, released {Released}, sounds {SoundsStarted}, "
                 + $"cans {CansThrown}, chunks {Chunks}, penguins {PenguinsBuilt} (level penguins hidden {PenguinsHidden}), video seeks {VideoSeeks}, leftovers {Leftovers()}"
                 + (LastWarning.Length > 0 ? ", last warning: " + LastWarning : "") + (I.builtRedo ? "; " + RedoStatus() : "");   // 1.6 kit l10_brief_redo
        }
    }
}

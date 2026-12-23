                                                                                                                                         
                                                                                                                                       
                                                                                                                  
                                                                                                                                   
                                                                                                                                    
                                                                                                                                       
                                                                                                                                     
                                              
                                                                                                                                     
                                                                                                                                 
                                                                                                             
                                                                                                                                  
                                                                                                                                  
                                                                                                                                   
                                                                                                                                    
                                                                                                                                      
                                                                                                                     
                                                                                                                                    
                                                                                                                                      
                                                                                                                                    
                                    
                                                                                                                                   
                                                                                                                                    
                                                                                                                                     
                                                                                                                    
                                                                                                                                    
                                                                                                                             
                                                                                                                                
                                                                                                                                 
                                                                                                                                        
                                                                                        
                                                                                                                                        
                                                                                                                                        
                                                                                                                                        
                                                                                                                                      
                                                                                                               
                                                                                                                                         
                                                                                                                                       
                                                                                                                       
                                                                                                                                         
                                                                                                                                         
                                                                                         
                                                                                                                                          
                                                                                          
                                                                                                      
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public sealed partial class OzL10BriefingStage
    {
        /// <summary>Redo tuning (Play): how far the belly should pass over the blocks of The Wall (m); the downwash's reach (root over the
        /// ground, m); the plough's puffs a second per (m/s x g); the idle engine loop's gain after the crash.</summary>
        public static float WallClear = 1.0f, WashBelow = 7f, PloughRate = 2.2f, IdleGain = 0.7f;
                                                                                                                                               
                                                                                                                                         
                                                                                                                    
        public static string RedoLegs = "not built"; public static float PenTopSeen = -1f, WallTopSeen = -1f, PassRootSeen = -1f, PassClearSeen = -1f;

        bool builtRedo; OzPlayableShuttle stageRig; float washNext, ploughAcc, passMin = 99f; bool fitsAtStage;

                                                                         
                                                                                                                                               
                                                                                                                                          
                                                                               
        public static bool JetLook = true;
        /// <summary>Flight (pads 4 m up or more): the flame core and the halo as shares of the game's (CoreScale 4.0, HaloM 4.5 m). Low (the
        /// penguin pass, the lake, the run at the boulder: pads under 3 m): shares of the game's lift-off look (CoreScaleLow 5.5, HaloLowM 5.2 m).</summary>
                                                                                                                                                
        public static float JetCoreFlight = 0.70f, JetHaloFlight = 0.80f, JetCoreLow = 0.50f, JetHaloLow = 0.70f;
        /// <summary>The halo's brightness (x the game's) and its colour; how far the cores hang under the mouths near the ground (m; the
        /// game's 0.6); the fire puffs and flame streaks (x the game's rates); the two thruster lights on hull and snow (x the game's);
        /// the core's flicker (share of its size; 0 with CALM SCREEN).</summary>
        public static float JetHaloGain = 0.90f, JetDropLow = 0.3f, JetFireK = 1.6f, JetLightK = 1.8f, JetFlicker = 0.16f;   // round 2: 0.65 / 0.2 / 1.3 / 1.0
        public static Color JetHaloColour = new Color(1f, 0.45f, 0.12f);
                                                                                                                                            
                                                                                              
        public static bool JetsSplit = true;
        /// <summary>The burning pod after the boulder: the core's scale at throttle 1 (the game's flight core is 4), the halo's size at
        /// throttle 0 (m) and what throttle 1 adds (m), the thruster light, the fire puffs a second at throttle 1.</summary>
        public static float IdleCore = 2.4f, IdleHaloM = 1.4f, IdleHaloPerThr = 2.0f, IdleLight = 3.2f, IdleFireRate = 34f;   // round 2: halo 0.9 + 1.6, light 2.4
        public static Color IdleHalo = new Color(1f, 0.40f, 0.10f);
        /// <summary>The pods' mouths in the ship's own frame (the game's numbers without the door kit: OzShuttleJets.Draw). +x is the pod that
        /// meets the boulder (the baked crash's POD_HIT), so it is the one that flames out.</summary>
        public static Vector3 JetDead = new Vector3(2.45f, 2.26f, -0.2f), JetLive = new Vector3(-2.45f, 2.26f, -0.2f);
                                                                                                                                         
                                                     
        public static bool Snow2 = true;
        /// <summary>A snow puff's size on the lens' side and ahead of the nose (m, at 0.28 of its life: a puff ends 2.3 x as big), on the far
        /// side and behind the tail (m); every puff of the landing is gone this long before the cut to the slow orbit (s); the plough's
        /// puffs as a share of PloughRate; the boulder's own burst: its puffs' size, life and number as shares of the first take's.</summary>
        public static float SnowNear = 0.6f, SnowFar = 1.4f, SnowClearBy = 0.12f, Plough2 = 0.6f, RockBurstSize = 0.5f, RockBurstLife = 0.42f, RockBurstCount = 0.6f;
        /// <summary>A2: the furrow the slide leaves in the level's own snow trail picture (OzL10Trails.Dent: the game's bowl with a thrown rim,
        /// one every FurrowStep m under the hull and under the two rear pads; a larger one at each slam). The trail picture has no erase:
        /// the furrow STAYS in the match's snow. Off = no mark.</summary>
        public static bool Furrow = true;
        public static float FurrowStep = 0.8f, FurrowBelly = 1.5f, FurrowPad = 0.7f, FurrowSlam = 2.4f;
        /// <summary>Round 2 play checks: snow puffs of the landing emitted / dropped by the cut rule, furrow dents stamped, frames the burning pod was drawn here.</summary>
        public static int SnowPuffs2, SnowDropped2, FurrowDents, IdleJetFrames;

        bool jetsCut, furrowOn; float idleAcc, furrowAcc, flashUntil = -99f; Vector3 furrowLast;

                                                                         
        /// <summary>Round 3's parts (the door kit, the engine mouths, no motion blur on the ship, the look file). Off = round 2's code path.</summary>
        public static bool Look3 = true;
        /// <summary>The engine mouths at the ends of the two side pods (OzShuttleLights' engine glow, x its emission picture): in flight, idling
        /// after the landing (x the baked throttle), its flicker (share), the soft halo at each mouth (m, brightness; 0 = none).</summary>
        public static float EngineFlight = 7f, EngineIdle = 3.2f, EngineFlicker = 0.25f, EngineHaloM = 1.6f, EngineHaloGain = 0.5f;
        public static Color EngineHalo = new Color(0.72f, 0.86f, 1f);
        /// <summary>The two thruster lights as a match's ship has them (OzPlayableShuttle.thrusterPower / thrusterRange; x JetLightK).</summary>
        public static float ThrusterPower = 4.5f, ThrusterRange = 11f;
        /// <summary>The stage ship and the stage penguins write no motion vectors: never blurred. BgBlur over 0: in the takes named in
        /// BgBlurShots the lens' own motion is let into the game's motion blur at this strength and clamp (the ground streams past; the
        /// game keeps the camera out of it); needs the MOTION BLUR option on.</summary>
        public static bool ShipNoMotion = true;
        public static float BgBlur = 0.35f, BgBlurClamp = 0.015f; public static string BgBlurShots = "r_open,r_cans,r_pullup";
        /// <summary>The takes whose frames count for the screen jitter check (the lens follows the ship in them).</summary>
        public static string JitterShots = "r_open,r_cans,r_pullup,slow_orbit";
        /// <summary>Round 3 play checks: the door kit on the stage ship; the look file read (times, from where); the ship's screen jitter:
        /// RMS and peak of its second difference from frame to frame in pixels of a 1080 frame, frames counted; frames with the lens' motion in the blur.</summary>
        public static string DoorKit = "not built", LookFrom = "code"; public static int LookLoads, JitterFrames, BgBlurFrames; public static float JitterPx, JitterPeakPx;
        public const string LookRes = OzL10Briefing.Cut + "l10_redo_look";
#if UNITY_EDITOR
        public const string LookLiveRel = "../../../../work/staging/v1_6/kits/l10_brief_redo/look_live.json";
#endif

        ShuttleRearDoor redoDoor; Transform exDead, exLive; Volume blurVol; VolumeProfile blurProf; MotionBlur blurMb; bool camMotionHeld, camMotion0 = true;
        bool shipObjectMotion; string blurShot; int blurShotFrames, crispTick; Vector2 jit1, jit2; int jitN; double jitSum; static DateTime lookStamp;

        static readonly string[] WarmRedo =
        {
            A + "Shuttle/shuttle_flip_whoosh", SF + "sd_structure_groan_a", SF + "sd_structure_groan_b", SF + "sd_suspension_creak_a", SF + "sd_suspension_creak_b", SF + "sd_suspension_creak_c",
            SF + "v3-tank-impact-a", SF + "v3-tank-impact-b", SF + "sd_seat_thud_a",
        };

        static float S01(float a, float b, float t) { float x = Mathf.InverseLerp(a, b, t); return x * x * (3f - 2f * x); }

        // ------------------------------------------------------------------------------------------------ build
                                                                                                                                        
        bool BuildRedoLegs(GameObject go)
        {
            stageRig = null; RedoLegs = "old stage legs";
            try
            {
                stageRig = OzPlayableShuttle.StageRig(go);
                if (stageRig && stageRig.StageLegsReady) { RedoLegs = "fold"; return true; }
                if (stageRig && stageRig.StageSuspReady) { RedoLegs = "suspension only"; Warn("the game's leg fold could not be fitted on the stage ship: the legs stroke but stay down in flight"); return true; }
                Warn("the game's leg rig could not be fitted on the stage ship: the old stage legs fold");
            }
            catch (Exception e) { Debug.LogException(e); Warn("the game's leg rig failed on the stage ship: " + e.Message); stageRig = null; }
            return false;
        }

        /// <summary>The penguins' height and the wall's top, measured on the real level; the fits go to OzL10Redo (the tables are rebuilt).</summary>
        void MeasureFits()
        {
            float pen = -1f;
            foreach (var p in pens)
            {
                if (!p.root) continue;
                foreach (var r in p.root.GetComponentsInChildren<Renderer>(true)) { float h = r.bounds.max.y - p.root.position.y; if (h > pen) pen = h; }
            }
            PenTopSeen = pen;
            float penTop = pen > 0.4f && pen < 2.2f ? pen : OzL10RedoData.PenTopAssumed;
            float passFit = (penTop - OzL10RedoData.PenTopAssumed) - (OzL10Redo.BellyLow - OzL10RedoData.BellyLowAssumed);
            // The Wall: the highest thing under the route from 0.9 s before the crest to 0.35 s after it (the ship's middle and 1.5 m each side)
            OzL10Redo.Refit(passFit, 0f);
            float need = float.NegativeInfinity, topSeen = -1f;
            for (float t = OzL10RedoData.Crest - 1.0f; t <= OzL10RedoData.Crest + 0.5f; t += 0.05f)
            {
                OzL10Redo.ShuttlePose(t, Ground, out var sp, out var sq, out _);
                Vector3 side = sq * Vector3.right; side.y = 0f; side.Normalize();
                float share = Mathf.Max(0.3f, OzL10Redo.WallShare(t));                                      // the fit is flown eased in and out: a block off the crest needs more of it
                for (int k = -2; k <= 2; k++)
                {
                    Vector3 at = sp + side * (1.4f * k); float g = Ground(at), top = ObstacleTop(at.x, at.z, g);
                    if (top < g + 1.5f) continue;                                                           // only the ground there
                    topSeen = Mathf.Max(topSeen, top - g);
                    float n = top + WallClear - OzL10Redo.BellyLow - sp.y;                                  // (+) the route must rise here, (-) it could come down
                    need = Mathf.Max(need, n > 0f ? n / share : n);
                }
            }
            WallTopSeen = topSeen;
            float wallFit = 0f;
            if (topSeen > 0f) wallFit = Mathf.Clamp(need, -2.5f, 10f);
            else Warn("the rays found nothing over the ground under the route at The Wall: the crest height is the model's (blocks assumed " + OzL10RedoData.WallTopAssumed.ToString("F1") + " m): look at the crest frames");
            OzL10Redo.Refit(passFit, wallFit);
        }

        /// <summary>The highest collider top over (x, z) that is not the stage's own (world y); g when the rays find only the ground.</summary>
        float ObstacleTop(float x, float z, float g)
        {
            float top = g;
            var hits = Physics.RaycastAll(new Vector3(x, g + 120f, z), Vector3.down, 240f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (!h.collider || h.transform.IsChildOf(transform)) continue;
                if (h.point.y > top && h.point.y < g + 40f) top = h.point.y;
            }
            return top;
        }

        void BuildBoulderRedo(MeshFilter src, MeshRenderer srcR)
        {
            boulderMesh = src.sharedMesh; boulderMats = srcR.sharedMaterials;
            // the boulder's size is set from the baked hit: its top where the right pod's underside passes, 0.35 m into it
            float nativeTall = Mathf.Max(0.05f, boulderMesh.bounds.size.y * src.transform.lossyScale.y);
            boulderScale = src.transform.lossyScale * (OzL10RedoData.BoulderTop / nativeTall);
            boulder = new GameObject("L10_StageBoulder");
            boulder.transform.SetParent(root, false);
            boulder.transform.localScale = boulderScale;
            boulder.AddComponent<MeshFilter>().sharedMesh = boulderMesh;
            boulder.AddComponent<MeshRenderer>().sharedMaterials = boulderMats;
            var at = OzL10RedoData.Boulder; float g = Ground(at);
            float bottom = boulderMesh.bounds.min.y * boulderScale.y;
            // the model's highest part is its middle: the middle stands under the pod's line
            var mid = boulderMesh.bounds.center; var rot = Quaternion.Euler(0f, 37f, 0f); Vector3 off = rot * new Vector3(mid.x * boulderScale.x, 0f, mid.z * boulderScale.z);
            boulder.transform.SetPositionAndRotation(new Vector3(at.x - off.x, g - bottom - 0.15f, at.z - off.z), rot);
            boulderTop = boulderMesh.bounds.size.y * boulderScale.y;
        }

        // ------------------------------------------------------------------------------------------------ the ship (the flight's clock)
        void TickShipRedo(bool forward, bool paused)
        {
            if (!ship) return;
            if (!fitsAtStage) { fitsAtStage = true; try { MeasureFits(); } catch (Exception e) { Debug.LogException(e); }   // once more as the stage starts (the level has settled)
                                LoadLook(true); jitN = 0; jitSum = 0.0; JitterPx = JitterPeakPx = 0f; JitterFrames = 0; blurShot = null; }
            else if ((Time.frameCount & 31) == 0) LoadLook(false);                                       // round 3: the editor's live look file, when it was saved again
            OzL10Briefing.ShuttlePose(tw, Ground, out var p, out var q, out var v);
            bool realOn = real;                                                                          // round 4: the film's ship is the game's own shuttle (OzL10BriefingStage.Real.cs): its own scripts draw it, the film only moves it
            if (!realOn) ship.SetPositionAndRotation(p, q); else if (realPoseFrame != Time.frameCount) RealPose(tw, paused);
            RockSnowTick(paused);                                                                        // round 4: the boulder's snow clumps
            Vector3 fwd = q * Vector3.forward, side = q * Vector3.right;
            float thr = OzL10Redo.Thrust(tw), fold = OzL10Redo.Fold(tw), load = OzL10Redo.Load(tw), speed = v.magnitude, feet = p.y - Ground(p);
            bool hit = tw >= OzL10RedoData.Rock, down = tw >= OzL10RedoData.Touch;

            // ---- the legs: the game's rig (fold + each foot's stroke); or the old stage legs
            if (realOn) { }                                                                              // round 4: the real unit's own fold (the rules' state) and the baked strokes (OzPlayableShuttle.FilmPose)
            else if (stageRig && stageRig.StageSuspReady)
                stageRig.StageLegs(fold, OzL10Redo.Leg(tw, 0), OzL10Redo.Leg(tw, 1), OzL10Redo.Leg(tw, 2), OzL10Redo.Leg(tw, 3));
            else if (legPivots.Count > 0)
            {
                float s = Mathf.Lerp(1f, LegFolded, fold);
                if (tw >= OzL10RedoData.Belly) s = Mathf.Lerp(1f, LegCrash, Mathf.Clamp01((tw - OzL10RedoData.Belly) / 0.08f));
                foreach (var pv in legPivots) if (pv) pv.localScale = new Vector3(1f, s, 1f);
                lampMpb ??= new MaterialPropertyBlock();
                foreach (var f in footLamps)
                {
                    if (!f.src || !f.dst) continue;
                    if (f.src.HasPropertyBlock()) { f.src.GetPropertyBlock(lampMpb); f.dst.SetPropertyBlock(lampMpb); }
                    f.dst.enabled = f.src.enabled;
                }
            }
            if (!realOn && Crossed(OzL10RedoData.LegsOut, forward) && Sounds && AudioDirector.Has("shuttle_leg_retract")) AudioDirector.Fire("shuttle_leg_retract", p, -1, OzPlayableShuttle.LegsWhineVol, OzPlayableShuttle.LegsWhinePitchUnfold * 1.15f);
            if (!realOn && Crossed(OzL10RedoData.LegsDown, forward) && Sounds && AudioDirector.Has("shuttle_leg_thud")) AudioDirector.Fire("shuttle_leg_thud", p, -1, OzPlayableShuttle.LegsClunkLockVol, OzPlayableShuttle.LegsClunkLockPitch);

            // ---- the jets: the game's own, on the baked thrust. In flight the rules' states (full / cruise); from the boulder on the
            // throttle is walked to the baked value (the engines out, then the flickering idle that dies down)
            if (jets != null)
            {
                // round 2 (A3): from the boulder on the game's jets object is out (it only keeps its lights and its ground pool dark) and the
                // pods are drawn by IdleJets; the clock stepping back before the boulder lights it again
                bool split = JetsSplit && hit;
                if (!hit && jetsCut) { jetsCut = false; jets.TakeOff(); }
                if (split && !jetsCut) { jetsCut = true; jets.Out(); }
                Sim.ZShuttleState st = split ? Sim.ZShuttleState.Landed : !hit ? (thr > 0.9f ? Sim.ZShuttleState.Climb : Sim.ZShuttleState.Cruise) : (jets.Throttle < thr ? Sim.ZShuttleState.Climb : Sim.ZShuttleState.Landed);
                var was = JetLookSet();                                                                    // round 2 (A1): the film's flame, for this Step only
                try { jets.Step(paused ? 0f : Time.deltaTime, st, hit ? 0f : 1f, !hit, feet, v); }
                finally { JetLookBack(was); }
                if (split) IdleJets(paused, v, thr);
                if (Look3) { EngineGlow(hit, thr); if (ShipNoMotion && (crispTick++ & 31) == 0) CrispStage(); BlurTick(); JitterTick(p, forward); }   // round 3
                if (shipLights)
                {   // the engine glow's flight pulse (the game's: period 0.35 s, gain x 2.2 in the air), with the thrust after the boulder
                    float upk = hit ? Mathf.Clamp01(thr * 1.4f) : 1f;
                    shipLights.enginePeriod = Mathf.Lerp(engPeriod0, 0.35f, upk); shipLights.engineGain = Vector2.Lerp(engGain0, engGain0 * 2.2f, upk);
                }
                bool wisp = tw >= OzL10RedoData.Stop;
                if (shipExhaust && shipExhaust.enabled != wisp) shipExhaust.enabled = wisp;
            }

            if (realOn && Look3) { if (ShipNoMotion) CrispStage(); BlurTick(); JitterTick(p, forward); }   // round 4: round 3's blur rule and checks for the real unit (its jets, glow and lights are its own)

            // ---- damage smoke from the right engine with its cough: thin in flight, thick after the boulder, slow at rest
            if (!paused && forward && tw >= nextPuff)
            {
                bool thin = Snow2 && hit;                                                                  // round 2 (A2): a thin trail, then a wisp (the first take's 2.6 m puffs, 6 m at their end, stood between the lens and the hull)
                nextPuff = tw + (!hit ? 0.33f : down && speed < 1f ? 0.55f : thin ? 0.22f : 0.16f);
                Vector3 at = Look3 && exDead ? exDead.position : mkExhaust ? mkExhaust.position : p - fwd * OzL10Camera.ShipHalf * 0.8f + side * 1.6f;   // round 3: the engine of the pod that will meet the boulder
                if (thin) Puff(at, -v * 0.15f + Vector3.up * 2.2f, speed < 1f ? 0.7f : 1.0f, speed < 1f ? 1.5f : 1.0f, 0.5f, new Color(0.16f, 0.16f, 0.18f));
                else Puff(at, -v * 0.15f + Vector3.up * (!hit ? 1.2f : 2.0f), !hit ? 1.6f : 2.6f, !hit ? 1.6f : 2.8f, !hit ? 0.5f : 0.6f, new Color(0.16f, 0.16f, 0.18f));
                if (!hit) World("l10_engine_cough", A + "Shuttle/shuttle_spool_up", GainCough * UnityEngine.Random.Range(0.8f, 1f), UnityEngine.Random.Range(0.75f, 0.86f), 0.25f);
            }

            // ---- the flight's events
            if (Crossed(OzL10RedoData.Gust1, forward))
            {
                World("l10_gust1_whoosh", A + "Shuttle/shuttle_flip_whoosh", GainWhoosh * 0.5f, 0.8f);
                World("l10_gust1_strain", A + "Shuttle/shuttle_spool_up", GainCough * 1.3f, 1.15f, 0.6f);
            }
            if (Crossed(OzL10RedoData.Gust2, forward))
            {
                World("l10_lurch_whoosh", SF + "SoundV3/s3_toss_whoosh_b", GainWhoosh * 0.7f, 0.6f);
                World("l10_lurch_groan", SF + "sd_structure_groan_a", GainClank * 0.7f, 1f);
            }
            if (Crossed(OzL10RedoData.Yank, forward))
            {
                World("l10_yank_roar", A + "Shuttle/shuttle_spool_up", GainLoop * 1.4f, 1f, 1.2f);
                World("l10_yank_groan", SF + "sd_structure_groan_b", GainClank * 0.6f, 1.1f);
            }
            if (Crossed(OzL10RedoData.Can3, forward)) ThrowCans(p, q, v, 2, "yank", 3);
            if (Crossed(OzL10RedoData.Crest, forward))
            {
                World("l10_wall_scrape", A + "Shuttle/shuttle_skid_scrape", GainSkid, 1.1f, 0.5f); World("l10_wall_whoosh", SF + "demo-flyby-whoosh", GainWhoosh, 1f);
                SnowBurst(p + Vector3.down * (WallClear - OzL10Redo.BellyLow + 0.3f), 14, 4f, 1.9f);
            }
            if (Crossed(OzL10RedoData.Pass - 0.30f, forward)) World("l10_flyover_roar", SF + "demo-flyby-whoosh", GainWhoosh * 1.3f, 0.9f);
            // the downwash: snow blown off the ground under the two jets while it is low (over the penguins, off the lake)
            if (!realOn && !paused && forward && !hit && tw > OzL10RedoData.Crest && feet < WashBelow && tw >= washNext)   // round 4: the real unit's own downwash (OzShuttleDownwash) blows the snow
            {
                washNext = tw + 0.045f; float k = 1f - feet / WashBelow;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 g = p + side * (2.45f * s) - fwd * 0.2f; g.y = Ground(g) + 0.2f;
                    Vector3 o = (side * s + UnityEngine.Random.insideUnitSphere * 0.5f); o.y = 0f;
                    Puff(g, o.normalized * (3f + 3f * k) + Vector3.up * (0.8f + 1.4f * k) + new Vector3(v.x, 0f, v.z) * 0.12f, (1.3f + 1.5f * k) * thr, 1.5f, 0.2f + 0.4f * k, OzWinter.DustSnow);
                }
            }
            if (tw > OzL10RedoData.Pass - 0.6f && tw < OzL10RedoData.Pass + 0.6f)
            {   // the check's number: the lowest root height over the colony's ground seen at the pass
                float h = p.y - Ground(OzL10Briefing.Colony); if (h < passMin) { passMin = h; PassRootSeen = h; PassClearSeen = h + OzL10Redo.BellyLow - (PenTopSeen > 0.4f ? PenTopSeen : OzL10RedoData.PenTopAssumed); }
            }

            // ---- the boulder, the landing
            if (!hit) { furrowOn = false; furrowAcc = 0f; }                                               // (the clock before the boulder: the round 2 parts start over)
            if (Crossed(OzL10RedoData.Rock, forward))
            {
                if (Snow2) { burstSizeK = RockBurstSize; burstLifeK = RockBurstLife; burstCountK = RockBurstCount; }   // round 2 (A2): the boulder's cloud hung 2.6 s and grew over the whole frame
                try { Smash(p, q, v); } finally { burstSizeK = burstLifeK = burstCountK = 1f; }
                if (JetsSplit && !realOn) JetFlameOut(v);                                                 // round 2 (A3): the pod that met the stone
                try { RockExtras(p, q, v); } catch (Exception e) { Debug.LogException(e); }                                                                                    
            }
            if (Crossed(OzL10RedoData.Touch, forward))
            {
                World("l10_leg_hit", SF + "v3-tank-impact-a", GainCrash * 0.7f, 1.1f);
                Vector3 pad = p + q * new Vector3(2.2f, 0f, 1.0f); pad.y = Ground(pad) + 0.2f;
                if (Snow2) { for (int i = 0; i < 5; i++) { Vector3 o = UnityEngine.Random.insideUnitSphere; o.y = 0f; Snow(pad + o * 0.3f, o.normalized * UnityEngine.Random.Range(2f, 4f) + Vector3.up * UnityEngine.Random.Range(0.6f, 1.2f), SnowNear * 0.75f, 0.5f, 0.5f); } }
                else SnowBurst(pad, 12, 4f, 1.8f);
                if (Furrow && !SnowMarks && OzL10Trails.Live) { OzL10Trails.I.Dent(pad, FurrowPad * 1.3f); FurrowDents++; }                                                                                                      
                if (realOn) real.FilmTouchdown(1f);                                                       // round 4: the game's own touchdown: the jets cut, the downwash's burst and pressed ring
            }
            if (Crossed(OzL10RedoData.LegGives, forward))
            {
                World("l10_leg_gives", SF + "sd_structure_groan_a", GainClank, 1.25f, 0.7f);
                World("l10_leg_crunch", CutSfx + "l10_smash_metal", GainSmash * 0.6f, 1.2f);
            }
            if (Crossed(OzL10RedoData.Belly, forward))
            {   // the slam: the hull's own crash sounds, snow as big as its speed, cans out of the hold
                World("l10_crash_impact", CutSfx + "l10_crash_impact", GainCrash, 1f);
                World("l10_crash_skid", CutSfx + "l10_crash_skid", GainSkid * 1.2f, 1f);
                float k = Mathf.Clamp(speed / 12f, 0.5f, 1.6f); Vector3 g = p; g.y = Ground(p) + 0.2f;
                if (Snow2) SlamSnow(p, v, k, 12, 7, 7, 3);                                                  // round 2 (A2): the first take's 60 puffs of 4 m (10 m at their end) were the white frame
                else { SnowBurst(g, Mathf.RoundToInt(16 * SnowK * k), 8.5f * k, 4.2f * k); SnowBurst(g + Vector3.up * 0.8f, 20, 3f, 3.6f); }
                if (Furrow && !SnowMarks && OzL10Trails.Live) { OzL10Trails.I.Dent(p, FurrowSlam); FurrowDents++; }
                ThrowCans(p, q, v, 7, "touchdown", 2);
            }
            if (Crossed(OzL10RedoData.Touch2, forward))
            {
                World("l10_second_slam", SF + "v3-tank-impact-b", GainCrash * 0.8f, 0.9f);
                World("l10_second_thud", SF + "sd_seat_thud_a", GainCrash * 0.6f, 0.8f);
                Vector3 g = p; g.y = Ground(p) + 0.2f;
                if (Snow2) SlamSnow(p, v, Mathf.Clamp(speed / 12f, 0.5f, 1.3f) * 0.8f, 8, 4, 5, 3); else SnowBurst(g, 18, 5f, 2.6f);
                if (Furrow && !SnowMarks && OzL10Trails.Live) { OzL10Trails.I.Dent(p, FurrowSlam * 0.8f); FurrowDents++; }
            }
            // the plough: a snow wave off the leading edge and both sides while it slides, as big as its speed x its weight on the snow
            if (!paused && forward && down && load > 0.05f && speed > 0.6f)
            {
                ploughAcc += Mathf.Clamp(tw - prevTw, 0f, 0.1f) * PloughRate * (Snow2 ? Plough2 : 1f) * speed * Mathf.Min(load, 3f);
                Vector3 dir = new Vector3(v.x, 0f, v.z).normalized, across = Vector3.Cross(Vector3.up, dir); float k = Mathf.Clamp01(speed / 14f);
                while (ploughAcc >= 1f)
                {
                    ploughAcc -= 1f;
                    if (Snow2) { PloughSnow(p, dir, across, speed, k); continue; }                         // round 2 (A2)
                    float sx = UnityEngine.Random.Range(-1f, 1f);
                    Vector3 at = p + dir * (OzL10Camera.ShipHalf * 0.55f) + across * (sx * 2.6f); at.y = Ground(at) + 0.25f;
                    Puff(at, dir * (speed * 0.55f) + across * (sx * (2f + 4f * k)) + Vector3.up * (1.4f + 3.2f * k), (1.4f + 2.2f * k) * 1.5f, 1.3f + 0.6f * k, 0.25f + 0.45f * k, OzWinter.DustSnow);
                }
            }
            // round 2 (A2): the furrow: the game's own snow dents under the hull and the two rear pads while it slides on the snow
            SlideStrips(forward, paused, down, load);                                                    // round 4: the pads' trenches in the level's own trail picture
            if (Furrow && !SnowMarks && !paused && forward && down && OzL10Trails.Live)
            {
                if (!furrowOn) { furrowOn = true; furrowLast = p; furrowAcc = FurrowStep; }
                Vector3 moved = p - furrowLast; moved.y = 0f; furrowLast = p;
                if (load > 0.05f)
                {
                    furrowAcc += moved.magnitude;
                    if (furrowAcc >= FurrowStep)
                    {
                        furrowAcc = 0f; var trail = OzL10Trails.I;
                        if (tw >= OzL10RedoData.Belly) { trail.Dent(p + fwd * 0.3f, FurrowBelly); FurrowDents++; }
                        trail.Dent(p + q * new Vector3(1.9f, 0f, -2.8f), FurrowPad); trail.Dent(p + q * new Vector3(-1.8f, 0f, -2.8f), FurrowPad); FurrowDents += 2;
                    }
                }
            }
            if (Crossed(OzL10RedoData.Stop, forward))
            {
                World("l10_stop_hiss", SF + "L16/sd_fire_dying_hiss", GainHiss * 0.45f, 1f);
                Vector3 top = mkTop ? mkTop.position : p + Vector3.up * 2.5f;
                if (Snow2) for (int i = 0; i < 3; i++) Puff(top + UnityEngine.Random.insideUnitSphere * 0.6f, Vector3.up * 1.8f, 0.9f, 1.4f, 0.35f, new Color(0.92f, 0.93f, 0.95f));   // round 2: a wisp over the roof, not a cloud round the hull
                else for (int i = 0; i < 5; i++) Puff(top + UnityEngine.Random.insideUnitSphere * 0.8f, Vector3.up * 1.6f, 1.6f, 2.4f, 0.45f, new Color(0.92f, 0.93f, 0.95f));
            }
            // it rocks to rest on its legs: three creaks, softer each time
            if (Crossed(OzL10RedoData.Stop + 0.30f, forward)) World("l10_settle_creak_a", SF + "sd_suspension_creak_a", GainClank * 0.7f, 0.9f);
            if (Crossed(OzL10RedoData.Stop + 0.95f, forward)) World("l10_settle_creak_b", SF + "sd_suspension_creak_b", GainClank * 0.5f, 0.95f);
            if (Crossed(OzL10RedoData.Stop + 1.70f, forward)) World("l10_settle_creak_c", SF + "sd_suspension_creak_c", GainClank * 0.35f, 1f);
            // the engines' dying coughs (the baked thrust flares on the same seconds)
            for (int i = 0; i < 3; i++)
            {
                float at = OzL10RedoData.Stop + (i == 0 ? 0.55f : i == 1 ? 1.9f : 4.2f);
                if (!Crossed(at + 0.08f, forward)) continue;
                World("l10_idle_cough_" + i, A + "Shuttle/shuttle_spool_up", GainCough * (1.1f - 0.25f * i), 0.7f - 0.04f * i, 0.3f);
                if (JetsSplit && !realOn)
                {   // round 2 (A3): the cough comes out of the pod that still burns: a small dark puff and a few sparks (the baked throttle flares now)
                    Vector3 mouth = ship.TransformPoint(MouthLocal(false)) - ship.up * 0.4f;
                    Puff(mouth, Vector3.up * 1.4f - fwd * 0.6f, 0.8f, 1.3f, 0.55f, new Color(0.14f, 0.14f, 0.16f));
                    Sparks(mouth, -ship.up * 4f, 6, 4f);
                    continue;
                }
                Vector3 ex = mkExhaust ? mkExhaust.position : p - fwd * OzL10Camera.ShipHalf * 0.8f + side * 1.6f;
                Puff(ex, Vector3.up * 1.6f - fwd * 0.8f, 2.0f, 2.2f, 0.55f, new Color(0.14f, 0.14f, 0.16f));
            }
            if (Crossed(OzL10Briefing.RampOpen, forward))
            {                                                                     
                World("l10_ramp_open", A + "Shuttle/shuttle_door_open", GainClank, 1f);
                World("l10_ramp_clang", SF + "sd_door_heavy_close_a", GainClank, 0.95f, 0.6f);
                Vector3 rear = p - fwd * OzL10Camera.ShipHalf + Vector3.up * 1.2f;
                for (int i = 0; i < 6; i++) Puff(rear + UnityEngine.Random.insideUnitSphere * 0.6f, -fwd * 1.5f + Vector3.up * 1.2f, 1.5f, 2f, 0.5f, new Color(0.92f, 0.93f, 0.95f));
            }
        }

        // ------------------------------------------------------------------------------------------------ round 2: the jets' look, the pods after the boulder
        struct JetWas { public bool set; public float core, coreLow, halo, haloLow, haloLowGain, haloLowDrop, dropLow, fire, flame, light; public Color haloC; }

        /// <summary>A1: the film's flame for the stage ship's own Step: shares of the game's numbers (which JetLookBack puts back right after).</summary>
        JetWas JetLookSet()
        {
            var w = new JetWas();
            if (!JetLook) return w;
            w.set = true; w.core = OzShuttleJets.CoreScale; w.coreLow = OzShuttleJets.CoreScaleLow; w.halo = OzShuttleJets.HaloM; w.haloLow = OzShuttleJets.HaloLowM;
            w.haloLowGain = OzShuttleJets.HaloLowGain; w.haloLowDrop = OzShuttleJets.HaloLowDrop; w.dropLow = OzShuttleJets.CoreDropLowM;
            w.fire = OzShuttleJets.FireRate; w.flame = OzShuttleJets.FlameRate; w.light = OzShuttleJets.LightIntensity; w.haloC = OzShuttleJets.Halo;
            float fl = OzMotion.Reduced ? 1f : 1f + JetFlicker * (0.6f * Mathf.Sin(tw * 58.4f) + 0.4f * Mathf.Sin(tw * 94.9f + 1.3f));   // a flame, not a lamp (9 and 15 Hz)
            OzShuttleJets.CoreScale = w.core * JetCoreFlight * fl; OzShuttleJets.CoreScaleLow = w.coreLow * JetCoreLow * fl;
            OzShuttleJets.HaloM = w.halo * JetHaloFlight; OzShuttleJets.HaloLowM = w.haloLow * JetHaloLow;
            OzShuttleJets.HaloLowGain = 1f; OzShuttleJets.HaloLowDrop = 0.5f; OzShuttleJets.CoreDropLowM = JetDropLow;
            OzShuttleJets.FireRate = w.fire * JetFireK; OzShuttleJets.FlameRate = w.flame * JetFireK; OzShuttleJets.LightIntensity = (Look3 ? ThrusterPower : w.light) * JetLightK;
            OzShuttleJets.Halo = new Color(JetHaloColour.r * JetHaloGain, JetHaloColour.g * JetHaloGain, JetHaloColour.b * JetHaloGain, 1f);
            return w;
        }

        static void JetLookBack(JetWas w)
        {
            if (!w.set) return;
            OzShuttleJets.CoreScale = w.core; OzShuttleJets.CoreScaleLow = w.coreLow; OzShuttleJets.HaloM = w.halo; OzShuttleJets.HaloLowM = w.haloLow;
            OzShuttleJets.HaloLowGain = w.haloLowGain; OzShuttleJets.HaloLowDrop = w.haloLowDrop; OzShuttleJets.CoreDropLowM = w.dropLow;
            OzShuttleJets.FireRate = w.fire; OzShuttleJets.FlameRate = w.flame; OzShuttleJets.LightIntensity = w.light; OzShuttleJets.Halo = w.haloC;
        }

        /// <summary>A few flame streaks thrown from a point (the game's m12_flame channel): the sparks of a pod that coughs.</summary>
        static void Sparks(Vector3 at, Vector3 along, int n, float spread)
        {
            var fx = OpenZFxPlayer.I; if (!fx || !fx.isActiveAndEnabled) return;
            for (int i = 0; i < n; i++)
                fx.EmitChannel("m12_flame", at + UnityEngine.Random.insideUnitSphere * 0.25f, along * UnityEngine.Random.Range(0.6f, 1.4f) + UnityEngine.Random.insideUnitSphere * spread,
                    UnityEngine.Random.Range(0.18f, 0.36f), UnityEngine.Random.Range(0.2f, 0.34f), OzShuttleJets.Fire, 1f);
        }

        /// <summary>A3, at the boulder: the pod that met the stone flames out: a last flash, sparks, dark smoke, a choked cough.</summary>
        void JetFlameOut(Vector3 v)
        {
            Vector3 up = ship.up, mouth = ship.TransformPoint(MouthLocal(true)) - up * 0.3f;
            flashUntil = tw + 0.09f;
            World("l10_jet_flameout", A + "Shuttle/shuttle_spool_up", GainCough * 1.5f, 0.55f, 0.3f);
            Sparks(mouth, -up * 5.5f + v * 0.5f, 16, 6f);
            for (int i = 0; i < 3; i++) Puff(mouth + UnityEngine.Random.insideUnitSphere * 0.4f, v * 0.25f + Vector3.up * UnityEngine.Random.Range(1.5f, 2.6f), 0.9f, 0.9f, 0.6f, new Color(0.14f, 0.14f, 0.16f));
        }

        /// <summary>A3, from the boulder on: the two pods drawn here from the game's own effects (OpenZFxPlayer: the flame core, the halo, the
        /// fire puffs; the ship's own thruster light). The pod that met the boulder is dark. The other burns on the baked throttle: it
        /// sputters and chokes twice through the landing, then idles small and orange, flickers, and coughs three times while it dies down.</summary>
        void IdleJets(bool paused, Vector3 v, float thr)
        {
            Vector3 up = ship.up, mLive = ship.TransformPoint(MouthLocal(false)), mDead = ship.TransformPoint(MouthLocal(true));
            float fl = OzMotion.Reduced ? 1f : 0.82f + 0.18f * Mathf.Sin(tw * 71f) * Mathf.Sin(tw * 23f + 0.7f), T = Mathf.Clamp01(thr) * fl;
            var lamp = jetLights != null && jetLights.Length > 1 ? jetLights[LiveLamp()] : null;           // (the game's Step has just put both lights out)
            if (lamp) { lamp.enabled = T > 0.02f; lamp.intensity = IdleLight * (0.3f + T) * fl; lamp.transform.position = mLive - up * 0.8f; }
            var fx = OpenZFxPlayer.I;
            if (paused || !fx || !fx.isActiveAndEnabled) return;
            if (T > 0.02f)
            {
                fx.DrawExhaust(mLive, up, IdleCore * T, tw);
                fx.DrawExhaust(mLive - up * 0.3f, up, IdleCore * 0.7f * T, tw + 0.37f);
                fx.DrawHalo(mLive - up * 0.3f, IdleHaloM + IdleHaloPerThr * T, IdleHalo, 0.55f + 0.9f * T);
                idleAcc += Mathf.Clamp(tw - prevTw, 0f, 0.1f) * IdleFireRate * T;
                while (idleAcc >= 1f)
                {
                    idleAcc -= 1f;
                    fx.EmitChannel("m12_fire", mLive - up * 0.15f, -up * (3f + 5f * T) + v * 0.6f + UnityEngine.Random.insideUnitSphere * 0.5f, UnityEngine.Random.Range(0.16f, 0.24f),
                        UnityEngine.Random.Range(0.3f, 0.45f) * (0.7f + 0.6f * T), OzShuttleJets.Fire, 0.9f);
                }
                IdleJetFrames++;
            }
            if (tw < flashUntil) fx.DrawHalo(mDead - up * 0.4f, 2.4f, OzShuttleJets.Halo, 1.6f);           // the hit pod's last flash (3 frames)
        }

        // ------------------------------------------------------------------------------------------------ round 3: the door kit, the engine mouths, blur, checks
        const System.Reflection.BindingFlags NP3 = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

                                                                                                                                              
                                                                                                                                           
                                                                                                                                           
                                                                                                            
        ShuttleRearDoor BuildRedoDoor(GameObject go)
        {
            redoDoor = null; exDead = exLive = null; DoorKit = "off";
            if (!Look3) return null;
            UnitView uv = null; ShuttleRearDoor d = null;
            try
            {
                uv = go.GetComponent<UnitView>(); bool own = !uv; if (own) uv = go.AddComponent<UnitView>();
                d = go.GetComponent<ShuttleRearDoor>(); if (!d) d = go.AddComponent<ShuttleRearDoor>();
                var build = typeof(ShuttleRearDoor).GetMethod("Build", NP3);
                bool ok = build != null && (bool)build.Invoke(d, new object[] { uv });
                if (own && uv) Destroy(uv);
                if (!ok) { DoorKit = "NOT fitted (" + ShuttleRearDoor.KitLog + ")"; Warn("the rear door kit could not be fitted on the stage ship (" + ShuttleRearDoor.KitLog + "): no nozzles, the jets burn out of the old points"); Destroy(d); d = null; }
                else DoorKit = "fitted (" + ShuttleRearDoor.KitLog + ")";
            }
            catch (Exception e) { Debug.LogException(e); DoorKit = "failed: " + e.Message; if (d) Destroy(d); d = null; }
            redoDoor = d;
            // the two engine mouths: the one on the side of the pod that meets the boulder (+x) and the other
            Transform a = L16AnimalKit.Find(ship, "MK_Exhaust_L"), b = L16AnimalKit.Find(ship, "MK_Exhaust_R");
            if (a && b) { bool aDead = ship.InverseTransformPoint(a.position).x > ship.InverseTransformPoint(b.position).x; exDead = aDead ? a : b; exLive = aDead ? b : a; }
            if (jetLights != null) foreach (var l in jetLights) if (l) l.range = ThrusterRange;
            return d;
        }

        /// <summary>A pod's mouth in the ship's own frame: the kit's nozzle markers when the door kit is on, else round 2's points. dead =
        /// the pod that meets the boulder (the larger x).</summary>
        Vector3 MouthLocal(bool dead)
        {
            if (!redoDoor) return dead ? JetDead : JetLive;
            Vector3 a = redoDoor.NozzleL, b = redoDoor.NozzleR;
            return (a.x > b.x) == dead ? a : b;
        }
        /// <summary>The thruster light (0 = the kit's left nozzle, 1 = its right) of the pod that still burns after the boulder.</summary>
        int LiveLamp() => redoDoor ? (redoDoor.NozzleL.x < redoDoor.NozzleR.x ? 0 : 1) : 1;

        /// <summary>The engine mouths at the ends of the side pods: full power (the stage ship has no crew), a strong flickering glow in
        /// flight, an idle glow on the baked throttle after the boulder; a soft halo at each mouth (after the boulder only at the pod that
        /// still burns). The game clock stands still in a briefing, so the flicker is written here.</summary>
        void EngineGlow(bool hit, float thr)
        {
            float lvl = hit ? Mathf.Clamp01(thr * 1.6f) : 1f;
            float fl = OzMotion.Reduced ? 1f : 1f + EngineFlicker * (0.6f * Mathf.Sin(tw * 31.7f) + 0.4f * Mathf.Sin(tw * 52.3f + 0.9f));
            float g = Mathf.Lerp(EngineIdle, EngineFlight, lvl) * fl;
            if (shipLights) { shipLights.Power = 1f; shipLights.engineGain = new Vector2(g, g); }
            var fx = OpenZFxPlayer.I;
            if (EngineHaloGain <= 0f || !fx || !fx.isActiveAndEnabled) return;
            float size = EngineHaloM * (0.6f + 0.4f * lvl), k = EngineHaloGain * (0.5f + 0.5f * lvl) * fl;
            if (exLive) fx.DrawHalo(exLive.position, size, EngineHalo, k);
            if (exDead && !hit) fx.DrawHalo(exDead.position, size, EngineHalo, k);
        }

                                                                                                                                                   
        void CrispStage()
        {
            // phase 2 (seen in the takes and the pictures): a renderer with no motion vectors gets the CAMERA's (as a thing standing in the world),
            // so with the lens' motion in the blur the ship was softened by the lens' own speed. In those takes the ship writes its own
            // object motion instead: it hardly moves against the lens that follows it, so it is sharp and the ground streams.
            // round 4: a real unit keeps the game's own rule (camera motion only: UnitLookMotionGate.KeepUnitCrisp) outside the takes with the lens' motion in the blur
            var want = shipObjectMotion ? MotionVectorGenerationMode.Object : real ? MotionVectorGenerationMode.Camera : MotionVectorGenerationMode.ForceNoMotion;
            if (ship) foreach (var r in ship.GetComponentsInChildren<Renderer>(true)) if (r.motionVectorGenerationMode != want) r.motionVectorGenerationMode = want;
            foreach (var pn in pens) if (pn.root) foreach (var r in pn.root.GetComponentsInChildren<Renderer>(true)) if (r.motionVectorGenerationMode != MotionVectorGenerationMode.ForceNoMotion) r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

                                                                                                                                              
                                                                                                                                           
                                                          
        void BlurTick()
        {
            string now = OzL10Camera.Now;
            if (now != blurShot) { blurShot = now; blurShotFrames = 0; } else blurShotFrames++;
            bool listed = BgBlur > 0f && now != null && UnitLookMotionGate.MotionBlurOn && ("," + BgBlurShots + ",").Contains("," + now + ",");
            if (listed != shipObjectMotion) { shipObjectMotion = listed; if (ShipNoMotion) CrispStage(); }   // from the take's first frame, two frames before the blur comes in
            bool on = BgBlur > 0f && now != null && UnitLookMotionGate.MotionBlurOn && blurShotFrames >= 2 && ("," + BgBlurShots + ",").Contains("," + now + ",");
            if (on && !blurVol)
            {
                try
                {
                    var vgo = new GameObject("L10_RedoBlur"); vgo.transform.SetParent(root, false);
                    var cam = Camera.main; var cd = cam ? cam.GetUniversalAdditionalCameraData() : null;
                    if (cd != null) { int mask = cd.volumeLayerMask.value; for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) { vgo.layer = i; break; } }
                    blurVol = vgo.AddComponent<Volume>(); blurVol.isGlobal = true; blurVol.priority = 60f; blurVol.weight = 0f;
                    blurProf = ScriptableObject.CreateInstance<VolumeProfile>(); blurProf.hideFlags = HideFlags.DontSave; blurVol.profile = blurProf;
                    blurMb = blurProf.Add<MotionBlur>(true); blurMb.quality.Override(MotionBlurQuality.High);
                }
                catch (Exception e) { Debug.LogException(e); Warn("the film's blur volume could not be made: no ground blur"); BgBlur = 0f; on = false; }
            }
            if (blurVol && blurMb != null) { blurVol.weight = on ? 1f : 0f; if (on) { blurMb.intensity.Override(Mathf.Clamp01(BgBlur)); blurMb.clamp.Override(Mathf.Clamp(BgBlurClamp, 0.002f, 0.2f)); BgBlurFrames++; } }
            if (on != camMotionHeld)
            {
                if (on) { camMotion0 = OpenZFxShake.KeepCameraOutOfMotion; OpenZFxShake.KeepCameraOutOfMotion = false; } else OpenZFxShake.KeepCameraOutOfMotion = camMotion0;
                camMotionHeld = on;
            }
        }

        /// <summary>Scrap: the game's camera rule back, the blur volume gone.</summary>
        void RedoLookRelease()
        {
            if (camMotionHeld) { OpenZFxShake.KeepCameraOutOfMotion = camMotion0; camMotionHeld = false; }
            if (blurProf) Destroy(blurProf);
            blurVol = null; blurProf = null; blurMb = null; redoDoor = null; exDead = exLive = null; blurShot = null;
        }

        /// <summary>Play check: how steadily the ship stands in the frame: the second difference of its place on the screen from frame to
        /// frame (pixels of a 1080 frame). A designed gust gives a few pixels; a ship that jumps against its camera gives tens.</summary>
        void JitterTick(Vector3 p, bool forward)
        {
            var cam = Camera.main; if (!cam) return;
            Vector3 vp = cam.WorldToViewportPoint(p + ship.up * 2.5f); var px = new Vector2(vp.x * 1920f, vp.y * 1080f);
            // phase 2 (take 1 gave 164 px: the ground cameras' passes and the cuts were counted): only the takes where the lens follows the ship, the ship inside the frame
            if (!forward || blurShotFrames < 3 || vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f || !("," + JitterShots + ",").Contains("," + OzL10Camera.Now + ",")) { jitN = 0; }
            if (jitN >= 2)
            {
                float d2 = (px - 2f * jit1 + jit2).magnitude;
                jitSum += d2 * d2; JitterFrames++; JitterPx = Mathf.Sqrt((float)(jitSum / JitterFrames)); if (d2 > JitterPeakPx) JitterPeakPx = d2;
            }
            jit2 = jit1; jit1 = px; jitN++;
        }

        // ------------------------------------------------------------------------------------------------ round 3: the look file
                                                                                                                                        
                                                                                                                                
                                                                                                                                             
        [Serializable]
        sealed class LookDoc
        {
            public int JetLook = 1, JetsSplit = 1, Snow2 = 1, Furrow = 1, Look3 = 1, ShipNoMotion = 1;
            public float JetCoreFlight = 0.70f, JetHaloFlight = 0.80f, JetCoreLow = 0.50f, JetHaloLow = 0.70f, JetHaloGain = 0.90f, JetDropLow = 0.3f, JetFireK = 1.6f, JetLightK = 1.8f, JetFlicker = 0.16f;
            public float JetHaloR = 1f, JetHaloG = 0.45f, JetHaloB = 0.12f;
            public float IdleCore = 2.4f, IdleHaloM = 1.4f, IdleHaloPerThr = 2.0f, IdleLight = 3.2f, IdleFireRate = 34f, IdleHaloR = 1f, IdleHaloG = 0.40f, IdleHaloB = 0.10f;
            public float EngineFlight = 7f, EngineIdle = 3.2f, EngineFlicker = 0.25f, EngineHaloM = 1.6f, EngineHaloGain = 0.5f, EngineHaloR = 0.72f, EngineHaloG = 0.86f, EngineHaloB = 1f;
            public float ThrusterPower = 4.5f, ThrusterRange = 11f;
            public float BgBlur = 0.35f, BgBlurClamp = 0.015f; public string BgBlurShots = "r_open,r_cans,r_pullup";
            public float SnowNear = 0.6f, SnowFar = 1.4f, SnowClearBy = 0.12f, Plough2 = 0.6f, RockBurstSize = 0.5f, RockBurstLife = 0.42f, RockBurstCount = 0.6f;
            public float FurrowStep = 0.8f, FurrowBelly = 1.5f, FurrowPad = 0.7f, FurrowSlam = 2.4f;
            public float WashBelow = 7f, PloughRate = 2.2f, IdleGain = 0.7f;

            public void Apply()
            {
                OzL10BriefingStage.JetLook = JetLook != 0; OzL10BriefingStage.JetsSplit = JetsSplit != 0; OzL10BriefingStage.Snow2 = Snow2 != 0; OzL10BriefingStage.Furrow = Furrow != 0;
                OzL10BriefingStage.Look3 = Look3 != 0; OzL10BriefingStage.ShipNoMotion = ShipNoMotion != 0;
                OzL10BriefingStage.JetCoreFlight = JetCoreFlight; OzL10BriefingStage.JetHaloFlight = JetHaloFlight; OzL10BriefingStage.JetCoreLow = JetCoreLow; OzL10BriefingStage.JetHaloLow = JetHaloLow;
                OzL10BriefingStage.JetHaloGain = JetHaloGain; OzL10BriefingStage.JetDropLow = JetDropLow; OzL10BriefingStage.JetFireK = JetFireK; OzL10BriefingStage.JetLightK = JetLightK; OzL10BriefingStage.JetFlicker = JetFlicker;
                OzL10BriefingStage.JetHaloColour = new Color(JetHaloR, JetHaloG, JetHaloB);
                OzL10BriefingStage.IdleCore = IdleCore; OzL10BriefingStage.IdleHaloM = IdleHaloM; OzL10BriefingStage.IdleHaloPerThr = IdleHaloPerThr; OzL10BriefingStage.IdleLight = IdleLight; OzL10BriefingStage.IdleFireRate = IdleFireRate;
                OzL10BriefingStage.IdleHalo = new Color(IdleHaloR, IdleHaloG, IdleHaloB);
                OzL10BriefingStage.EngineFlight = EngineFlight; OzL10BriefingStage.EngineIdle = EngineIdle; OzL10BriefingStage.EngineFlicker = EngineFlicker; OzL10BriefingStage.EngineHaloM = EngineHaloM; OzL10BriefingStage.EngineHaloGain = EngineHaloGain;
                OzL10BriefingStage.EngineHalo = new Color(EngineHaloR, EngineHaloG, EngineHaloB);
                OzL10BriefingStage.ThrusterPower = ThrusterPower; OzL10BriefingStage.ThrusterRange = ThrusterRange;
                OzL10BriefingStage.BgBlur = BgBlur; OzL10BriefingStage.BgBlurClamp = BgBlurClamp; OzL10BriefingStage.BgBlurShots = BgBlurShots ?? "";
                OzL10BriefingStage.SnowNear = SnowNear; OzL10BriefingStage.SnowFar = SnowFar; OzL10BriefingStage.SnowClearBy = SnowClearBy; OzL10BriefingStage.Plough2 = Plough2;
                OzL10BriefingStage.RockBurstSize = RockBurstSize; OzL10BriefingStage.RockBurstLife = RockBurstLife; OzL10BriefingStage.RockBurstCount = RockBurstCount;
                OzL10BriefingStage.FurrowStep = FurrowStep; OzL10BriefingStage.FurrowBelly = FurrowBelly; OzL10BriefingStage.FurrowPad = FurrowPad; OzL10BriefingStage.FurrowSlam = FurrowSlam;
                OzL10BriefingStage.WashBelow = WashBelow; OzL10BriefingStage.PloughRate = PloughRate; OzL10BriefingStage.IdleGain = IdleGain;
            }
        }

        void LoadLook(bool force)
        {
            string text = null, from = null;
#if UNITY_EDITOR
            try
            {
                string f = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, LookLiveRel));
                if (System.IO.File.Exists(f))
                {
                    var st = System.IO.File.GetLastWriteTimeUtc(f);
                    if (!force && st == lookStamp) return;
                    lookStamp = st; text = System.IO.File.ReadAllText(f); from = f;
                }
            }
            catch (Exception e) { Debug.LogException(e); }
#endif
            if (text == null)
            {
                if (!force) return;
                var ta = Resources.Load<TextAsset>(LookRes);
                if (ta) { text = ta.text; from = "Resources/" + LookRes; }
            }
            if (text == null) { LookFrom = "code (no look file found)"; return; }
            try
            {
                var d = new LookDoc(); JsonUtility.FromJsonOverwrite(text, d); d.Apply(); LookLoads++; LookFrom = from;
                if (jetLights != null) foreach (var l in jetLights) if (l) l.range = ThrusterRange;
            }
            catch (Exception e) { Debug.LogException(e); Warn("the look file could not be read (" + from + "): the numbers before it stay"); }
        }

        // ------------------------------------------------------------------------------------------------ round 2: the landing's snow
        static float OrbitCut { get { int i = Array.IndexOf(OzL10RedoData.Shots, "slow_orbit"); return i >= 0 ? OzL10RedoData.ShotStarts[i] : 99f; } }

        /// <summary>One snow puff of the landing. It is gone SnowClearBy s before the cut to the slow orbit (that lens stands on the hull's
        /// other side, where the big plume goes up), so the orbit opens on clear air.</summary>
        void Snow(Vector3 at, Vector3 vel, float size, float life, float alpha)
        {
            float left = OrbitCut - tw;
            if (left > 0f) life = Mathf.Min(life, left - SnowClearBy);
            if (life < 0.15f) { SnowDropped2++; return; }
            Puff(at, vel, size, life, alpha, OzWinter.DustSnow); SnowPuffs2++;
        }

        /// <summary>The unit vector across the ship's path that points at the lens' side of the hull (the boulder take's lens when no camera is there).</summary>
        Vector3 LensSide(Vector3 p, Vector3 across)
        {
            var cam = Camera.main; Vector3 lens = cam ? cam.transform.position : OzL10RedoData.LensRock;
            Vector3 to = lens - p; to.y = 0f;
            return Vector3.Dot(to, across) >= 0f ? across : -across;
        }

        /// <summary>A2: a slam's snow. The plume goes up on the FAR side of the hull and behind its tail (a white backdrop the dark hull
        /// stands against), a low bow wave runs ahead of the nose, and on the lens' side only a few small low puffs at the pads: the belly's
        /// hit, the daylight under the pads in the hop and the second hit stay seen. far / back / bow / near = puffs.</summary>
        void SlamSnow(Vector3 p, Vector3 v, float k, int far, int back, int bow, int near)
        {
            Vector3 dir = new Vector3(v.x, 0f, v.z); dir = dir.sqrMagnitude > 0.04f ? dir.normalized : ship.forward;
            Vector3 across = Vector3.Cross(Vector3.up, dir), nearSide = LensSide(p, across), farSide = -nearSide; float half = OzL10Camera.ShipHalf;
            for (int i = 0; i < far; i++)
            {
                Vector3 at = p + farSide * 2.4f + dir * (UnityEngine.Random.Range(-0.8f, 0.8f) * half); at.y = Ground(at) + 0.3f;
                Snow(at, farSide * (UnityEngine.Random.Range(3f, 6f) * k) + Vector3.up * (UnityEngine.Random.Range(2.2f, 4.2f) * k) + dir * 2f, SnowFar * UnityEngine.Random.Range(0.8f, 1.15f), UnityEngine.Random.Range(0.8f, 1.2f), 0.65f);
            }
            for (int i = 0; i < back; i++)
            {
                Vector3 at = p - dir * (half * 0.8f) + across * UnityEngine.Random.Range(-1.6f, 1.6f); at.y = Ground(at) + 0.3f;
                Snow(at, -dir * UnityEngine.Random.Range(1.5f, 4f) + Vector3.up * (UnityEngine.Random.Range(2.5f, 4.5f) * k), SnowFar * 0.85f, UnityEngine.Random.Range(0.8f, 1.1f), 0.6f);
            }
            for (int i = 0; i < bow; i++)
            {
                Vector3 at = p + dir * (half * 0.9f) + across * UnityEngine.Random.Range(-2.2f, 2.2f); at.y = Ground(at) + 0.2f;
                Snow(at, dir * (UnityEngine.Random.Range(4f, 7f) * k) + Vector3.up * UnityEngine.Random.Range(0.6f, 1.3f), SnowNear * 1.3f, UnityEngine.Random.Range(0.5f, 0.8f), 0.55f);
            }
            for (int i = 0; i < near; i++)
            {
                Vector3 at = p + nearSide * 2.5f + dir * (UnityEngine.Random.Range(-0.8f, 0.8f) * half); at.y = Ground(at) + 0.15f;
                Snow(at, nearSide * UnityEngine.Random.Range(2f, 4.5f) + Vector3.up * UnityEngine.Random.Range(0.4f, 0.9f), SnowNear * UnityEngine.Random.Range(0.7f, 1f), UnityEngine.Random.Range(0.4f, 0.6f), 0.5f);
            }
        }

        /// <summary>A2: one puff of the plough while it slides: 35 % a low bow wave ahead of the nose, 40 % off the far flank (up and out),
        /// 17 % a plume behind the tail, 8 % a small low spray on the lens' side.</summary>
        void PloughSnow(Vector3 p, Vector3 dir, Vector3 across, float speed, float k)
        {
            Vector3 nearSide = LensSide(p, across), farSide = -nearSide; float half = OzL10Camera.ShipHalf, r = UnityEngine.Random.value; Vector3 at;
            if (r < 0.35f)
            {
                at = p + dir * (half * 0.85f) + across * UnityEngine.Random.Range(-2.2f, 2.2f); at.y = Ground(at) + 0.2f;
                Snow(at, dir * (speed * 0.55f) + Vector3.up * (0.7f + 0.9f * k), SnowNear * (1f + 0.5f * k), UnityEngine.Random.Range(0.45f, 0.7f), 0.5f);
            }
            else if (r < 0.75f)
            {
                at = p + farSide * 2.6f + dir * (UnityEngine.Random.Range(-0.3f, 0.6f) * half); at.y = Ground(at) + 0.25f;
                Snow(at, farSide * (2.5f + 3.5f * k) + Vector3.up * (1.6f + 2.6f * k) + dir * (speed * 0.25f), SnowFar * (0.7f + 0.4f * k), UnityEngine.Random.Range(0.7f, 1f), 0.6f);
            }
            else if (r < 0.92f)
            {
                at = p - dir * (half * 0.8f) + across * UnityEngine.Random.Range(-1.5f, 1.5f); at.y = Ground(at) + 0.25f;
                Snow(at, -dir * 1.5f + Vector3.up * (1.8f + 2.4f * k), SnowFar * 0.8f, UnityEngine.Random.Range(0.7f, 0.95f), 0.55f);
            }
            else
            {
                at = p + nearSide * 2.6f + dir * (UnityEngine.Random.Range(-0.4f, 0.5f) * half); at.y = Ground(at) + 0.15f;
                Snow(at, nearSide * 2.5f + Vector3.up * 0.5f, SnowNear * 0.7f, 0.4f, 0.4f);
            }
        }

        // ------------------------------------------------------------------------------------------------ the penguins
        void TickPenguinsRedo(bool forward)
        {
            if (pens.Count == 0) return;
            OzL10Briefing.ShuttlePose(tw, Ground, out var sp, out _, out _);
            OzL10Briefing.ShuttlePose(OzL10RedoData.Pass, Ground, out _, out _, out var pv);
            Vector3 dir = new Vector3(pv.x, 0f, pv.z); float vp = Mathf.Max(8f, dir.magnitude); dir = dir.sqrMagnitude > 1e-3f ? dir.normalized : Vector3.back;
            Vector3 across = Vector3.Cross(Vector3.up, dir), lens = OzL10RedoData.LensPenguins;
            float hear = OzL10RedoData.Crest + 0.15f;                                                       // they hear it come over the wall
            for (int i = 0; i < pens.Count; i++)
            {
                var p = pens[i]; if (!p.root) continue;
                Vector3 rel = p.home - OzL10Briefing.Colony; rel.y = 0f;
                float tOver = OzL10RedoData.Pass + Vector3.Dot(rel, dir) / vp, sideOf = Vector3.Dot(rel, across);   // the second it is over THIS penguin
                float look0 = hear + p.delay; Vector3 pos = p.home;
                                                                                                                                            
                // look), the run's loop jumped from its last frame to its first twice a second and the runners stopped dead from full pace.
                // Now every change of take is cross-faded over PenBlend s from the old take's pose at the change (a pure function of the
                // clock: the second sample), the run's last frames ease into its first frame, and the run eases in and out.
                float tRun0 = tOver + 0.05f, tRun1 = tOver + 1.5f, cyc = (43f - 31f) / PenFps, f1, f2 = 31f, w2 = 0f;
                bool run = p.scuttle && tw >= tRun0;
                if (tw < look0) f1 = PenIdle(p, tw);                                                                                   // idle
                else if (run && tw < tRun1)
                {   // two of them panic and scuttle off
                    float u = Mathf.Repeat(tw - tOver, cyc);
                    f1 = 31f + u * PenFps;
                    if (u > cyc - PenSeam) { f2 = 31f; w2 = S01(cyc - PenSeam, cyc, u); }
                    if (tw - tRun0 < PenBlend) { f2 = tRun0 >= look0 ? PenLook(tRun0, look0) : PenIdle(p, tRun0); w2 = 1f - S01(0f, PenBlend, tw - tRun0); }
                }
                else
                {   // the look: heads up, following it
                    f1 = PenLook(tw, look0);
                    if (run) { if (tw - tRun1 < PenBlend) { f2 = 31f + Mathf.Repeat(tRun1 - tOver, cyc) * PenFps; w2 = 1f - S01(0f, PenBlend, tw - tRun1); } }
                    else if (tw - look0 < PenBlend) { f2 = PenIdle(p, look0); w2 = 1f - S01(0f, PenBlend, tw - look0); }
                }
                Vector3 away = across * (sideOf >= 0f ? 1f : -1f);
                if (run) pos = p.home + away * PenRunDist(tw - tRun0);                                                                 // out from under its line, at the penguin's own panic pace, eased in and out
                pos.y = Ground(pos);
                float want = p.yaw;
                if (tw >= look0 - 0.3f) { Vector3 d = sp - pos; d.y = 0f; if (d.sqrMagnitude > 1f) want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
                if (!run)
                {   // never their backs to the lens: the body turns to the ship only as far as PenFaceMax off the lens
                    Vector3 tc = lens - pos; tc.y = 0f;
                    if (tc.sqrMagnitude > 0.01f) { float camYaw = Mathf.Atan2(tc.x, tc.z) * Mathf.Rad2Deg; want = camYaw + Mathf.Clamp(Mathf.DeltaAngle(camYaw, want), -PenFaceMax, PenFaceMax); }
                }
                else want = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                float dt = Mathf.Clamp(tw - prevTw, 0f, 0.1f);
                p.yaw = Mathf.MoveTowardsAngle(p.yaw, want, 240f * dt);
                // the duck: down as it comes over (0.12 s), held 0.3 s, up again with a small stretch; the runners only flinch
                float x = tw - (tOver - 0.20f), k = x <= 0f ? 0f : S01(0f, 0.12f, x) * (1f - S01(0.42f, 0.9f, x)) - 0.10f * S01(0.9f, 1.05f, x) * (1f - S01(1.05f, 1.4f, x));
                if (p.scuttle) k *= 0.4f;
                p.root.SetPositionAndRotation(pos, Quaternion.Euler(0f, p.yaw, 0f) * Quaternion.Euler(14f * k, 0f, 0f));
                p.root.localScale = new Vector3(1f + 0.10f * k, 1f - 0.26f * k, 1f + 0.10f * k);
                if (p.graph.IsValid())
                {
                    p.play.SetTime(f1 / PenFps); if (w2 > 0.001f) p.play2.SetTime(f2 / PenFps);
                    p.mix.SetInputWeight(0, 1f - w2); p.mix.SetInputWeight(1, w2); p.graph.Evaluate(0f);
                }
                PenPrints(p, pos, forward);                                                                 // round 4: its footprints in the level's own snow trail picture
                // the jets' snow over this one as it passes (round 4: the real unit's own downwash blows it)
                if (!real && Crossed(tOver + 0.0007f * (i + 1), forward))
                    for (int n = 0; n < 3; n++) Puff(pos + Vector3.up * 0.4f + UnityEngine.Random.insideUnitSphere * 0.5f, dir * 4f + away * 2f + Vector3.up * 1.2f, 1.8f, 1.6f, 0.55f, OzWinter.DustSnow);
            }
            if (Crossed(OzL10RedoData.Pass + 0.04f, forward)) Honk(0, 1.0f);
            if (Crossed(OzL10RedoData.Pass + 0.18f, forward)) Honk(1, 1.08f);
            if (Crossed(OzL10RedoData.Pass + 0.36f, forward)) Honk(2, 0.94f);
        }

        /// <summary>Round 4: the cross-fade of a change of take (s), the run loop's eased seam (s).</summary>
        public static float PenBlend = 0.18f, PenSeam = 0.125f;
        static float PenIdle(Pen p, float t) => 111f + Mathf.Repeat(t + p.phase, (170f - 111f) / PenFps) * PenFps;
        static float PenLook(float t, float look0) => Mathf.Min(110f, 51f + (t - look0) * PenFps);
        /// <summary>The runner's way (m) t s into its run: 1.067 m/s (the penguin's own panic pace) for 1.45 s, eased in over 0.15 s and out over 0.3 s.</summary>
        static float PenRunDist(float t)
        {
            const float T = 1.45f, a = 0.15f, b = 0.30f, v = 1.067f;
            t = Mathf.Clamp(t, 0f, T);
            if (t < a) return v * t * t / (2f * a);
            float d = v * a * 0.5f;
            if (t < T - b) return d + v * (t - a);
            float x = t - (T - b);
            return d + v * (T - b - a) + v * (x - x * x / (2f * b));
        }

        // ------------------------------------------------------------------------------------------------ the engines' loop
        void TickLoopsRedo(bool paused)
        {
            // one loop for the whole film: the flight (pitch and level with the thrust), then the idle that sputters and dies down
            if (!flightLoop) flightLoop = Loop("l10_flight_loop", A + "Shuttle/shuttle_hover_loop", 1.15f, Src);
            if (!flightLoop) return;
            float thr = OzL10Redo.Thrust(tw); bool hit = tw >= OzL10RedoData.Rock;
            float pitch = hit ? 0.62f + 0.75f * thr : 0.93f + 0.30f * thr, vol = hit ? GainLoop * IdleGain * Mathf.Clamp01(thr * 1.6f) : GainLoop * (0.7f + 0.4f * thr);
            string now = OzL10Camera.Now;
            if (now == "r_penguins" || now == "r_rock")
            {   // heard from the ground: louder as it comes, the pitch falls as it passes
                OzL10Briefing.ShuttlePose(tw, Ground, out var sp, out _, out var sv);
                Vector3 cam = now == "r_penguins" ? OzL10RedoData.LensPenguins : OzL10RedoData.LensRock; cam.y += Ground(cam);
                Vector3 to = cam - sp; float dist = to.magnitude, closing = dist > 0.1f ? Vector3.Dot(sv, to / dist) : 0f;
                pitch *= Mathf.Clamp(343f / Mathf.Max(200f, 343f - closing), 0.85f, 1.2f);
                vol *= Mathf.Clamp(24f / Mathf.Max(8f, dist), 0.25f, 1.6f);
            }
            flightLoop.pitch = pitch; flightLoop.volume = paused ? 0f : Mathf.Clamp01(vol * Bus() * duck);
        }

        /// <summary>Play check: the redone stage's own numbers in one line.</summary>
        public static string RedoStatus() =>
            $"redo stage: legs {RedoLegs}, penguin height seen {PenTopSeen:F2} m, wall top seen {WallTopSeen:F2} m, root over the colony at the pass {PassRootSeen:F2} m (belly over the heads {PassClearSeen:F2} m); "
            + $"round 2: jet look {(JetLook ? "ON" : "off")} (core {JetCoreFlight:F2} / low {JetCoreLow:F2}, halo {JetHaloFlight:F2} / low {JetHaloLow:F2}; the game's CoreScale now {OzShuttleJets.CoreScale:F2}, HaloM {OzShuttleJets.HaloM:F2}), "
            + $"round 3: look3 {(Look3 ? "ON" : "off")}, door kit {DoorKit}, look file read {LookLoads} x from {LookFrom}, ship no-motion {(ShipNoMotion ? "ON" : "off")}, ground blur {BgBlur:F2} in {BgBlurFrames} frames (the game's camera rule now {OpenZFxShake.KeepCameraOutOfMotion}), "
            + $"ship screen jitter RMS {JitterPx:F2} px, peak {JitterPeakPx:F1} px over {JitterFrames} frames, engine glow {EngineFlight:F1} / idle {EngineIdle:F1}; "
            + $"pods split {(JetsSplit ? "ON" : "off")} ({IdleJetFrames} frames), snow 2 {(Snow2 ? "ON" : "off")} ({SnowPuffs2} puffs, {SnowDropped2} dropped by the cut rule), furrow {(Furrow ? "ON" : "off")} ({FurrowDents} dents, trails live {OzL10Trails.Live}); " + RealStatus() + "; " + OzL10Redo.Status();
    }
}

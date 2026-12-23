                                                                                                                                   
                                                                                                                                        
                                                                                                                                       
                                                                                                                                   
                                                                                                                                       
                                                                                                                                        
                                                                                                                                      
                                                                                                                                    
                                                                                                                                        
                                                                                                                            
                                                                                                                                        
                                                                                                                                    
                                                                                                                                       
                                                                                                                                  
                                                                                                                                         
                                                                                                                                    
                                                                                                                                      
                                                                                                                                   
                                                                                                                                   
                          
                                                                                                                                       
                                                                                                                                       
                                                                                                                                           
                                                                                                                                     
                                                                                                                                       
                                                                                                                                    
                                                                                                                                    
                                                                                                                             
                                                                                                                                   
using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzL10BriefingStage
    {
        /// <summary>Round 4: the film's ship is the game's own playable shuttle (a real unit). Off = round 3's stage ship.</summary>
        public static bool RealShip = true;
        /// <summary>Round 4: the level's own snow trails under the film (penguin prints, the pads' trenches).</summary>
        public static bool SnowMarks = true;
        /// <summary>A penguin's step (m), its prints' offset off its line (m); the pads' trench width (m) and its least piece (m).</summary>
        public static float PenStepM = 0.36f, PenPrintOff = 0.12f, PadTrenchM = 1.1f, PadStripMinM = 0.12f;
                                                                                                            
        public static int RockBig = 5, RockSmall = 16, RockClumps = 70;
        /// <summary>The real ship's downwash dust is thinned out as it comes to the film's lens: gone at this distance in front of it, untouched from that (m).</summary>
        public static float LensGoneM = 1.5f, LensClearM = 8f;
        /// <summary>Round 4 play checks.</summary>
        public static string RealShipState = "not made"; public static int RealFrames, RealPrints, RealStrips, RealChunks;

        OzPlayableShuttle real; ZObject realObj; OzShuttleLights realLights; Transform stageShipT; int realMade0 = -1, realPoseFrame = -1; double realClock;
        OzL10FilmShipDriver realDriver; DetailKit.Bits rockSnow; System.Random rockRng; bool camFadeHeld, camFadeWas = true;
        readonly Vector3[] padLast = new Vector3[4]; readonly float[] padAlong = new float[4]; readonly bool[] padOn = new bool[4];
        static readonly Vector3[] PadLocal = { new Vector3(2.228f, 0f, 1.029f), new Vector3(-2.168f, 0f, 1.079f), new Vector3(1.829f, 0f, -2.843f), new Vector3(-1.771f, 0f, -2.838f) };

        static System.Reflection.FieldInfo MadeField => typeof(ZWorld).GetField("shuttlesMade", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        // ------------------------------------------------------------------------------------------------ the real ship: made, moved, taken out
        /// <summary>As the film is staged: the real shuttle is made and takes the stage ship's place (the stage ship is switched off and
        /// kept for RealShip off). A refusal is logged and the stage ship plays as in round 3.</summary>
        void RealStage()
        {
            if (real) return;
            OzL10StartShuttle.FilmHide(game);   // 1.6 kit l10_start_shuttle: the SHUTTLE box ship leaves until the hand-back (the film's ship is the only one)
            RealShipState = "off";
            if (!RealShip || !builtRedo || !ship || !game) return;
            try
            {
                var W = game.World;
                if (W == null) { RealShipState = "no world: the stage ship plays"; return; }
                if (!ZWorld.ShuttlePlayableDeviation) { RealShipState = "the shuttle rule is off ('Zod exact'): the stage ship plays"; Warn("round 4: " + RealShipState); return; }
                var mf = MadeField; realMade0 = mf != null ? (int)mf.GetValue(W) : -1;
                var at = OzL10Briefing.StopAt; int px = Mathf.RoundToInt(at.x * 8f), py = Mathf.RoundToInt(-at.z * 8f);
                float heading = OzL10RedoData.RestHeading - 90f;                                              // the view's yaw = the rules' heading + 90
                string how = "ZWorld.SpawnShuttle";
                var s = W.SpawnShuttle(px, py, game.player, heading, out string why);
                if (s == null) { var (cx, cy) = W.ShuttleClamp(px, py); s = W.CreatePlayableShuttle(cx, cy, game.player, heading); how = "ZWorld.CreatePlayableShuttle (no free pad by the stop: " + why + ")"; }
                if (s == null) { RealShipState = "the rules made no shuttle: the stage ship plays"; Warn("round 4: " + RealShipState); return; }
                s.ShuttleState = ZShuttleState.Cruise; s.ShuttleLift = 1.0;                                    // in the air from its first frame (its legs start folded, without a sound)
                var v = OzPlayableShuttle.SpawnView(game, s);
                if (v) OzShuttleEmptyLook.Ensure(v);
                if (!v || !v.FilmBegin())
                {
                    realObj = s; real = v; RealEnd();
                    RealShipState = "the shuttle's view could not be made: the stage ship plays"; Warn("round 4: " + RealShipState); return;
                }
                foreach (var c in v.GetComponentsInChildren<Collider>(true)) c.enabled = false;              // the cans and the stone chunks are real bodies thrown from inside its hull
                real = v; realObj = s; realLights = v.GetComponent<OzShuttleLights>(); realClock = 0.0; realPoseFrame = -1;
                                                                                                                                                    
                                                                                                                                                  
                                                                                                                                          
                if (!camFadeHeld) { camFadeWas = OzShuttleCamFade.On; camFadeHeld = true; }
                OzShuttleCamFade.On = false;
                // the stage ship steps aside (kept, switched off); its own jets object goes
                if (jets != null) { jets.Dispose(); jets = null; }
                stageShipT = ship; stageShipT.gameObject.SetActive(false);
                ship = v.transform;
                mkExhaust = L16AnimalKit.Find(ship, "MK_Exhaust_R"); mkTop = L16AnimalKit.Find(ship, "MK_Top"); mkPadL = L16AnimalKit.Find(ship, "MK_Pad_BL");
                Transform a = L16AnimalKit.Find(ship, "MK_Exhaust_L"), b = L16AnimalKit.Find(ship, "MK_Exhaust_R");
                exDead = exLive = null;
                if (a && b) { bool aDead = ship.InverseTransformPoint(a.position).x > ship.InverseTransformPoint(b.position).x; exDead = aDead ? a : b; exLive = aDead ? b : a; }
                if (!realDriver) realDriver = gameObject.AddComponent<OzL10FilmShipDriver>();
                for (int i = 0; i < 4; i++) padOn[i] = false;
                RealShipState = $"the game's own shuttle #{s.Id} of {s.Owner} ({how} + OzPlayableShuttle.SpawnView), pilot {(s.Drivers.Count > 0 ? "aboard" : "MISSING")}, door kit {(v.Door ? "fitted" : "NOT fitted")}, jets {(v.Jets != null ? "yes" : "NO")}";
                Debug.Log("[OpenZ L10 briefing] round 4: " + RealShipState);
            }
            catch (Exception e) { Debug.LogException(e); RealShipState = "failed: " + e.Message + ": the stage ship plays"; try { RealEnd(); } catch (Exception e2) { Debug.LogException(e2); } }
        }

        /// <summary>Scrap: the real shuttle leaves the rules and the world (no death, no wreck, no sound); the stage ship is the ship again.</summary>
        void RealEnd()
        {
            var s = realObj; var v = real;
            real = null; realObj = null; realLights = null;
            if (camFadeHeld) { OzShuttleCamFade.On = camFadeWas; camFadeHeld = false; }
            if (stageShipT) { if (ship == (v ? v.transform : null) || !ship) ship = stageShipT; stageShipT = null; }
            if (s == null && !v) return;
            try
            {
                if (v) v.FilmEnd();
                var W = game ? game.World : null;
                if (s != null)
                {
                    var pi = FindFirstObjectByType<PlayerInput>(); if (pi) pi.Selection.RemoveAll(x => x != null && x.Id == s.Id);
                    if (W != null && W.Get(s.Id) == s) W.RemoveNow(s);
                    if (game && game.Views.TryGetValue(s.Id, out var uv)) { game.Views.Remove(s.Id); if (uv && (!v || uv.gameObject != v.gameObject)) { uv.gameObject.SetActive(false); Destroy(uv.gameObject); } }
                    var mf = MadeField; if (W != null && mf != null && realMade0 >= 0) mf.SetValue(W, realMade0);                                                                            
                }
                if (v) { v.gameObject.SetActive(false); Destroy(v.gameObject); }
                Debug.Log("[OpenZ L10 briefing] round 4: the film's shuttle left the rules and the world" + (W != null ? $" (playable shuttle now {(W.PlayableShuttle != null ? "#" + W.PlayableShuttle.Id : "none")})" : ""));
            }
            catch (Exception e) { Debug.LogException(e); }
            realMade0 = -1;
        }

        /// <summary>The film's driver (LateUpdate, order 150: after the flight camera, before the ship's own effects at 200).</summary>
        internal void RealDriverTick()
        {
            if (!staged || !real || realObj == null) return;
            var fly = ZodFlyover.Live;
            if (fly == null || !fly.Active || !fly.Cine || !fly.CineShown(out string shot, out float into, out float dur)) return;
            float t = OzL10Briefing.RedClock(shot, into, dur);
            if (float.IsNaN(t)) return;
            // round 4b: subtle scan lines + vignette while the film's shots show. Round 5: they go smoothly from the WHOOSH to our fort on
            // (ZodFlyover.CineApply fires ter_flyby_dip_whoosh 0.1 s before the cut into red_home; CineShown is still true through that crane,
            // so the look stayed to the hand-back): no call in the crane to the fort nor in the last 0.1 s of the shot before it.
            if (shot != "red_home" && !(shot == "slow_orbit" && dur - into <= OzL10FilmScreen.EndLead)) OzL10FilmScreen.Seen();
            RealPose(t, ZodBriefing.L10Paused);
        }

        /// <summary>The real ship at voice second t: its flight state into the rules' fields, its root on the baked flight, its lights' clock.</summary>
        void RealPose(float t, bool paused)
        {
            if (!real || realObj == null) return;
            bool first = realPoseFrame != Time.frameCount; realPoseFrame = Time.frameCount;
            OzL10Briefing.ShuttlePose(t, Ground, out var p, out var q, out var v);
            float thr = OzL10Redo.Thrust(t);
            var o = realObj;
            if (t < OzL10RedoData.Rock) { o.ShuttleState = thr > 0.9f ? ZShuttleState.Climb : ZShuttleState.Cruise; o.ShuttleLift = 1.0; }
            else if (t < OzL10RedoData.Touch) { o.ShuttleState = ZShuttleState.Descend; o.ShuttleLift = Mathf.Clamp01(1f - (t - OzL10RedoData.Rock) / Mathf.Max(0.05f, OzL10RedoData.Touch - OzL10RedoData.Rock)); }
            else { o.ShuttleState = ZShuttleState.Landed; o.ShuttleLift = 0.0; }
            real.FilmPose(p, q, v, OzL10Redo.Leg(t, 0), OzL10Redo.Leg(t, 1), OzL10Redo.Leg(t, 2), OzL10Redo.Leg(t, 3));
            if (!first) return;
            if (LensGoneM < LensClearM && real.Wash != null) real.Wash.FilmLensFade(Camera.main, LensGoneM, LensClearM);   // its downwash dust thins out before it reaches a lens that stands in it (OzShuttleDownwash.FilmLens.cs)
            if (!paused) realClock += Mathf.Min(Time.deltaTime, 0.05f);
            if (realLights) realLights.FilmTick((game && game.World != null ? game.World.Time : 0.0) + realClock, 1f - Mathf.Clamp01((float)o.ShuttleLift));   // round 5: the landed ring's own floor
            RealFrames++;
        }

        // ------------------------------------------------------------------------------------------------ the level's own snow trails
        /// <summary>A penguin's footprints in the level's trail picture as it moves (alternating feet, the game's print stamp).</summary>
        void PenPrints(Pen p, Vector3 pos, bool forward)
        {
            if (!SnowMarks || !OzL10Trails.Live) return;
            if (!p.printInit)
            {   // where it stands: the short way it came (prints behind it) and its two feet
                p.printInit = true; p.printAt = pos;
                var dir = Quaternion.Euler(0f, p.phase * 150f, 0f) * Vector3.forward; var sd = new Vector3(dir.z, 0f, -dir.x);
                for (int k = 0; k <= 7; k++)
                {
                    Vector3 c = p.home - dir * (k * PenStepM) + sd * ((k & 1) == 0 ? PenPrintOff : -PenPrintOff);
                    if (OpenZFxPlayer.IsWaterTile(c)) break;
                    OzL10Trails.I.Foot(c, dir, 0.3f, 0.2f, TrackMarks.Kind.RobotFoot, (k & 1) == 0); RealPrints++;
                }
                return;
            }
            Vector3 d = pos - p.printAt; d.y = 0f; float m = d.magnitude;
            if (!forward || m > 1.5f) { p.printAt = pos; return; }
            if (m < 1e-4f) return;
            p.printAcc += m; p.printAt = pos;
            if (p.printAcc < PenStepM) return;
            p.printAcc = 0f;
            Vector3 f = d / m, side = new Vector3(f.z, 0f, -f.x), at = pos + side * (p.printLeft ? -PenPrintOff : PenPrintOff);
            if (!OpenZFxPlayer.IsWaterTile(at)) { OzL10Trails.I.Foot(at, f, 0.3f, 0.2f, TrackMarks.Kind.RobotFoot, p.printLeft); RealPrints++; }
            p.printLeft = !p.printLeft;
        }

        /// <summary>The ship's four pads cut trenches into the level's trail picture while they drag over the snow (the track stamp the
        /// level's vehicles press, one line a pad). on = this pad carries weight now.</summary>
        void SlideStrips(bool forward, bool paused, bool sliding, float load)
        {
            if (!SnowMarks || !OzL10Trails.Live || !ship) return;
            for (int i = 0; i < 4; i++)
            {
                bool on = sliding && forward && !paused && load > 0.05f;                                        // the ship's weight is on the snow (not in the hop)
                Vector3 c = ship.TransformPoint(PadLocal[i]); c.y = 0f;
                if (!on || OpenZFxPlayer.IsWaterTile(c)) { padOn[i] = false; continue; }
                if (!padOn[i]) { padOn[i] = true; padLast[i] = c; padAlong[i] = 0f; continue; }
                Vector3 d = c - padLast[i]; float m = d.magnitude;
                if (m < PadStripMinM) continue;
                if (m > 3f) { padLast[i] = c; continue; }
                Vector3 lat = new Vector3(d.z, 0f, -d.x) / m;
                OzL10Trails.I.Strip(padLast[i], c, lat, PadTrenchM, padAlong[i], padAlong[i] + m, TrackMarks.Kind.Tread, 0.13f + 0.21f * i);
                padAlong[i] += m; padLast[i] = c; RealStrips++;
            }
        }

        // ------------------------------------------------------------------------------------------------ the boulder: more stone, more snow
        /// <summary>After the stage's own smash: more pieces of the same stone, big and small (real bodies: they bounce, roll to rest and
        /// stay), the level's snow clumps off the boulder's cap and along the ship's path, and powder beside, below and behind the hull
        /// (never between the lens and the hull).</summary>
        void RockExtras(Vector3 p, Quaternion q, Vector3 v)
        {
            if (!boulder || !boulderMesh) return;
            rockRng ??= new System.Random(3030);
            float R() => (float)rockRng.NextDouble();
            Vector3 dir = new Vector3(v.x, 0f, v.z); dir = dir.sqrMagnitude > 0.04f ? dir.normalized : ship.forward;
            Vector3 across = Vector3.Cross(Vector3.up, dir), nearSide = LensSide(p, across), farSide = -nearSide;
            var size = Vector3.Scale(boulderMesh.bounds.size, boulderScale); Vector3 at = boulder.transform.position;
            int n = RockBig + RockSmall;
            for (int i = 0; i < n; i++)
            {
                bool big = i < RockBig;
                var go = new GameObject("L10_BoulderChunkX" + i) { layer = BuildingBreaker.DebrisLayer };
                go.transform.SetParent(root, true);
                float s = big ? Mathf.Lerp(0.30f, 0.46f, R()) : Mathf.Lerp(0.05f, 0.13f, R());
                go.transform.localScale = boulderScale * s;
                var off = new Vector3((R() - 0.5f) * size.x * 0.8f, (big ? 0.15f + 0.4f * R() : 0.2f + 0.8f * R()) * size.y, (R() - 0.5f) * size.z * 0.8f);
                go.transform.SetPositionAndRotation(at + off, UnityEngine.Random.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = boulderMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = boulderMats;
                var box = go.AddComponent<BoxCollider>(); box.center = boulderMesh.bounds.center; box.size = boulderMesh.bounds.size * 0.9f;
                var rb = go.AddComponent<Rigidbody>(); rb.mass = (big ? 160f : 30f) * s; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                // thrown on along the ship's way and out to both sides: the big ones low and heavy (they tumble and roll), the small ones high and far
                float sideSign = R() < 0.62f ? 1f : -1f;                                                     // more of them to the far side: the hull stays seen
                Vector3 outward = dir * Mathf.Lerp(0.3f, 1f, R()) + (sideSign > 0f ? farSide : nearSide) * Mathf.Lerp(0.1f, 0.9f, R());
                outward.Normalize();
                rb.linearVelocity = big ? outward * Mathf.Lerp(3.5f, 6.5f, R()) + Vector3.up * Mathf.Lerp(1.5f, 3.5f, R()) + v * 0.30f
                                        : outward * Mathf.Lerp(4f, 11f, R()) + Vector3.up * Mathf.Lerp(3f, 9f, R()) + v * 0.35f;
                rb.angularVelocity = UnityEngine.Random.insideUnitSphere * (big ? 5f : 14f);
                chunks.Add(go); Chunks++; RealChunks++;
            }
            // the level's own snow clumps (the bits its pines and igloos throw): off the boulder's cap, and thrown on along the path
            rockSnow ??= new DetailKit.Bits(new[] { new Color(0.93f, 0.95f, 0.98f), new Color(0.82f, 0.87f, 0.94f) });
            Vector3 cap = at + Vector3.up * boulderTop * 0.85f, foot = at; foot.y = Ground(at) + 0.3f;
            rockSnow.Burst(cap, RockClumps * 4 / 10, 0, 5.2f, 0.26f, rockRng);
            rockSnow.Burst(foot + farSide * 1.2f, RockClumps * 3 / 10, 1, 4.2f, 0.20f, rockRng);
            rockSnow.Burst(foot + dir * 2.2f, RockClumps * 3 / 10, 0, 4.6f, 0.18f, rockRng);
            // powder: a ring low round the boulder's foot, a spray on along the path, a curtain on the far side and behind; a little hangs
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f; Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (Vector3.Dot(o, nearSide) > 0.55f) continue;                                             // not at the lens
                Vector3 g = at + o * (size.x * 0.45f); g.y = Ground(g) + 0.25f;
                Snow(g, o * UnityEngine.Random.Range(2.5f, 5f) + Vector3.up * UnityEngine.Random.Range(0.6f, 1.6f), SnowFar * 0.75f, UnityEngine.Random.Range(0.9f, 1.4f), 0.6f);
            }
            for (int i = 0; i < 7; i++)
            {
                Vector3 g = at + dir * UnityEngine.Random.Range(1.5f, 6f) + farSide * UnityEngine.Random.Range(0.5f, 3f); g.y = Ground(g) + 0.25f;
                Snow(g, dir * UnityEngine.Random.Range(3f, 7f) + farSide * UnityEngine.Random.Range(0.5f, 2.5f) + Vector3.up * UnityEngine.Random.Range(1.2f, 3f), SnowFar * UnityEngine.Random.Range(0.6f, 0.95f), UnityEngine.Random.Range(0.8f, 1.3f), 0.6f);
            }
            for (int i = 0; i < 5; i++)
            {
                Vector3 g = at - dir * UnityEngine.Random.Range(0.5f, 2.5f) + across * UnityEngine.Random.Range(-1.5f, 1.5f); g.y = Ground(g) + 0.4f;
                Snow(g, Vector3.up * UnityEngine.Random.Range(0.3f, 0.8f) + farSide * 0.4f, SnowNear * 1.2f, UnityEngine.Random.Range(1.6f, 2.1f), 0.35f);   // the powder that hangs a moment
            }
        }

        void RockSnowTick(bool paused) { if (rockSnow != null) rockSnow.StepAndDraw(paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f), game); }

        /// <summary>Play check: round 4's own numbers in one line.</summary>
        public static string RealStatus() =>
            $"round 4: real ship {(RealShip ? "ON" : "off")}: {RealShipState}; posed {RealFrames} frames (the unit's own film frames {OzPlayableShuttle.FilmFrames}, lights on the film clock {OzShuttleLights.FilmFrames} frames), "
            + (I && I.real && I.realObj != null ? $"now {I.realObj.ShuttleState} lift {I.realObj.ShuttleLift:F2}, feet {I.real.FeetHeight:F1} m, throttle {I.real.Throttle:F2}, fold {I.real.FilmFold:F2}, engine mouth emission {(I.realLights ? I.realLights.EmissionEngine : -1f):F2} (level {(I.realLights ? I.realLights.Engine : -1f):F2}, gain {(I.realLights ? I.realLights.engineGain.x : -1f):F2}); " : "no real ship now; ")
            + $"snow marks {(SnowMarks ? "ON" : "off")}: {RealPrints} penguin prints, {RealStrips} pad trench pieces (trails live {OzL10Trails.Live}); boulder extras {RealChunks} chunks; dust puffs thinned at the lens {OzShuttleDownwash.FilmLensFaded}; the game camera's hull fade now {(OzShuttleCamFade.On ? "ON" : "off")} (peak cut seen {OzShuttleCamFade.PeakCut:F2})";
    }
}

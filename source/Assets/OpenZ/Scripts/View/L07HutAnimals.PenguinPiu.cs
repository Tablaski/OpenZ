                                                                                                                                        
                                                                                                                                        
                                                                                                                     
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                     
                                            
                                                                                                                                            
                                                                                                                                                                 
                                                                                                                                                    
                                                                                                                                          
                                                                                                                                                 
                                                                                                                                           
                                                                   
                                                                                                                                
                                                                                                                                             
                                                                                                                                        
                                                                                                                         
                                                                                                                                                  
                                                                                                                                            
                                                                                                                      
                  
    public sealed partial class L07HutAnimals
    {
        public static bool PenguinPiu = true;
        public const string SndPiu = "l10_penguin_piu";
        public static float PiuZoomHeight = 62f, PiuZoomOff = 66f, PiuFpsReach = 15f, PiuHoverDwell = 0.25f;
        public static float PiuFirstMin = 1f, PiuFirstMax = 3f, PiuGapMin = 8f, PiuGapMax = 20f;
        public static int PiuPerMinute = 4;
        public static float PiuMinGap = 6f, PiuSameBird = 25f;
        /// <summary>Check round: each penguin's own voice, a little higher or lower than the next (+-4 %, fixed by its index, nine steps), on
        /// top of the event's random +-4 %: the five whistles are two shapes (a ~ b, c ~ d ~ e), so the birds themselves make the variety.</summary>
        public static float PiuBirdPitch = 0.04f;
        /// <summary>Check round: no hover call while the camera is so high that the class stops posing the birds (its own Visible rule, 140 m).</summary>
        public static float PiuHoverMaxHeight = 140f;
                                                                                                                                            
                                                                                                                                    
        public static int PiuCalls, PiuHoverCalls, PiuZoomCalls, PiuRefusedMinute, PiuRefusedGap, PiuRefusedBird, PiuRefusedNotCalm, PiuDropped;
                                                                                                                                                     
        public static int PiuMaxInMinute, PiuLastBird = -1, PiuLastClip = -1;
                                                                                                                                               
        public static bool PiuZoomActive;
        public static float PiuAimX = -1f, PiuAimY = -1f;
        /// <summary>Checks only (default off): pin the game's mouse position on a calm penguin near the middle of the view (one not heard
        /// for 25 s first), as the look hook's `pointer` does; turn the hook's own pin off first (`pointer off`).</summary>
        public static bool PiuProofPin;
                                                                                                                                                  
                                                                                                                                                        
        public static bool PiuTraceCalls;
                                                                                                                                             
                                                                                                                                             
                                                                                                                                                       
        public static int PiuSameClipRepeats, PiuClipSeq, PiuHoverBird = -1, PiuTurned, PiuPinBird = -1, PiuPinHits, PiuPinOther;
        public static float PiuMinGapSeen = 999f;
        public static bool PiuPinResting;

        const int PiuClips = 5;
        static readonly string[] PiuFilter = { "=piu_a", "=piu_b", "=piu_c", "=piu_d", "=piu_e" };
        static readonly string[] PiuNames = { "a", "b", "c", "d", "e" };
        readonly System.Random piuRng = new System.Random(6120601);
        readonly int[] piuRecent = { -1, -1, -1 };
        readonly float[] piuTimes = new float[16];
        readonly System.Collections.Generic.List<Animal> piuCand = new System.Collections.Generic.List<Animal>(32);
        float[] piuBirdAt; Transform[] piuHead;
        int piuTimesN, piuHover = -1, piuPin = -1; float piuHoverSince, piuLast = -999f, piuZoomNext = -1f, piuPinRest = -1f; bool piuHoverDone, piuZoomOn, piuFirstLogged, piuCountersReset;

        float PiuR(float a, float b) => a + (float)piuRng.NextDouble() * (b - a);

        /// <summary>Check round: the bird's own pitch, 1 +- PiuBirdPitch in nine fixed steps by its index.</summary>
        static float PiuVoice(Animal a) => 1f + PiuBirdPitch * ((a.idx * 7 % 9) - 4) / 4f;

                                                                                                                                            
                                                                                                      
        static void PiuResetCounters()
        {
            PiuCalls = PiuHoverCalls = PiuZoomCalls = PiuRefusedMinute = PiuRefusedGap = PiuRefusedBird = PiuRefusedNotCalm = PiuDropped = 0;
            PiuMaxInMinute = 0; PiuLastBird = PiuLastClip = -1; PiuZoomActive = false; PiuAimX = PiuAimY = -1f;
            PiuSameClipRepeats = PiuClipSeq = PiuTurned = PiuPinHits = PiuPinOther = 0; PiuHoverBird = PiuPinBird = -1; PiuMinGapSeen = 999f; PiuPinResting = false;
        }

        /// <summary>Calm: out, standing, looking round or waddling (not in a door, not alerted, fleeing, sliding, diving, dizzy or dead).</summary>
        bool PiuCalm(Animal a) => a.kind == Kind.Penguin && (a.st == St.Idle || a.st == St.Look || a.st == St.Walk) && a.leg != 1 && a.leg != 3;

        void PiuArrays()
        {
            if (piuBirdAt != null && piuBirdAt.Length == all.Count) return;
            piuBirdAt = new float[all.Count]; piuHead = new Transform[all.Count];
            for (int i = 0; i < piuBirdAt.Length; i++) piuBirdAt[i] = -999f;
        }

        Transform PiuHeadOf(Animal a)
        {
            var h = piuHead[a.idx];
            if (!h && a.rig != null && a.rig.model) piuHead[a.idx] = h = L16AnimalKit.Find(a.rig.model, a.s.head);
            return h;
        }

        /// <summary>The bird's box on the screen (pixels, bottom-left origin): feet to just over the head bone, about half as wide as tall.
        /// False when it is behind the camera.</summary>
        bool PiuBox(Animal a, out Rect box, out float depth)
        {
            box = default; depth = 0f;
            var root = a.rig.root; float size = root.localScale.x;
            var feet = cam.WorldToScreenPoint(root.position);
            var head = PiuHeadOf(a);
            var topW = head ? head.position + Vector3.up * 0.12f * size : root.position + Vector3.up * 0.8f * size;
            var top = cam.WorldToScreenPoint(topW);
            if (feet.z <= 0.1f || top.z <= 0.1f) return false;
            float k = Mathf.Max(0.75f, Screen.height / 1080f), margin = 6f * k;
            float h = Mathf.Max(Mathf.Abs(top.y - feet.y), 14f * k), half = Mathf.Max(h * 0.32f, 7f * k);
            float cx = (feet.x + top.x) * 0.5f, y0 = Mathf.Min(feet.y, top.y);
            box = new Rect(cx - half - margin, y0 - margin, 2f * (half + margin), h + 2f * margin);
            depth = feet.z;
            return true;
        }

        /// <summary>The calls may sound now: a match in play (not paused, no briefing or opening flight, no ending camera, no menu).</summary>
        bool PiuMayHear()
        {
            if (game.paused || RtsCamera.InputLocked || ZodBriefing.BriefingActive || (ZodFlyover.Live != null && ZodFlyover.Live.Active)) return false;
            var hud = OpenZHud.I;
            return !(hud && hud.Modal);
        }

        void LateUpdate()
        {
            if (!PenguinPiu || !game || game.World == null || penWater == null || all.Count == 0 || !cam) return;   // level 10 only (penWater = PenguinSetup ran)
            PiuArrays();
            if (!piuCountersReset) { piuCountersReset = true; PiuResetCounters(); }
            float now = Time.unscaledTime;
            if (!PiuMayHear()) { piuHover = -1; piuZoomNext = -1f; PiuZoomActive = false; return; }
            if (PiuProofPin) PiuPinPointer(); else { PiuAimX = PiuAimY = -1f; PiuPinResting = false; }
            PiuHoverTick(now);
            PiuZoomTick(now);
        }

        // ------------------------------------------------------------------ hover
        void PiuHoverTick(float now)
        {
            var m = Mouse.current; var hud = OpenZHud.I;
            if (m == null || OzFpsView.On || (hud && hud.PointerOverUi) || (rts && rts.height >= PiuHoverMaxHeight)) { piuHover = -1; return; }   // check round: not at the overview, where a bird is a speck
            Vector2 mp = m.position.ReadValue();
            int over = -1; float best = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (!PiuCalm(a) || !PiuBox(a, out var box, out var depth) || !box.Contains(mp) || depth >= best) continue;
                best = depth; over = i;                                                                   // the nearest bird under the pointer
            }
            if (over != piuHover) { piuHover = over; piuHoverSince = now; piuHoverDone = false; return; }
            if (over < 0 || piuHoverDone || now - piuHoverSince < PiuHoverDwell) return;
            piuHoverDone = true;                                                                          // once per hover: the pointer must leave it
            if (PiuProofPin && piuPin >= 0) { if (over == piuPin) PiuPinHits++; else PiuPinOther++; }      // fix round: did the pin's attempt land on its bird
            var b = all[over];
            if (PiuCall(b, "hover", now)) { PiuHoverCalls++; PiuHoverBird = b.idx; if (PiuFaceCamera(b)) PiuTurned++; }
        }

        /// <summary>A standing bird turns toward the camera (eased by PenTurn, at most 90 deg/s) and plays its own look-round take.</summary>
        bool PiuFaceCamera(Animal a)
        {
            if (a.st != St.Idle && a.st != St.Look) return false;                                         // a waddling bird calls and walks on
            var to = cam.transform.position - a.pos; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) a.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            if (PenCalmHere(a)) PenCalmTurned(a);                                                         // counts as its new facing (no other turn for 6-10 s)
            Set(a, St.Look, (a.s.lb - a.s.la) / Fps); Looked++;
            return true;
        }

        // ------------------------------------------------------------------ zoom
        void PiuZoomTick(float now)
        {
            bool fps = OzFpsView.On;
            if (!fps && rts) piuZoomOn = rts.height <= (piuZoomOn ? PiuZoomOff : PiuZoomHeight);
            bool close = fps || (rts && piuZoomOn);
            piuCand.Clear();
            if (close)
            {
                var eye = cam.transform.position;
                for (int i = 0; i < all.Count; i++)
                {
                    var a = all[i];
                    if (!PiuCalm(a)) continue;
                    var vp = cam.WorldToViewportPoint(a.rig.root.position);
                    if (vp.z <= 0.1f) continue;
                    if (fps) { if ((a.pos - eye).sqrMagnitude > PiuFpsReach * PiuFpsReach || vp.x < 0.05f || vp.x > 0.95f || vp.y < 0.05f || vp.y > 0.95f) continue; }
                    else if (vp.x < 0.25f || vp.x > 0.75f || vp.y < 0.25f || vp.y > 0.75f) continue;
                    piuCand.Add(a);
                }
            }
            PiuZoomActive = piuCand.Count > 0;
            if (!PiuZoomActive) { piuZoomNext = -1f; return; }
            if (piuZoomNext < 0f) { piuZoomNext = now + PiuR(PiuFirstMin, PiuFirstMax); return; }
            if (now < piuZoomNext) return;
            int start = piuRng.Next(piuCand.Count); Animal pick = null;                                  // a random one of them, one not heard for 25 s first
            for (int k = 0; k < piuCand.Count; k++) { var a = piuCand[(start + k) % piuCand.Count]; if (now - piuBirdAt[a.idx] >= PiuSameBird) { pick = a; break; } }
            if (pick == null) pick = piuCand[start];
            bool called = PiuCall(pick, fps ? "near (first-person)" : "zoom", now);
            if (called) PiuZoomCalls++;
            piuZoomNext = now + (called ? PiuR(PiuGapMin, PiuGapMax) : PiuR(3f, 6f));                  // refused by a cap: try again in 3-6 s
        }

        // ------------------------------------------------------------------ the call and its caps
        bool PiuCall(Animal a, string why, float now)
        {
            if (!PiuCalm(a)) { PiuRefusedNotCalm++; return false; }
            if (now - piuLast < PiuMinGap) { PiuRefusedGap++; return false; }
            if (PiuInLast(now, 60f) >= PiuPerMinute) { PiuRefusedMinute++; return false; }
            if (now - piuBirdAt[a.idx] < PiuSameBird) { PiuRefusedBird++; return false; }
            var ad = AudioDirector.I;
            if (!playSounds || !ad || !AudioDirector.Has(SndPiu)) { PiuDropped++; OzSoundLog.Add("L07", SndPiu, null, "DROP event or clips missing", 1f, a.pos); return false; }
            int clip = PiuPickClip();
            if (!ad.Play(SndPiu, a.pos + Vector3.up * 0.5f * a.s.scale, -1, 1f, PiuVoice(a), PiuFilter[clip])) { PiuDropped++; return false; }                                                                                           
            if (clip == piuRecent[0]) PiuSameClipRepeats++;                                                                              
            float sinceLast = piuTimesN > 0 ? now - piuLast : -1f;
            if (sinceLast >= 0f && sinceLast < PiuMinGapSeen) PiuMinGapSeen = sinceLast;
            PiuClipSeq = (PiuClipSeq % 10000000) * 10 + clip + 1;
            piuRecent[2] = piuRecent[1]; piuRecent[1] = piuRecent[0]; piuRecent[0] = clip;
            piuLast = now; piuBirdAt[a.idx] = now; PiuCalls++; PiuLastBird = a.idx; PiuLastClip = clip;
            piuTimes[piuTimesN % piuTimes.Length] = now; piuTimesN++;
            int inMinute = PiuInLast(now, 60f);
            PiuMaxInMinute = Mathf.Max(PiuMaxInMinute, inMinute);
            if (PiuTraceCalls) Debug.Log($"[OpenZ] L10 penguin piu call {PiuCalls}: {why}, penguin {a.idx}, clip {PiuNames[clip]}, pitch {PiuVoice(a):0.000}, {(sinceLast < 0f ? "first" : sinceLast.ToString("0.0") + " s after the last")}, {inMinute} in the last 60 s, t {now:0.0}");
            if (!piuFirstLogged) { piuFirstLogged = true; Debug.Log($"[OpenZ] L10 penguin piu (kit l10_penguin_piu): first call of the match by {why}: penguin {a.idx}, clip {PiuNames[clip]}; caps {PiuPerMinute} a minute, {PiuMinGap:0} s apart, {PiuSameBird:0} s per bird"); }
            return true;
        }

        /// <summary>Calls inside the last `span` seconds (up to `now`, inclusive), from the last 16 call times.</summary>
        int PiuInLast(float now, float span)
        {
            int n = 0, have = Mathf.Min(piuTimesN, piuTimes.Length);
            for (int i = 0; i < have; i++) if (now - piuTimes[i] < span) n++;
            return n;
        }

        /// <summary>A clip that is none of the last three (two left of five), at random.</summary>
        int PiuPickClip()
        {
            int free = 0;
            for (int c = 0; c < PiuClips; c++) if (c != piuRecent[0] && c != piuRecent[1] && c != piuRecent[2]) free++;
            int k = piuRng.Next(Mathf.Max(1, free));
            for (int c = 0; c < PiuClips; c++)
            {
                if (c == piuRecent[0] || c == piuRecent[1] || c == piuRecent[2]) continue;
                if (k-- == 0) return c;
            }
            return 0;
        }

        // ------------------------------------------------------------------ checks only
                                                                                                                                              
                                                                                                                                            
                                                                                                                                      
                                                                                           
        void PiuPinPointer()
        {
            var m = Mouse.current; if (m == null || OzFpsView.On) { PiuAimX = PiuAimY = -1f; PiuPinResting = false; return; }
            float now = Time.unscaledTime; Rect box; float depth;
            // Fix round after exe 17: rest after ANY finished attempt. In a tight colony the box centre of the pinned bird can lie inside a
            // nearer bird's box; the hover then (rightly, as for a real pointer) takes the nearer bird, and the old test (hovered == pinned)
            // never rested: the pointer stayed on a finished hover (the likely reason exe 17 made only 14 attempts in 72 s, not one every ~1.8 s).
            if (piuPin >= 0 && piuHover >= 0 && piuHoverDone) { piuPin = -1; piuPinRest = now + 1.5f; }
            PiuPinResting = now < piuPinRest;
            if (PiuPinResting)
            {
                // fix round: PiuAimX / Y keep the last aimed place while resting (exe 17 read -1 here at 0.8 s, right after the first call)
                try { InputState.Change(m.position, new Vector2(Screen.width * 0.99f, Screen.height * 0.5f)); } catch (System.Exception e) { PiuProofPin = false; Debug.LogWarning("[OpenZ] L10 penguin piu: proof pin stopped: " + e.Message); }
                return;
            }
            bool keep = piuPin >= 0 && piuPin < all.Count && PiuCalm(all[piuPin]) && piuBirdAt[piuPin] < now - PiuSameBird && PiuBox(all[piuPin], out box, out depth)
                        && box.center.x > 0f && box.center.x < Screen.width && box.center.y > 0f && box.center.y < Screen.height;
            if (!keep)
            {
                piuPin = -1; float best = float.MaxValue; var mid = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                for (int pass = 0; pass < 2 && piuPin < 0; pass++)
                    for (int i = 0; i < all.Count; i++)
                    {
                        var a = all[i];
                        if (!PiuCalm(a) || (pass == 0 && now - piuBirdAt[i] < PiuSameBird) || !PiuBox(a, out box, out depth)) continue;
                        if (box.center.x < 0f || box.center.x > Screen.width || box.center.y < 0f || box.center.y > Screen.height) continue;
                        float d = (box.center - mid).sqrMagnitude; if (d < best) { best = d; piuPin = i; }
                    }
            }
            if (piuPin < 0 || !PiuBox(all[piuPin], out box, out depth)) { PiuAimX = PiuAimY = -1f; return; }
            PiuPinBird = piuPin;
            PiuAimX = box.center.x / Mathf.Max(1, Screen.width); PiuAimY = box.center.y / Mathf.Max(1, Screen.height);
            try { InputState.Change(m.position, box.center); } catch (System.Exception e) { PiuProofPin = false; Debug.LogWarning("[OpenZ] L10 penguin piu: proof pin stopped: " + e.Message); }
        }

        public static string PenguinPiuStatus() =>
            $"[L10 penguin piu] calls {PiuCalls} (hover {PiuHoverCalls}, zoom {PiuZoomCalls}), most in 60 s {PiuMaxInMinute}; refused: minute cap {PiuRefusedMinute}, 6 s gap {PiuRefusedGap}, same bird {PiuRefusedBird}, not calm {PiuRefusedNotCalm}; dropped {PiuDropped}; last bird {PiuLastBird} clip {PiuLastClip}; clips {PiuClipSeq}, same clip twice {PiuSameClipRepeats}, shortest gap {PiuMinGapSeen:0.0} s; hover bird {PiuHoverBird}, turned {PiuTurned}; pin bird {PiuPinBird}, on it {PiuPinHits}, on another {PiuPinOther}";
    }
}

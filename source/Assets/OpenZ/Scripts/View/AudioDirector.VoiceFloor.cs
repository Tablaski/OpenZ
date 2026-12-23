using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                              
       
                                                                                                          
                                                                                                                           
                                                                                                       
                                                                                 
                                                                                                                      
                                                                                                                   
                                                                                    
                                                                                                                                             
                                                                                                                                              
                                                                                                                                             
                                                                                                                                             
                                                                                                                                          
                                                                                                                                             
                                                                                  
                                                                                                                                     
                                                                                                                               
                                                                                                                                            
                                                                                                                                 
                                                                                                                                          
                                                                                                                                             
                                                                                                                                          
                                                                                                                                          
                                                               
       
                                                                                                                                           
                                                                                                                                                
                                                                                                                                              
                                                                                                                                 
                                                                                                                                                
                                                                                                                                              
                                                                                                                                          
                                                                                   
                  
    public partial class AudioDirector
    {
        // ================================================================================================================ the floor
        /// <summary>Checks: robot lines that waited, started after waiting, skipped; lines PlayVoice refused; Rachel lines that waited.</summary>
        public static int FloorHeld, FloorReleased, FloorSkipped, FloorGuardBlocked, FloorRachelWaited;
        bool floorRelease, pendingBypass;
        float pendingAlanWait = 1f; int pendingAlanRank;
        SoundEventDef floorRachelHead;
        float floorScanAt;
        AudioSource floorCaAlan, floorCaRachel;

        /// <summary>UpdateChannels, once a frame: the director's three channels, the registered briefing / cutscene voices and CombatAudio's
        /// own two voice sources (they speak only when nothing routes here) go to the floor, which follows who is audible; then the radar
        /// pair and the pause lines in Rachel's queue are looked after.</summary>
        void VoiceFloorTick(float now)
        {
            if (alanMain != null) OzVoiceFloor.Sample(alanMain.src, "alan_main", alanMain.def != null ? alanMain.def.id : null);
            if (alanAlert != null) OzVoiceFloor.Sample(alanAlert.src, "alan_alert", alanAlert.def != null ? alanAlert.def.id : null);
            if (rachel != null) OzVoiceFloor.Sample(rachel.src, "rachel", rachel.def != null ? rachel.def.id : null);
            for (int i = 0; i < externalVoices.Count; i++) if (externalVoices[i]) OzVoiceFloor.SampleExternal(externalVoices[i]);   // fix round 2: each under its own name
            if (now >= floorScanAt)
            {
                floorScanAt = now + 1f;
                var ca = CA;
                if (ca && (!floorCaAlan || !floorCaRachel))
                {
                    var a = ca.transform.Find("VoiceAlan"); var r = ca.transform.Find("VoiceRachel");      // CombatAudio.VoiceSource (made on its first line)
                    if (a) floorCaAlan = a.GetComponent<AudioSource>(); if (r) floorCaRachel = r.GetComponent<AudioSource>();
                }
            }
            if (floorCaAlan) OzVoiceFloor.Sample(floorCaAlan, "combat_alan", null);
            if (floorCaRachel) OzVoiceFloor.Sample(floorCaRachel, "combat_rachel", null);
            OzVoiceFloor.Tick(now);
            if (rachelQueue.Count == 0 || (rachel != null && rachel.busy && rachel.src && rachel.src.isPlaying)) rachelGapFrom = -1f;   // fix round 4: no line of hers in the gap now
            RadarPairTick(now);
            PauseLinesTick();
        }

                                                                                                                                            
                                                                                       
        void PauseLinesTick()
        {
            for (int i = rachelQueue.Count - 1; i >= 0; i--)
            {
                var id = rachelQueue[i].d.id;
                if ((id == "ann_game_paused" && !lastPaused) || (id == "ann_game_resumed" && lastPaused))
                {
                    rachelQueue.RemoveAt(i);
                    OzSoundLog.Add("dir", id, null, "dropped (the game was " + (lastPaused ? "paused" : "resumed") + " again before it could start)");
                }
            }
        }

        /// <summary>A robot line must wait now: a voice is audible (or held by the pause), a briefing / cutscene voice speaks, Rachel has a
        /// line waiting, or a hero exchange keeps the floor for Brad's answer.</summary>
        bool RobotFloorBusy() => OzVoiceFloor.AnyAudible() || OzVoiceFloor.ExternalBusy() || rachelQueue.Count > 0 || Time.unscaledTime < hvExchangeUntil;

        /// <summary>A waiting robot line may start now: nothing audible for GapSec, no briefing voice, Rachel's queue empty, no exchange open.</summary>
        bool RobotFloorFree(float now) => !OzVoiceFloor.Busy(now) && rachelQueue.Count == 0 && now >= hvExchangeUntil;

                                                                                                                                               
        bool RobotLineWouldWait() => !floorRelease && !sweeping && !forceAll && RobotFloorBusy();

                                                                                                                                            
                                                                                                                                             
                                                                                                                                             
                                                                                                                                             
                                                                                                                                             
                                                                                                                                            
                                                                                                                                               
                                                                                                                         
        bool QuietLineFloorFree() => RobotFloorFree(Time.unscaledTime);

                                                                                                                    
                                                                                                                                                
                                                                                                                                           
                               
                                                                                                                                             
                                                                                                                                            
                                                                                                                                                
                                                                                                                                                                      
                                                                                                                                  
                                           
                                                                                                                                               
                                                                                                                                    
                                                                                                                                      
                                                                                                                                               
                                                                                                                                                  
                                                                 
                                                                                                                                               
                                                                                                                                              
                                                                                                                                  
                                             
        bool RobotLineWouldDrop(string id, SoundEventDef d)
        {
            if (d == null) return false;
            float now = Time.unscaledTime;
            bool main = d.channel == "alan_main";
            bool held = OzShuttleVoiceGate.IsShuttleLine(id) && (RachelPlayingNow || ShuttleGate.ShuttleMustWait(now));   // = SayImpl's hold test after its gate Tick (read only here)
            if (!held && main && (AlanMainPlaying || now < alanMainUntil + AlanMainGap)) return true;                                         
            if (floorRelease || sweeping || forceAll) return false;                                   // the floor is off (coverage sweeps, proofs)
            float slack = FloorSlack, floor = FloorFreeAt(now), from = now;                           // from: when the line meets the floor
            if (held)
            {
                int n = rachelQueue.Count; float left = OzVoiceFloor.LeftOn("rachel");
                from = n > 0 ? floor                                                                  // let go 0.3 s after her last waiting line (it ends the floor's line-up)
                     : left >= 0f ? now + left + OzShuttleVoiceGate.GapSec                            // 0.3 s after the line she speaks
                     : Mathf.Max(now, now - OzVoiceFloor.QuietFor(now) + OzShuttleVoiceGate.GapSec);  // she just ended
                if (from + slack - now > OzShuttleVoiceGate.ShuttleHoldMaxSec + n * OzVoiceFloor.GapSec) return true;   // held too long behind Rachel (ShuttleRound3Tick)
                float am = OzVoiceFloor.LeftOn("alan_main");
                if (main && am >= 0f && now + am + slack > from) return true;                        // let go into a line on Alan's main channel: robot line gap
            }
            else if (!RobotFloorBusy()) return false;                                                 // the floor is free: said now
            int rank = d.channel == "alan_end" ? 2 : d.channel == "alan_alert" ? 1 : 0;
            bool promo = id == "vo_promoted";
            float wait = promo ? PromoWait : rank == 2 ? OzVoiceFloor.EndLineWait : rank == 1 ? OzVoiceFloor.RobotCallWait : OzVoiceFloor.UnitReplyWait;   // VoiceFloorHoldsRobotLine's waits
            float t = floor;                                                                          // the floor's end for this line
            if (!promo && pendingPromo != null && Mathf.Max(t, now) <= pendingPromoAt + PromoWait + slack)
                t = Mathf.Max(t, now) + LongestTake(Def(pendingPromo), pendingPromoFilter) + OzVoiceFloor.GapSec;   // the promotion's slot goes first (TickPendingAlan)
            if (!promo && pendingAlan != null && pendingAlan != id)
            {   // the one pending robot line: it starts when the floor is free within its own wait
                float s = Mathf.Max(t, now); bool goes = s <= pendingAlanAt + pendingAlanWait + slack;
                if (!held) { if (rank < pendingAlanRank) return true; }                              // a more important line waits: this one is skipped at once (else it replaces it)
                else if (goes && s <= from + slack)
                {   // it starts before the held line is let go
                    if (main && pendingAlanRank == 0) return true;                                    // on Alan's main channel: robot line gap
                    t = s + LongestTake(Def(pendingAlan), pendingAlanFilter) + OzVoiceFloor.GapSec;
                }
                else if (goes && rank < pendingAlanRank) return true;                                // still waiting, more important: this one is skipped
            }
            else if (!promo && pendingAlan != null && pendingAlan == id) from = Mathf.Min(from, pendingAlanAt);                                                                   
            return t + slack > from + wait;                                                           // free by then: said (at once, or after waiting); else skipped
        }

                                                                                                                                            
                                                                                                                                           
                                                                                                                
        static float FloorSlack => Mathf.Clamp(3.5f * Time.unscaledDeltaTime, 0.05f, 0.25f);

        bool AlanMainPlaying => alanMain != null && alanMain.busy && alanMain.src && alanMain.src.isPlaying;

                                                                                                                                             
                                                                                                                                               
                                                                                                                                              
                                                                                                                                    
                                                                                                                     
        float FloorFreeAt(float now)
        {
            float left = OzVoiceFloor.LongestLeft();
            if (float.IsPositiveInfinity(left) || OzVoiceFloor.ExternalBusy()) return float.PositiveInfinity;
            float t = Mathf.Max((left >= 0f ? now + left : now - OzVoiceFloor.QuietFor(now)) + OzVoiceFloor.GapSec, hvExchangeUntil);
            if (rachelQueue.Count > 0) t = Mathf.Max(t, now);                                        // fix round 4: was counted from a time already past
            for (int i = 0; i < rachelQueue.Count; i++) t += LongestTake(rachelQueue[i].d, rachelQueue[i].f) + OzVoiceFloor.GapSec;
            return t;
        }

                                                                                                                                                      
                                                                                                                                          
                                                                                                                                              
                                                                                                                                                
                                                                                                                                             
                                                                                                                                            
                                                                                                                    
        void VoiceFloorGateTick() => ShuttleGate.RachelNextFirst = !sweeping && !forceAll && rachelQueue.Count > 0;

        /// <summary>Fix round 4: the real time from which Rachel's head line has waited in the floor's gap after a voice (nothing audible,
        /// less than GapSec since the last voice); -1 = not waiting there.</summary>
        float rachelGapFrom = -1f;

                                                                                                                                           
                                                                                                                                      
                                                                                                                                             
                                                                                                                                               
        void RachelGapDone(float now)
        {
            if (rachelGapFrom >= 0f && ShuttleGate.HeldId != null)
                ShuttleGate.ExtendHold(Mathf.Min(OzVoiceFloor.GapSec, now - Mathf.Max(rachelGapFrom, ShuttleGate.HeldAt)));
            rachelGapFrom = -1f;
        }

        /// <summary>Fix round 4, checks (the 1.4 Play check's scan for voices on sources the floor does not know): the clip names of every
        /// event on a voice channel (rachel, alan_main, alan_alert, alan_end) in the sound table, loaded or not.</summary>
        public static System.Collections.Generic.HashSet<string> VoiceClipNames()
        {
            var o = new System.Collections.Generic.HashSet<string>();
            if (!I) return o;
            foreach (var d in I.defs.Values)
            {
                if (d == null || (d.channel != "rachel" && d.channel != "alan_main" && d.channel != "alan_alert" && d.channel != "alan_end")) continue;
                if (d.loaded != null) foreach (var c in d.loaded) if (c) o.Add(c.name);
                if (d.clips != null) foreach (var c in d.clips) if (c != null && !string.IsNullOrEmpty(c.res)) o.Add(c.res.Substring(c.res.LastIndexOf('/') + 1));
            }
            return o;
        }

        /// <summary>Fix round 3: the longest take of event `d` its line filter `f` lets Pick play (every take when the filter matches none, as
        /// Pick), at its slowest pitch, in seconds; 0 = no take loaded (PlayVoice then plays nothing).</summary>
        static float LongestTake(SoundEventDef d, string f)
        {
            if (d == null || d.loaded == null) return 0f;
            float pitch = Mathf.Max(0.05f, Mathf.Abs(d.pitchMul * (1f - Mathf.Max(0f, d.pitchVar)))), all = 0f, match = -1f;
            for (int i = 0; i < d.loaded.Count; i++)
            {
                var c = d.loaded[i]; if (!c) continue;
                float len = c.length / pitch; all = Mathf.Max(all, len);
                if (!string.IsNullOrEmpty(f) && d.lines != null && i < d.lines.Count && LineMatch(d.lines[i], f)) match = Mathf.Max(match, len);
            }
            return match >= 0f ? match : all;
        }

        /// <summary>Checks: the no-way / lava gate's quiet test now (NoWayQuiet: the speaking channels, the shuttle landing line, the
        /// promotion slot and the floor).</summary>
        public static bool QuietLineMayGoNow => I && I.NoWayQuiet();
        /// <summary>Checks: Rachel's waiting lines.</summary>
        public static int RachelWaiting => I ? I.rachelQueue.Count : 0;
        /// <summary>Checks (fix round 4): the robot line waiting in the pending slot (null = none).</summary>
        public static string RobotLineWaiting => I ? I.pendingAlan : null;

        string FloorWhy(float now)
        {
            if (OzVoiceFloor.AnyHeld()) return "a voice line the pause holds goes on after it";
            if (rachel != null && rachel.src && OzVoiceFloor.Audible(rachel.src)) return "the announcer speaks";
            if ((alanMain != null && OzVoiceFloor.Audible(alanMain.src)) || (alanAlert != null && OzVoiceFloor.Audible(alanAlert.src))) return "a robot line speaks";
            if (OzVoiceFloor.ExternalBusy() || OzVoiceFloor.AnyAudible()) return "a briefing / cutscene voice speaks";
            if (now < hvExchangeUntil) return "Brad answers Alan first";
            if (rachelQueue.Count > 0) return "the announcer's next line goes first";
            return "0.3 s after a voice line";
        }

        /// <summary>SayImpl, just before a robot line plays: true = it waits (or was skipped) instead of starting over another voice.</summary>
        bool VoiceFloorHoldsRobotLine(string id, string filter, SoundEventDef d)
        {
            if (floorRelease || sweeping || forceAll || d == null) return false;
            if (!RobotFloorBusy()) return false;
            float now = Time.unscaledTime;
            if (id == "vo_promoted")
            {   // bundle_main_I: the promotion line has its own slot (PromoWait s); it waits for the floor there as it waits for Alan
                if (pendingPromo != id) { pendingPromo = id; pendingPromoFilter = filter; pendingPromoAt = now; FloorHeld++; OzSoundLog.Add("dir", id, null, "waits (" + FloorWhy(now) + ")"); }
                return true;
            }
            bool end = d.channel == "alan_end", call = d.channel == "alan_alert";
            int rank = end ? 2 : call ? 1 : 0;
            if (pendingAlan != null)
            {
                if (pendingAlan == id && pendingAlanFilter == filter) return true;                                                                             
                if (rank < pendingAlanRank) { FloorSkipped++; OzSoundLog.Add("dir", id, null, "skipped (a more important robot line waits for the floor)"); return true; }
                FloorSkipped++; OzSoundLog.Add("dir", pendingAlan, null, "skipped (a newer robot line waits for the floor)");
            }
            pendingAlan = id; pendingAlanFilter = filter; pendingAlanAt = now; pendingAlanRank = rank; pendingBypass = shuttleReleasing;
            pendingAlanWait = end ? OzVoiceFloor.EndLineWait : call ? OzVoiceFloor.RobotCallWait : OzVoiceFloor.UnitReplyWait;
            FloorHeld++; OzVoiceFloor.NoteWait(id, now, pendingAlanWait); OzSoundLog.Add("dir", id, null, "waits (" + FloorWhy(now) + ")");
            return true;
        }

        /// <summary>TickPendingAlan: true = the waiting robot line stays waiting (or was skipped now); false = it may start.</summary>
        bool VoiceFloorPendingWaits()
        {
            float now = Time.unscaledTime;
            if (now - pendingAlanAt > pendingAlanWait)
            {
                FloorSkipped++; OzSoundLog.Add("dir", pendingAlan, null, "skipped (waited " + pendingAlanWait.ToString("0.0") + " s: another voice spoke)");
                pendingAlan = null; return true;
            }
            return !RobotFloorFree(now);
        }

                                                                                                                                                 
        void VoiceFloorRelease(string id, string f)
        {
            FloorReleased++;
            float t0 = Time.unscaledTime;
            bool keep = shuttleReleasing; shuttleReleasing = pendingBypass; floorRelease = true;
            try { SayImpl(id, f); } finally { floorRelease = false; shuttleReleasing = keep; pendingBypass = false; }
            if (lastLine.TryGetValue(id, out var lt) && lt >= t0) OzVoiceFloor.NoteRelease(id, t0);       // it really started (the Play check measures it)
        }

        /// <summary>The promotion line's slot may go: Alan is free and the floor too (TickPendingAlan).</summary>
        bool PromoFloorFree => RobotFloorFree(Time.unscaledTime);

        /// <summary>The briefing / cutscene flag alone (ExternalVoiceBusy without an audible source: Zod's preroll, a stuck flag) holds a
        /// Rachel line at most this long, as before (UpdateChannels' 12 s); an audible voice holds her as long as it speaks.</summary>
        public const float ExternalFlagWaitMax = 12f;

                                                                                                                                              
                                                                                                                                               
                                              
        bool VoiceFloorHoldsRachel(float now, SoundEventDef head, float askedAt)
        {
            if (sweeping || forceAll) return false;
            bool busy = OzVoiceFloor.QuietFor(now) < OzVoiceFloor.GapSec                                // a voice audible (or held), or ended less than GapSec ago
                        || (OzVoiceFloor.ExternalBusy() && now - askedAt < ExternalFlagWaitMax)
                        || now < hvExchangeUntil;                                                        // one exchange: Alan's boarding line, then Brad's answer
            if (!busy) { floorRachelHead = null; RachelGapDone(now); return false; }
            if (head != null && floorRachelHead != head) { floorRachelHead = head; FloorRachelWaited++; OzSoundLog.Add("dir", head.id, null, "waits (" + FloorWhy(now) + ")"); }
            if (rachelGapFrom < 0f && !OzVoiceFloor.AnyAudible() && !OzVoiceFloor.ExternalBusy() && now >= hvExchangeUntil) rachelGapFrom = now;   // fix round 4: held by the gap alone
            return true;
        }

        /// <summary>PlayVoice: the safety net for every path: no line starts while another voice line is audible (or held by the pause) on a
        /// known source (true = refused). The coverage sweeps and the proofs that pick a clip (forcePick) play their lines one by one themselves.</summary>
        bool VoiceFloorGuard(SoundEventDef d, Voice ch)
        {
            if (sweeping || forceAll || forcePick >= 0) return false;
            if (!OzVoiceFloor.AnyAudible()) return false;
            FloorGuardBlocked++;
            OzSoundLog.Add("VO", d.id, null, "DROP voice floor (" + FloorWhy(Time.unscaledTime) + ")", 0f);
            return true;
        }

                                                                                                                                            
                                                                                                                                           
                                                                                 
        void QueueSortStable()
        {
            int stop = RadarPairPinnedHead ? 1 : 0;
            for (int i = rachelQueue.Count - 1; i > stop && rachelQueue[i].d.rank < rachelQueue[i - 1].d.rank; i--)
            { var tmp = rachelQueue[i]; rachelQueue[i] = rachelQueue[i - 1]; rachelQueue[i - 1] = tmp; }
        }

                                                                                                                                               
                                                                                                                                  
        void QueueTrim()
        {
            while (rachelQueue.Count > 3 + (RadarPairQueued() ? 1 : 0))
            {
                var x = rachelQueue[rachelQueue.Count - 1]; rachelQueue.RemoveAt(rachelQueue.Count - 1);
                if (x.d.id == RadarLostLine) { RadarLostNot++; RadarLostWhy = "Rachel's queue was full"; OzSoundLog.Add("dir", RadarLostLine, null, "not said: Rachel's queue was full (3 lines of a higher priority wait)"); }
            }
        }

        // ================================================================================================================ the hero exchange
        /// <summary>Fix round 1: Brad's answer keeps the floor until this real time (Alan's boarding line + HeroAnswerGap + its own wait), so
        /// neither Rachel nor another robot line takes the gap between the two halves of one exchange; -1 = no exchange open.</summary>
        float hvExchangeUntil = -1f;
        float hvAnswerSince = -1f; bool hvAnswerWaiting;

                                                                                                                                                 
                                                                                                                                           
                                                                                                                                           
                                                                                                                                     
        readonly System.Collections.Generic.HashSet<string> floorWatchKeys = new System.Collections.Generic.HashSet<string>();

                                                                                                                                             
                                                                                                                                     
        bool FloorWatch(string id, string line, float t0, System.Action started, System.Action skipped = null)
        {
            string f = "=" + line;
            if (line == null || pendingAlan != id || pendingAlanFilter != f) return false;
            string key = id + "|" + line;
            if (!floorWatchKeys.Add(key)) return true;                                                                                             
            StartCoroutine(FloorWatchRun(id, line, f, t0, key, started, skipped));
            return true;
        }

        System.Collections.IEnumerator FloorWatchRun(string id, string line, string f, float t0, string key, System.Action started, System.Action skipped)
        {
            while (pendingAlan == id && pendingAlanFilter == f) yield return null;
            floorWatchKeys.Remove(key);
            if (lastLine.TryGetValue(id, out var lt) && lt >= t0 && ChannelPlays(id, line)) started?.Invoke(); else skipped?.Invoke();
        }

        /// <summary>Alan's main or call-out channel plays event `id`, take `line`, now.</summary>
        bool ChannelPlays(string id, string line)
        {
            foreach (var ch in new[] { alanMain, alanAlert })
            {
                if (ch == null || !ch.busy || !ch.src || !ch.src.isPlaying || ch.def == null || ch.def.id != id) continue;
                var d = ch.def;
                if (d.lines != null && d.lastIdx >= 0 && d.lastIdx < d.lines.Count && d.lines[d.lastIdx] == line) return true;
            }
            return false;
        }

        /// <summary>HvSay: the hero line waits for the floor: when it really starts it is counted (HvStarted: the no-repeat bag moves on) and
        /// `started` runs (HvBoarded: Brad's answer is scheduled from that start). Skipped or replaced: nothing.</summary>
        void HvWatchWaiting(string id, string line, int cat, float t0, System.Action started) =>
            FloorWatch(id, line, t0, () => { HvStarted(id, line, cat); started?.Invoke(); });

        /// <summary>EzOutTry (Voice/AudioDirector.EvilZod.cs): his out line waits for the floor: no retry while it waits; counted when it
        /// starts; its retries (every EzOutRetry s up to EzOutWait s) go on only when it was skipped.</summary>
        bool EzOutWaits(ZObject a, float waited, float t0) =>
            FloorWatch(EzSelectId, EzOutLine, t0, () => { EzOutSaid++; OzSoundLog.Add("VO", EzSelectId, EzOutLine, "EVILZOD OUT (DV165), after waiting for the floor"); },
                       () => { if (waited + EzOutRetry <= EzOutWait) Schedule(EzOutRetry, () => EzOutTry(a, waited + EzOutRetry)); });

        /// <summary>KillQuip (Voice/AudioDirector.KillLines.cs): the quip waits for the floor: when it starts, the lines KillQuip runs for a
        /// quip said (unchanged: the bag takes the line, so the next kill gets the next one); skipped: not said.</summary>
        bool KillQuipWaits(string line) =>
            FloorWatch(KillQuipEvent, line, Time.unscaledTime,
                       () => { QuipSaid++; quipBag.Take(line); if (line == SmokinLine) Smokins++; QuipLines.Add(line); if (QuipLines.Count > 32) QuipLines.RemoveAt(0); },
                       () => QuipNotSaid++);

        /// <summary>RvSay (Voice/AudioDirector.RepairLines.cs): the repair line waits for the floor: true = it waits (nobody asks again); when
        /// it starts, the lines RvSay runs for a line that started (unchanged). false = not waiting (as before).</summary>
        bool RvSayWaits(ZObject u, string id, string line, float t0) =>
            FloorWatch(id, line, t0, () =>
            {
                OzRepairLines.Commit(line);
                RepairLastEvent = id; RepairLastLine = line; RepairLastUnit = u != null ? u.Id : -1; RepairLastAt = Time.unscaledTime;
                RepairLastClip = alanMain.src && alanMain.src.clip ? alanMain.src.clip.name : null;
                if (unitVoicesLog && rvFirst.Add(id))
                    Debug.Log($"[repair_lines] first {id}: \"{line}\" (playing after waiting for the voice floor, {(u != null ? u.Type + "#" + u.Id : "?")}; {RvLines(id).Count} lines in the pool)");
            });

        /// <summary>HvBoarded, once Alan's boarding line started (at once, or after it waited for the floor): the lines that were in
        /// HvBoarded (Voice/AudioDirector.HeroVoices.cs:164-169), unchanged, plus the floor kept for Brad's answer.</summary>
        void HvBoardAnswer(bool bradAnswers, string answerId)
        {
            hvBoardSaid = true; hvExchangeLeft = Mathf.Max(0f, alanMainClipLeft());
            if (bradAnswers && UnityEngine.Random.value < HeroAnswerChance)
            {
                float wait = (alanMainClipLeft() + HeroAnswerGap) * Mathf.Max(0.01f, Time.timeScale);   // Schedule runs on game time
                Schedule(wait, () => HvAnswer(answerId));
                hvExchangeLeft += HeroAnswerGap + HeroAnswerLen;
                hvExchangeUntil = Time.unscaledTime + alanMainClipLeft() + HeroAnswerGap + OzVoiceFloor.UnitReplyWait + 0.1f;
            }
        }

        /// <summary>HvAnswer: the floor is taken (a voice audible or held, a briefing voice, or a voice ended under GapSec ago).</summary>
        bool HvAnswerMustWait() => !sweeping && !forceAll && OzVoiceFloor.Busy(Time.unscaledTime);

                                                                                                                                            
                                                                                                     
        bool HvAnswerWaits(string id)
        {
            if (sweeping || forceAll) return false;
            float now = Time.unscaledTime;
            if (hvAnswerSince < 0f) { hvAnswerSince = now; FloorHeld++; OzVoiceFloor.NoteWait(id, now, OzVoiceFloor.UnitReplyWait); OzSoundLog.Add("dir", id, null, "waits (" + FloorWhy(now) + ")"); }
            if (now - hvAnswerSince > OzVoiceFloor.UnitReplyWait) { hvAnswerSince = -1f; FloorSkipped++; return false; }
            if (!hvAnswerWaiting) { hvAnswerWaiting = true; StartCoroutine(HvAnswerLater(id)); }
            return true;
        }

        System.Collections.IEnumerator HvAnswerLater(string id)
        {
            while (true)
            {
                yield return null;
                float now = Time.unscaledTime;
                if (hvAnswerSince < 0f) { hvAnswerWaiting = false; yield break; }
                if (now - hvAnswerSince > OzVoiceFloor.UnitReplyWait)
                {
                    hvAnswerWaiting = false; hvAnswerSince = -1f; hvExchangeUntil = -1f; FloorSkipped++;
                    OzSoundLog.Add("dir", id, null, "skipped (waited " + OzVoiceFloor.UnitReplyWait.ToString("0.0") + " s: another voice spoke)");
                    yield break;
                }
                if (!AlanBusy && !ShuttleRachelLanding && !OzVoiceFloor.Busy(now)) { hvAnswerWaiting = false; HvAnswer(id); yield break; }
            }
        }

        /// <summary>HvAnswer, once the answer started (played) or was given up: the exchange no longer keeps the floor (a waiting
        /// HvAnswerLater sees hvAnswerSince -1 and ends).</summary>
        void HvExchangeDone(string id, bool played)
        {
            hvExchangeUntil = -1f;
            if (played && hvAnswerSince >= 0f) { FloorReleased++; OzVoiceFloor.NoteRelease(id, Time.unscaledTime); OzSoundLog.Add("dir", id, null, "said after waiting for the floor"); }
            hvAnswerSince = -1f;
        }

        // ================================================================================================================ radar lost
        public const string RadarLostLine = "ann_radar_lost", TerritoryLostLine = "ann_territory_lost";
                                                                                                                                           
                                                                                                                                              
                                                                                                                                                 
        public const float RadarLostAlone = 2.6f;
                                                                                                                                           
                                                                                                                              
        public const float RadarPairWindow = 8f;
                                                                                                                                                         
        public const float TerritoryPairWindow = 12f;
                                                                                                                                                             
        public static int RadarLostPaired, RadarLostAloneQueued, RadarLostNot, RadarLostPinned;
        public static string RadarLostWhy = "none yet";
        float radarLostUntil = -1f, territoryLostQueuedAt = -100f, radarPinnedAt = -1f;
        bool radarLostLone;

        bool TerritoryLostSpeaking => rachel != null && rachel.busy && rachel.src && rachel.src.isPlaying && rachel.def != null && rachel.def.id == TerritoryLostLine;

                                                                                                                                          
        bool RadarPairPinnedHead => radarPinnedAt >= 0f && rachelQueue.Count > 0 && rachelQueue[0].d.id == RadarLostLine;

                                                                                                                                              
                                                                                                                
        bool RadarPairKeeps(SoundEventDef d, float now) => d != null && d.id == RadarLostLine && radarPinnedAt >= 0f && now - radarPinnedAt <= RadarPairWindow;

                                                                                                                       
        bool RadarPairQueued()
        {
            for (int i = 1; i < rachelQueue.Count; i++) if (rachelQueue[i].d.id == RadarLostLine && rachelQueue[i - 1].d.id == TerritoryLostLine) return true;
            return false;
        }

                                                                                                                                          
                                                                                                                                             
                                                                                          
        void RadarPairTick(float now)
        {
            if (radarPinnedAt >= 0f)
            {
                bool still = false; for (int i = 0; i < rachelQueue.Count; i++) if (rachelQueue[i].d.id == RadarLostLine) { still = true; break; }
                if (!still) radarPinnedAt = -1f;                                                    // said (or dropped): the pair is over
            }
            if (radarPinnedAt >= 0f || !TerritoryLostSpeaking) return;
            for (int i = 0; i < rachelQueue.Count; i++)
            {
                if (rachelQueue[i].d.id != RadarLostLine) continue;
                var q = rachelQueue[i]; q.t = now; rachelQueue.RemoveAt(i); rachelQueue.Insert(0, q);
                radarPinnedAt = now; RadarLostPinned++;
                AlertGate.PairNext(RadarLostLine, RadarPairWindow);
                OzSoundLog.Add("dir", RadarLostLine, null, "next: right after Territory lost. (held at the head of the queue)");
                return;
            }
        }

                                                                                                                                         
        void RadarLostAsk(ZEvent e)
        {
            bool due = OzRadarTruth.RadarLostTrue(W, e.objId, Player, OzRadarLine.Rule, out string why);
            RadarLostWhy = why;
            OzSoundLog.Add("dir", RadarLostLine, null, (due ? "due: " : "not said: ") + why);
            Debug.Log($"[OpenZ] radar lost line: {(due ? "due" : "none")} (flag {e.objId}: {why})");
            if (!due) { RadarLostNot++; return; }
            AlertGate.PairNext(TerritoryLostLine, TerritoryPairWindow);                                                                                                 
            radarLostUntil = Time.time + RadarLostAlone + 0.5f;
            if (Time.time - territoryLostQueuedAt < 0.05f || TerritoryLostSpeaking) { RadarLostQueue(true); return; }                                        
            Schedule(RadarLostAlone, () => { if (radarLostUntil > 0f) RadarLostQueue(false); });
        }

                                                                                                                                             
                                                                                    
        void RadarLostAfter(string id)
        {
            if (id != TerritoryLostLine) return;
            territoryLostQueuedAt = Time.time;
            if (radarLostUntil > 0f && Time.time <= radarLostUntil) { RadarLostQueue(true); return; }
            if (!radarLostLone) return;
            int tl = -1, rl = -1;
            for (int i = 0; i < rachelQueue.Count; i++) { if (rachelQueue[i].d.id == TerritoryLostLine) tl = i; else if (rachelQueue[i].d.id == RadarLostLine && rl < 0) rl = i; }
            if (tl < 0 || rl < 0 || tl < rl || (rl == 0 && RadarPairPinnedHead)) return;
            var t = rachelQueue[tl]; rachelQueue.RemoveAt(tl); rachelQueue.Insert(rl, t);
            radarLostLone = false; RadarLostAloneQueued--; RadarLostPaired++;
            AlertGate.PairNext(RadarLostLine, RadarPairWindow);
            OzSoundLog.Add("dir", RadarLostLine, null, "paired: a late Territory lost. goes in front of it");
        }

        void RadarLostQueue(bool paired)
        {
            radarLostUntil = -1f;
            OzRadarLine.Rule.Observe(W);
            if (OzRadarLine.Rule.Covered(Player))
            {   // the picture came back meanwhile (a radar retaken): nothing is lost
                RadarLostNot++; RadarLostWhy = "a radar of ours stands again"; OzSoundLog.Add("dir", RadarLostLine, null, "not said: a radar of ours stands again"); return;
            }
            AlertGate.PairNext(RadarLostLine, RadarPairWindow);
            bool queued = AnnounceImpl(RadarLostLine);
            radarLostLone = queued && !paired;
            if (paired) RadarLostPaired++; else RadarLostAloneQueued++;
            OzSoundLog.Add("dir", RadarLostLine, null, (queued ? "queued " : "not queued (its own rules: kind gap, cooldown, chatter) ") + (paired ? "right after Territory lost." : "alone (no Territory lost. came)"));
        }
    }
}

using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                                                                                                                                   
                                                                                                                                      
                                                                                                                                         
                                                                                                                                    
                                                                                                                                          
                                                                                                                                    
                                                                                                          
                                                                                                                                  
                                                                                                                                   
                                                                                                                                       
                                                                                                                             
                                                                                                                                
                                                                                                                                  
                                                                                                                                  
                                                                                                                          
                                                                                                                           
                                                                                                                                   
    public partial class AudioDirector
    {
        /// <summary>Play checks: hero lines started (select, move, attack, board, answers).</summary>
        public static int HeroLinesSaid;
        public static readonly int[] HeroLinesBy = new int[8];   // DV161: 5 dash, 6 kill, 7 low health (Voice/AudioDirector.EvilZod.cs)
        /// <summary>The chance that Brad answers Alan's boarding line.</summary>
        public static float HeroAnswerChance = 0.8f;
        /// <summary>Seconds between the end of Alan's boarding line and Brad's answer.</summary>
        public static float HeroAnswerGap = 0.2f;

        static readonly Dictionary<string, List<string>> hvBag = new Dictionary<string, List<string>>();
        static readonly Dictionary<string, string> hvLast = new Dictionary<string, string>();
        float hvLastOrder = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void HvReset() { HeroLinesSaid = 0; HeroCaptures = HeroCaptureAnnounced = 0; for (int i = 0; i < HeroLinesBy.Length; i++) HeroLinesBy[i] = 0; hvBag.Clear(); hvLast.Clear(); }

        static string HvEvent(string member, string cat) =>
            cat == "select" ? "vo_select_hero_" + member : cat == "board" ? "vo_hero_" + member + "_board" : cat == "answer" ? "vo_hero_" + member + "_answer" : "vo_order_hero_" + member + "_" + cat;

        bool HvHas(string id) { var d = Def(id); return d != null && d.lines != null && d.lines.Count > 0 && d.loaded != null && d.loaded.Count > 0; }

        /// <summary>The next line of the event: a shuffled bag of its distinct lines, refilled when every line was said (never the
        /// last one again first).</summary>
        string HvNext(string id)
        {
            var d = Def(id); if (d == null || d.lines == null) return null;
            if (!hvBag.TryGetValue(id, out var bag) || bag.Count == 0)
            {
                bag = new List<string>();
                foreach (var s in d.lines) if (!string.IsNullOrEmpty(s) && !bag.Contains(s)) bag.Add(s);
                for (int i = bag.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var x = bag[i]; bag[i] = bag[j]; bag[j] = x; }
                if (bag.Count > 1 && hvLast.TryGetValue(id, out var last) && bag[0] == last) { bag.RemoveAt(0); bag.Add(last); }
                hvBag[id] = bag;
            }
            return bag.Count > 0 ? bag[0] : null;
        }

        void HvStarted(string id, string line, int cat)
        {
            if (hvBag.TryGetValue(id, out var bag)) bag.Remove(line);
            hvLast[id] = line; HeroLinesSaid++; HeroLinesBy[cat]++;
            OzSoundLog.Add("VO", id, line, "HERO LINE");
        }

                                                                                                                          
        bool HvSay(string id, int cat, System.Action started = null)                               // 1.4 radar_voice_fix: `started` runs when the line really starts (now, or after it waited for the voice floor)
        {
            var line = HvNext(id); if (line == null) return false;
            float t0 = Time.unscaledTime;
            SayImpl(id, "=" + line);
            if (lastLine.TryGetValue(id, out var lt) && lt >= t0 && alanMainId == id) { HvStarted(id, line, cat); started?.Invoke(); return true; }
            HvWatchWaiting(id, line, cat, t0, started);                                            // 1.4 radar_voice_fix: it waits for the voice floor: counted (and `started` run) when it starts (View/AudioDirector.VoiceFloor.cs)
            return false;
        }

        /// <summary>Brad's answer to Alan's boarding line: right after it (the channel's gap is for new lines, not for the second half
        /// of one exchange), only when nothing speaks.</summary>
        void HvAnswer(string id)
        {
            var d = Def(id); var line = HvNext(id);
            if (d == null || line == null || !voices || alanMain == null) return;
            if (OpenZVictory.MutesVoice(id) || (ExternalVoiceBusy != null && ExternalVoiceBusy()) || !RobotChatter.Allows(id)) return;
            if (AlanBusy || ShuttleRachelLanding || HvAnswerMustWait())                            // DV118: never over the shuttle landing line; 1.4 radar_voice_fix: nor over any voice line (the floor)
            {
                if (HvAnswerWaits(id)) return;                                                     // 1.4 radar_voice_fix: the second half of one exchange waits (at most UnitReplyWait s), then said (was: dropped at once)
                HvExchangeDone(id, false); OzSoundLog.Add("dir", id, null, "dropped (a line speaks)"); return;
            }
            bool hvPlayed = PlayVoice(d, alanMain, "=" + line); HvExchangeDone(id, hvPlayed);      // 1.4 radar_voice_fix: the exchange no longer keeps the floor
            if (!hvPlayed) return;
            alanMainLast = Time.unscaledTime; alanMainId = id; alanMainUntil = Time.unscaledTime + Mathf.Max(0f, alanMainClipLeft());
            lastLine[id] = Time.unscaledTime;
            AddDuck(d.duckMusic != 0 ? d.duckMusic : -4f, 0f, 0f, 0f, VoiceLen(), 0.1f, 0.6f);
            HvStarted(id, line, 4);
        }

        string hvLastSpeaker;
        /// <summary>Who of the squad answers (a squad is selected by its leader, so Brad alone would always speak): a live member of the
        /// kind in this squad (View/OzHeroPair.cs: apart = only u), at random, the other one than last time twice as often.</summary>
        ZObject HvSpeaker(ZObject u)
        {
            var live = OzHeroPair.Mates(u);
            if (live.Count <= 1) return u;
            var other = live.Find(x => x.HeroMemberName != hvLastSpeaker) ?? live[0];
            var pick = Random.value < 0.67f ? other : live[Random.Range(0, live.Count)];
            hvLastSpeaker = pick.HeroMemberName;
            return pick;
        }

        /// <summary>UvSelect hook: a hero answers a selection with its own line. True = handled (the classic and type pools stay silent).</summary>
        bool HvSelect(ZObject u)
        {
            if (u == null || !u.IsHero) return false;
            string id = HvEvent(HvSpeaker(u).HeroMemberName, "select");
            if (!HvHas(id)) return false;
            if (AlanMainSpeaking) return true;                                                     // a quick re-click while it speaks stays silent
            HvSay(id, 0);
            return true;
        }

        /// <summary>UvOrder hook: a hero answers a move / attack order with its own line. True = handled (or silent on purpose).</summary>
        bool HvOrder(ZObject u, bool attack, bool noWay)
        {
            if (u == null || !u.IsHero || u.Waypoints.Count == 0) return false;
            string m = HvSpeaker(u).HeroMemberName;
            bool atk = attack || u.Waypoints[u.Waypoints.Count - 1].mode == WpMode.Attack;
            string id = HvEvent(m, atk ? "attack" : "move");
            if (!HvHas(id)) return false;
            if (noWay) return m != "alan";                                                                                                               
            if (AlanMainSpeaking && (alanMainClipLeft() > unitOrderWaitMax || UnitVoices.IsOrderLine(alanMainId))) return true;   // never late, never chained
            if (Time.unscaledTime - hvLastOrder < unitOrderGap) return true;                       // right-click spam: one answer
            hvLastOrder = Time.unscaledTime;
            HvSay(id, atk ? 2 : 1);
            return true;
        }

                                                                                                                                           
                                                                                                                                               
        bool HvBoarded(ZObject v)
        {
            hvBoardSaid = false; hvExchangeLeft = 0f;
            if (v == null || v.Kind != ZKind.Vehicle || v.HeroesAboard == 0) return false;
            string driver = null; bool alanIn = false, bradIn = false;
            if (v.HeroDriverSeats != null)
                for (int i = 0; i < v.Drivers.Count && i < v.HeroDriverSeats.Count; i++)
                {
                    var s = v.HeroDriverSeats[i]; if (s == null || s.Kind == null || s.Member < 0 || s.Member >= s.Kind.Members.Length) continue;
                    var n = s.Kind.Members[s.Member]; if (i == 0) driver = n;
                    if (n == "alan") alanIn = true; if (n == "brad") bradIn = true;
                }
            if (v.HeroPassengerSeats != null)
                for (int i = 0; i < v.Passengers.Count && i < v.HeroPassengerSeats.Count; i++)
                {
                    var s = v.HeroPassengerSeats[i]; if (s == null || s.Kind == null || s.Member < 0 || s.Member >= s.Kind.Members.Length) continue;
                    var n = s.Kind.Members[s.Member]; if (n == "alan") alanIn = true; if (n == "brad") bradIn = true;
                }
            if (driver == "alan") return false;
            bool alanNear = alanIn;                                                                // Alan outside, by the vehicle Brad took (a jeep has one seat)
            if (!alanNear && game && game.World != null)
                foreach (var o in game.World.Objects)
                    if (o.IsHero && o.HeroMemberName == "alan" && o.Owner == v.Owner && !o.Destroyed && o.KillAt < 0
                        && (o.CenterX - v.CenterX) * (double)(o.CenterX - v.CenterX) + (o.CenterY - v.CenterY) * (double)(o.CenterY - v.CenterY) < 160.0 * 160.0) { alanNear = true; break; }
            string alanId = HvEvent("alan", "board"), bradId = HvEvent("brad", "board"), answerId = HvEvent("brad", "answer");
            if (alanNear && HvHas(alanId))
            {
                bool bradAnswers = (bradIn || driver == "brad") && HvHas(answerId);                // 1.4 radar_voice_fix: Brad's answer is scheduled from the moment Alan's line really starts:
                HvSay(alanId, 3, () => HvBoardAnswer(bradAnswers, answerId));                      // now, or after it waited for the voice floor (never over another voice); skipped = no answer (View/AudioDirector.VoiceFloor.cs)
                return true;
            }
            if (bradIn && HvHas(bradId)) { hvBoardSaid = HvSay(bradId, 3); hvExchangeLeft = hvBoardSaid ? Mathf.Max(0f, alanMainClipLeft()) : 0f; return true; }
            return false;
        }

        /// <summary>The length of Brad's answer counted for the announcer's wait (s; the answers are under 2 s).</summary>
        public static float HeroAnswerLen = 2.0f;
                                                                                                                
        public static float HeroAnnounceGap = 0.4f;
        bool hvBoardSaid; float hvExchangeLeft;
        /// <summary>Play checks: captures by the heroes, and how many of them the announcer followed.</summary>
        public static int HeroCaptures, HeroCaptureAnnounced;

                                                                                                                                     
                                                                                                                                      
                                                                                                                                                     
        void HvCaptured()
        {
            HeroCaptures++;
            float ts = Mathf.Max(0.01f, Time.timeScale);
            if (!hvBoardSaid) { HeroCaptureAnnounced++; Schedule(OpenZVoiceV3.CaptureRachelDelay, () => Announce("ann_vehicle_captured")); return; }
            if (!OpenZVoiceV3.CaptureRachelToo()) return;
            HeroCaptureAnnounced++;
            Schedule((hvExchangeLeft + HeroAnnounceGap) * ts, () => Announce("ann_vehicle_captured"));
        }
    }
}

                                                                                                                                             
                                                                                                                                            
                                                                                                       
using System.Collections;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// Version 1.6 voice16_losses: the announcer (the ship's computer: her channel and queue, bus Voice/Announcer, her volume slider and her
    /// ANNOUNCER chatter setting) reports two kinds of loss on the snow levels:
    ///   vehicle  event vo_sink_lost_vehicle (6 lines). A vehicle OF THE LOCAL PLAYER that went down through the ice (the driver's line's own
    ///            condition, OnDeath case Vehicle). The line comes only AFTER the hull is under: not before plunge + sink time (OzL10IceView
    ///            .SinkTotalSeconds read by reflection, else LossSinkFallback) + LossVehicleMargin, and after the driver's line and the radio reply
    ///            have ended; never over any voice (waits up to LossVehicleWait s for a free voice floor, then drops, logged). Several vehicles
    ///            sinking while a line is pending: ONE line (the due time moves to the last hull). At most one vehicle line per LossVehicleGap s.
    ///   robots   event vo_sink_lost_robots (6 lines). A robot OF THE LOCAL PLAYER that died frozen in the water (ZObject.ColdFrozen, the cold
    ///            swim death) whose place is inside the game view at that moment (viewport with an inner margin LossRobotsMargin; in the first
    ///            person view: in the view and within LossRobotsFpsRange m). Off camera: no line (counted). One line LossRobotsDelay s after the
    ///            first robot of a group froze, when the floor is free (waits up to LossRobotsWait s, then drops WITHOUT spending the cap); the
    ///            rest of the group joins it. At most ONE robots line per LossRobotsCap s of game time (Time.time: the pause does not count).
    /// Both: never the same line twice in a row (a shuffled round of the pool, from a random generator of their own, never the rules'
    /// stream); held while the game is paused (SinkHeld16); nothing in a fly-by film or after the end sequence took the voices; every
    /// decision goes to the sound log under the event id (the -oz-icesound trace shows ids that start with vo_sink). View only: the
    /// simulation is read, never written. Switches LossVehicleLine16 / LossRobotsLine16 (false = no line, exactly as before the kit).
    /// </summary>
    public partial class AudioDirector
    {
        /// <summary>THE switches (read at every loss).</summary>
        public static bool LossVehicleLine16 = true, LossRobotsLine16 = true;
        public const string LossVehicleId = "vo_sink_lost_vehicle", LossRobotsId = "vo_sink_lost_robots";
        /// <summary>Vehicle line: s after the hull is under; fallback hull time (s, from the plunge) when the ice view gives none; longest
        /// wait for a free voice floor (s); least time between two vehicle lines (s).</summary>
        public static float LossVehicleMargin = 0.5f, LossSinkFallback = 6.0f, LossVehicleWait = 10f, LossVehicleGap = 25f;
        /// <summary>Robots line: s after the first frozen death; longest wait for the floor (s); cap (s of game time); inner viewport margin;
        /// first person view: the farthest frozen robot that counts as in sight (m).</summary>
        public static float LossRobotsDelay = 1f, LossRobotsWait = 6f, LossRobotsCap = 180f, LossRobotsMargin = 0.05f, LossRobotsFpsRange = 60f;
        /// <summary>Fix round after exe 17: our robots frozen on camera within this many s of the first of a group whose line was said JOIN that
        /// group (one squad = one line) instead of counting as CAP.</summary>
        public static float LossRobotsGroupWindow = 12f;
        /// <summary>Counters (look hook / checks). Vehicle: our sinkings heard, merged into a pending line, capped (gap), lines said, dropped.
        /// Robots: our frozen deaths heard, off camera, joined a pending group, capped, said, dropped; frozen deaths of other sides (no line).</summary>
        public static int LossVehicleEvents16, LossVehicleMerged16, LossVehicleCapped16, LossVehicleSaid16, LossVehicleDropped16;
        public static int LossRobotsEvents16, LossRobotsOffCamera16, LossRobotsJoined16, LossRobotsCapped16, LossRobotsSaid16, LossRobotsDropped16, LossRobotsNotOurs16;
                                                                                                                                           
        public static float LossSinkSecondsUsed16; public static string LossSinkSource16 = "";

        static readonly System.Random lossRng = new System.Random(System.Environment.TickCount ^ 0x5EED16);   // view only: never the rules' stream
        static bool lossBootSaid;
        bool lossVehiclePending, lossRobotsPending, lossAsking, lossRobotsGroupSaid;
        float lossVehicleLeft, lossVehicleLastSaid = -1000f, lossRobotsLastSaid = -1000f, lossRobotsGroupStart = -1000f;
        int lossRobotsGroup;
        readonly LossPool16 lossVehPool = new LossPool16(), lossRobPool = new LossPool16();

        /// <summary>A shuffled round of a pool's lines: every line once before any comes again, never the same line twice in a row.</summary>
        sealed class LossPool16
        {
            readonly List<string> lines = new List<string>(8); int[] order = new int[0]; int at; string last;
            public int Count => lines.Count;
            public string Next(SoundEventDef d)
            {
                if (lines.Count == 0 && d != null) { foreach (var l in d.lines) if (!string.IsNullOrEmpty(l) && !lines.Contains(l)) lines.Add(l); order = new int[lines.Count]; at = lines.Count; }
                int n = lines.Count; if (n == 0) return null;
                if (at >= n)
                {
                    for (int i = 0; i < n; i++) order[i] = i;
                    for (int i = n - 1; i > 0; i--) { int j = lossRng.Next(i + 1); int t = order[i]; order[i] = order[j]; order[j] = t; }
                    if (n > 1 && lines[order[0]] == last) { int t = order[0]; order[0] = order[n - 1]; order[n - 1] = t; }
                    at = 0;
                }
                return last = lines[order[at++]];
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void LossBoot16()
        {
            if (lossBootSaid) return; lossBootSaid = true;
            Debug.Log($"[OpenZ] voice16_losses: clip pick near-repeat memory {(PickSpread16 ? "on" : "off")} (AudioDirector.PickSpread16; noRepeat rows of {PickSpreadMin}+ clips); announcer loss lines vehicle {(LossVehicleLine16 ? "on" : "off")} (AudioDirector.LossVehicleLine16; after the hull is under + {LossVehicleMargin:0.0} s, floor wait {LossVehicleWait:0} s, gap {LossVehicleGap:0} s), robots {(LossRobotsLine16 ? "on" : "off")} (AudioDirector.LossRobotsLine16; our frozen robots on camera, +{LossRobotsDelay:0.0} s, floor wait {LossRobotsWait:0} s, cap one per {LossRobotsCap:0} s); sink time {SinkTotal16(out var src):0.00} s ({src})");
        }

        /// <summary>The time from the plunge until the hull is fully under: OzL10IceView.SinkTotalSeconds (const, static field or property,
        /// kit l10_sink_drama) when it exists, else LossSinkFallback. Read once by reflection (the field may not exist when this compiles).</summary>
        static float SinkTotal16(out string source)
        {
            if (!lossSinkRead)
            {
                lossSinkRead = true;
                try
                {
                    const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
                    var t = typeof(OzL10IceView); object v = null;
                    var f = t.GetField("SinkTotalSeconds", F);
                    if (f != null) v = f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null);
                    else { var p = t.GetProperty("SinkTotalSeconds", F); if (p != null && p.GetIndexParameters().Length == 0) v = p.GetValue(null); }
                    if (v is float fv) lossSinkView = fv; else if (v is double dv) lossSinkView = (float)dv; else if (v is int iv) lossSinkView = iv;
                }
                catch (System.Exception) { lossSinkView = -1f; }
            }
            bool ok = lossSinkView > 0.5f && lossSinkView < 15f;
            source = ok ? "view" : "fallback";
            return ok ? Mathf.Max(lossSinkView, LossSinkFloor) : LossSinkFallback;   // check round: never under the old sinking's own time
        }
        static bool lossSinkRead; static float lossSinkView = -1f;
                                                                                                                                                 
                                                                                                                                               
                                                                                
        public static float LossSinkFloor = 4.45f;

                                                                                                                                                 
                                                                                                   
                                                                                                                                             
                                                                                                                                        
                                                                                                                                            
                                                                                                                                             
                                                                                                                                       
        public static bool PickSpread16 = true;
        public const int PickSpreadMin = 5;
        /// <summary>Checks: new rounds whose first places were spread.</summary>
        public static int PickSpreads16;
        readonly Dictionary<SoundEventDef, int[]> pickRecent16 = new Dictionary<SoundEventDef, int[]>();

        /// <summary>Pick, when the bag of a row was just refilled.</summary>
        void PickSpread16Bag(SoundEventDef d, int n)
        {
            if (!PickSpread16 || !d.noRepeat || n < PickSpreadMin || d.bag == null || d.bag.Count != n || !pickRecent16.TryGetValue(d, out var r)) return;
            int moved = 0;
            for (int i = 0; i < 3 && i < d.bag.Count && moved < 3;)
            {
                int x = d.bag[i];
                if (x == r[0] || x == r[1] || x == r[2]) { d.bag.RemoveAt(i); d.bag.Add(x); moved++; }
                else i++;
            }
            if (moved > 0) PickSpreads16++;
        }

        /// <summary>Pick's bag result k of row d: remembered (last three); returns k.</summary>
        int PickNote16(SoundEventDef d, int k)
        {
            if (!d.noRepeat || d.loaded == null || d.loaded.Count < PickSpreadMin) return k;
            if (!pickRecent16.TryGetValue(d, out var r)) { r = new[] { -1, -1, -1 }; pickRecent16[d] = r; }   // once per row
            r[2] = r[1]; r[1] = r[0]; r[0] = k;
            return k;
        }

                                                                                                                                        
                                                                                                                                          
                                       
        bool LossFloorFree16 => RobotFloorFree(Time.unscaledTime) && !sinkRunning && pendingAlan == null && pendingPromo == null && !lossAsking;

                                                                                                                                             
                                                                                                                                        
                                                                                                                                            
                                                                                                                                                  
        string LossNoMatch16(string id)
        {
            if (!game || game.World == null) return "no match";
            if (game.World.GameOver || gameOver || OpenZVictory.EndSequenceRunning) return "the match is over (end sequence)";
            if (OpenZVictory.MutesVoice(id)) return "the ending holds the voices";
            if (ZodBriefing.BriefingActive) return "a briefing runs";
#if UNITY_EDITOR
            if (OzEpicFlyby.Busy) return "a fly-by film runs";
#endif
            return null;
        }

        // ------------------------------------------------------------------ vehicle (OnDeath, case Vehicle, the ice took it)
        void LossVehicle16(ZObject o)
        {
            if (o == null || !o.IceSunk || o.Owner != Player) return;
            LossVehicleEvents16++;
            float hull = SinkTotal16(out var src); LossSinkSecondsUsed16 = hull; LossSinkSource16 = src;
            float due = hull + LossVehicleMargin;
            if (!LossVehicleLine16) { OzSoundLog.Add("dir", LossVehicleId, null, "DROP switched off (LossVehicleLine16)"); return; }
            var no = LossNoMatch16(LossVehicleId);
            if (no != null) { LossVehicleDropped16++; OzSoundLog.Add("dir", LossVehicleId, null, $"DROP vehicle #{o.Id} {o.Type}: {no}"); return; }
            if (lossVehiclePending)
            {
                LossVehicleMerged16++; lossVehicleLeft = Mathf.Max(lossVehicleLeft, due);
                OzSoundLog.Add("dir", LossVehicleId, null, $"MERGE vehicle #{o.Id} {o.Type} into the pending line (due in {lossVehicleLeft:0.0} s)");
                return;
            }
            if (Time.time - lossVehicleLastSaid < LossVehicleGap)
            {
                LossVehicleCapped16++;
                OzSoundLog.Add("dir", LossVehicleId, null, $"CAP vehicle #{o.Id} {o.Type}: last vehicle line {Time.time - lossVehicleLastSaid:0.0} s ago (gap {LossVehicleGap:0} s)");
                return;
            }
            lossVehiclePending = true; lossVehicleLeft = due;
            OzSoundLog.Add("dir", LossVehicleId, null, $"WAIT vehicle #{o.Id} {o.Type} sank: line due in {due:0.0} s (hull {hull:0.00} s from {src} + {LossVehicleMargin:0.0} s), then after the driver's line");
            StartCoroutine(LossVehicleRun16());
        }

        IEnumerator LossVehicleRun16()
        {
            while (lossVehicleLeft > 0f) { if (!SinkHeld16) lossVehicleLeft -= Time.unscaledDeltaTime; yield return null; }   // the hull goes under first (a merged hull moves it)
            float waited = 0f;
            while (true)
            {
                var no = LossNoMatch16(LossVehicleId);
                if (no != null) { LossVehicleDropped16++; OzSoundLog.Add("dir", LossVehicleId, null, "DROP " + no); lossVehiclePending = false; yield break; }
                if (!SinkHeld16)
                {
                    if (LossFloorFree16) break;
                    waited += Time.unscaledDeltaTime;
                    if (waited >= LossVehicleWait)
                    {
                        LossVehicleDropped16++; lossVehiclePending = false;
                        OzSoundLog.Add("dir", LossVehicleId, null, $"DROP no free voice floor for {LossVehicleWait:0} s ({(sinkRunning ? "the driver's line / reply" : FloorWhy(Time.unscaledTime))})");
                        yield break;
                    }
                }
                yield return null;
            }
            yield return LossSay16(LossVehicleId, lossVehPool, true);                                                                                         
            lossVehiclePending = false;
        }

        // ------------------------------------------------------------------ robots (OnDeath, case Robot, frozen in the water)
        void LossRobot16(ZObject o, Vector3 p)
        {
            if (o == null || !o.ColdFrozen) return;
            if (o.Owner != Player) { LossRobotsNotOurs16++; OzSoundLog.Add("dir", LossRobotsId, null, $"NO LINE robot #{o.Id} {o.Type} froze: not the player's ({o.Owner})"); return; }
            LossRobotsEvents16++;
            if (!LossRobotsLine16) { OzSoundLog.Add("dir", LossRobotsId, null, "DROP switched off (LossRobotsLine16)"); return; }
            if (!LossInSight16(p)) { LossRobotsOffCamera16++; OzSoundLog.Add("dir", LossRobotsId, null, $"OFF CAMERA robot #{o.Id} {o.Type} froze at {p.x:F0},{p.z:F0}: no line"); return; }
            if (lossRobotsPending) { LossRobotsJoined16++; lossRobotsGroup++; OzSoundLog.Add("dir", LossRobotsId, null, $"JOIN robot #{o.Id} {o.Type} into the pending line ({lossRobotsGroup} frozen)"); return; }
            if (lossRobotsGroupSaid && Time.time - lossRobotsGroupStart < LossRobotsGroupWindow)
            {   // fix round after exe 17: the rest of a squad that froze together (exe 17: three grunts within 3 s) belongs to the line just said
                LossRobotsJoined16++; lossRobotsGroup++;
                OzSoundLog.Add("dir", LossRobotsId, null, $"JOIN robot #{o.Id} {o.Type}: same group as the line said {Time.time - lossRobotsGroupStart:0.0} s ago ({lossRobotsGroup} frozen)");
                return;
            }
            if (Time.time - lossRobotsLastSaid < LossRobotsCap)
            {
                LossRobotsCapped16++;
                OzSoundLog.Add("dir", LossRobotsId, null, $"CAP robot #{o.Id} {o.Type} froze on camera: last robots line {Time.time - lossRobotsLastSaid:0} s ago (one per {LossRobotsCap:0} s)");
                return;
            }
            var no = LossNoMatch16(LossRobotsId);
            if (no != null) { LossRobotsDropped16++; OzSoundLog.Add("dir", LossRobotsId, null, $"DROP robot #{o.Id} {o.Type}: {no}"); return; }
            lossRobotsPending = true; lossRobotsGroup = 1; lossRobotsGroupSaid = false; lossRobotsGroupStart = Time.time;
            OzSoundLog.Add("dir", LossRobotsId, null, $"WAIT robot #{o.Id} {o.Type} froze on camera at {p.x:F0},{p.z:F0}: line in {LossRobotsDelay:0.0} s");
            StartCoroutine(LossRobotsRun16());
        }

        /// <summary>The frozen robot is in the game view now: inside the viewport with an inner margin, in front of the camera; in the first
        /// person view also within LossRobotsFpsRange m of it.</summary>
        bool LossInSight16(Vector3 p)
        {
            var c = Camera.main; if (!c || !c.isActiveAndEnabled) c = cam;
            if (!c) return false;
            var vp = c.WorldToViewportPoint(p);
            float m = LossRobotsMargin;
            bool inView = vp.z > 0f && vp.x > m && vp.x < 1f - m && vp.y > m && vp.y < 1f - m;
            if (inView && OzFpsView.On && (p - c.transform.position).sqrMagnitude > LossRobotsFpsRange * LossRobotsFpsRange) inView = false;
            return inView;
        }

        IEnumerator LossRobotsRun16()
        {
            yield return SinkWait16(LossRobotsDelay);
            float waited = 0f;
            while (true)
            {
                var no = LossNoMatch16(LossRobotsId);
                if (no != null) { LossRobotsDropped16++; OzSoundLog.Add("dir", LossRobotsId, null, "DROP " + no); lossRobotsPending = false; yield break; }
                if (!SinkHeld16)
                {
                    if (LossFloorFree16) break;
                    waited += Time.unscaledDeltaTime;
                    if (waited >= LossRobotsWait)
                    {   // the cap is not spent: the next frozen group on camera may still get its line
                        LossRobotsDropped16++; lossRobotsPending = false;
                        OzSoundLog.Add("dir", LossRobotsId, null, $"DROP no free voice floor for {LossRobotsWait:0} s ({(sinkRunning ? "the driver's line / reply" : FloorWhy(Time.unscaledTime))}); cap not spent");
                        yield break;
                    }
                }
                yield return null;
            }
            yield return LossSay16(LossRobotsId, lossRobPool, false);
            lossRobotsPending = false;
        }

        // ------------------------------------------------------------------ the ask (both lines)
        /// <summary>Asks the announcer's queue for the next line of the pool (the floor is free now) and follows it until it speaks or is
        /// given up by the queue's own rules (chatter setting, stale line, the floor's guard).</summary>
        IEnumerator LossSay16(string id, LossPool16 pool, bool vehicle)
        {
            var d = Def(id);
            if (d == null || d.loaded.Count == 0)
            {
                if (vehicle) LossVehicleDropped16++; else LossRobotsDropped16++;
                OzSoundLog.Add("dir", id, null, "DROP no lines in the table (event or clips missing)"); yield break;
            }
            string line = pool.Next(d);
            if (line == null) { if (vehicle) LossVehicleDropped16++; else LossRobotsDropped16++; OzSoundLog.Add("dir", id, null, "DROP no line text in the table"); yield break; }
            float asked = Time.unscaledTime;
            lossAsking = true;
            bool queued = AnnounceImpl(id, "=" + line);
            if (!queued)
            {
                lossAsking = false;
                if (vehicle) LossVehicleDropped16++; else LossRobotsDropped16++;
                OzSoundLog.Add("dir", id, null, "DROP the announcer refused it (ANNOUNCER " + Chatter.Names[Chatter.Level] + " / a match line held / the end sequence)");
                yield break;
            }
            bool said = false; float t = 0f;
            while (t < 6f)
            {
                if (rachel != null && rachel.def == d && rachel.busy && rachel.start >= asked - 0.01f && rachel.src && rachel.src.isPlaying) { said = true; break; }
                bool inQueue = false; for (int i = 0; i < rachelQueue.Count; i++) if (rachelQueue[i].d == d) { inQueue = true; break; }
                if (!inQueue) break;                                                                                    // given up by the queue (stale) or refused by the guard
                if (!SinkHeld16) t += Time.unscaledDeltaTime;
                yield return null;
            }
            lossAsking = false;
            if (!said)
            {
                for (int i = rachelQueue.Count - 1; i >= 0; i--) if (rachelQueue[i].d == d) rachelQueue.RemoveAt(i);   // never late
                if (vehicle) LossVehicleDropped16++; else LossRobotsDropped16++;
                OzSoundLog.Add("dir", id, null, "DROP the announcer's queue gave it up (" + FloorWhy(Time.unscaledTime) + ")");
                yield break;
            }
            if (vehicle) { LossVehicleSaid16++; lossVehicleLastSaid = Time.time; }
            else { LossRobotsSaid16++; lossRobotsLastSaid = Time.time; lossRobotsGroupSaid = true; }
            OzSoundLog.Add("dir", id, rachel.src.clip ? rachel.src.clip.name : null, vehicle ? "PLAY vehicle loss line: " + line : $"PLAY robots loss line: {line} ({lossRobotsGroup} frozen)");
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                             
                                                                                                                                         
                                                                              
                                                                                                                                       
                                                                                                                                        
                                                                                            
                                                                                                                                         
                                                                                                                                     
                                                                                      
                                                                                                                                     
                                                                                                                                         
                                                           
                                                                                                                                            
                                                                                                        
                                                                                                                                           
                                                                                                                            
                                                                                                            
                                                  
                  
    public sealed partial class OzPlayableShuttle
    {
        public const string RachelLandingId = "ann_shuttle_landing";
                                                                                                                                          
        public static float LandingPickKeepSec = 4f;
                                                                                                                                         
                                                                                                                       
        public static int LandingRobot, LandingRachel, LandingSilent, LandingRachelRefused, LandingDoubles;
                                                                                                                                  
        public static readonly List<string> LandingVoiceLog = new List<string>();
        /// <summary>The last landing's voice of this ship (None before the first) and its number.</summary>
        public OzLandingVoice LastLandingVoice { get; private set; }
        public int LandingVoiceNumber => landingVoice != null ? landingVoice.Ordinal : 0;
        public OzShuttleLandingVoice LandingVoicePicker => landingVoice;
        /// <summary>Game time of this ship's last Rachel landing line (-1000: none yet).</summary>
        public double LastRachelLandingAt => lastRachel;

        OzShuttleLandingVoice landingVoice;
        bool landingPicked, crashHotSpoken; OzLandingVoice landingPick; float landingPickAt;

        double LandingClock => game != null && game.World != null ? game.World.Time : Time.timeSinceLevelLoad;

        bool LandingOnScreen()
        {
            var cam = Camera.main; if (!cam) return false;
            var vp = cam.WorldToViewportPoint(transform.position);
            return vp.z > 0f && vp.x > 0.02f && vp.x < 0.98f && vp.y > 0.02f && vp.y < 0.98f;
        }

                                                                                                      
        OzLandingVoice PickLandingVoice(string robotId)
        {
            if (landingVoice == null) landingVoice = new OzShuttleLandingVoice((Obj != null ? Obj.Id : 0) * 31 + 407);
            double now = LandingClock;
            OzLandingVoice v;
            if (ProofRachelEvery) v = landingVoice.Force(OzLandingVoice.Rachel, now);
            else if (OzShuttleLandingVoice.SharedBusy(Time.unscaledTime) || AudioDirector.ShuttleLandingLineWaitingOrPlaying)
                v = landingVoice.Quiet("another landing's voice was just heard: one voice for both");                                                                           
            else
            {
                bool rachelCan = !BigCrashVoiceIsRobots && LandingOnScreen() && AudioDirector.AnnounceWouldQueue(RachelLandingId);   // 1.3 item 7: Rachel keeps her chance on a big crash (its banter follows her line); BigCrashRobotsOnly on = the robots' voice only
                bool robotCan = AudioDirector.SayWouldPlay(robotId);
                v = landingVoice.Choose(now, rachelCan, robotCan);
            }
            if (v != OzLandingVoice.None) OzShuttleLandingVoice.SharedSpoke(Time.unscaledTime);
            if (v == OzLandingVoice.Robot) LandingRobot++; else if (v == OzLandingVoice.Rachel) LandingRachel++; else LandingSilent++;
            LastLandingVoice = v;
            string who = v == OzLandingVoice.Robot ? "the robot" : v == OzLandingVoice.Rachel ? "Rachel" : "nobody";
            LandingVoiceLog.Add($"ship {(Obj != null ? Obj.Id : -1)}, landing {landingVoice.Ordinal}, {who}, {landingVoice.Why}, {now:F1} s");
            if (LandingVoiceLog.Count > 200) LandingVoiceLog.RemoveAt(0);
            OzSoundLog.Add("dir", v == OzLandingVoice.Rachel ? RachelLandingId : robotId, null, $"landing voice: {who} ({landingVoice.Why}; landing {landingVoice.Ordinal}, run {landingVoice.Run})");
            return v;
        }

                                                                                                                                               
        bool CrashHotIsTheVoice()
        {
            landingPick = PickLandingVoice("vo_shuttle_hot"); landingPicked = true; landingPickAt = (float)LandingClock;
            crashHotSpoken = landingPick == OzLandingVoice.Robot;
            return crashHotSpoken;
        }

        /// <summary>Landed (not on a repair station): exactly one landing voice.</summary>
        void LandingOneVoice(ZWorld w, ZShuttleNote n, bool rough)
        {
            string robotId = rough || n.underFire ? "vo_shuttle_hot" : "vo_shuttle_landed";
            bool had = landingPicked && (float)LandingClock - landingPickAt <= LandingPickKeepSec;
            bool hotBefore = rough && hotSaid && crashHotSpoken;                                                                                                
            landingPicked = false; hotSaid = false; crashHotSpoken = false;
            OzLandingVoice v = had ? landingPick : hotBefore ? OzLandingVoice.Robot : PickLandingVoice(robotId);
            if (v == OzLandingVoice.Robot)
            {
                if (hotBefore) return;                                                               // the crash's call was its voice: nothing more
                if (rough) CrashHotCalls++;
                Voice(robotId); LastAlanId = robotId; LastAlanAt = Time.unscaledTime;
                return;
            }
            if (v != OzLandingVoice.Rachel) return;
            if (hotBefore) LandingDoubles++;                                                                                                         
            bool second = (Hash(Obj.Id + 57, Obj.ShuttleLandings) & 1) == 1;
            string line = rough ? (second ? "=Landing sixty percent successful." : "=Landing eighty-five percent successful.")
                                : (second ? "=Autopilot landing one hundred percent successful." : "=Landing one hundred percent successful.");
            lastRachel = w.Time;
            StartCoroutine(AnnounceOnly(line, rough ? null : robotId));
        }

        /// <summary>Rachel's landing line as before (one frame, then while any voice speaks (at most 3.5 s), then 0.3 s, then her queue);
        /// refused there after all: the robot's line instead (robotId null: nobody).</summary>
        IEnumerator AnnounceOnly(string line, string robotId)
        {
            yield return null;
            float t0 = Time.unscaledTime;
            while (AudioDirector.VoiceBusy && Time.unscaledTime - t0 < 3.5f) yield return null;
            float t1 = Time.unscaledTime; while (Time.unscaledTime - t1 < 0.3f) yield return null;
            if (BrokenUp || Obj == null || Obj.Destroyed) yield break;   // K418: destroyed meanwhile: no landing line after its death
            if (AudioDirector.AnnounceQueued(RachelLandingId, line))
            {
                RachelLines++; LastVoice = RachelLandingId + " " + line; LastRachelAt = Time.unscaledTime;
                yield break;
            }
            LandingRachelRefused++; LandingRachel--;
            if (landingVoice != null) landingVoice.RachelRefused(LandingClock, robotId != null);
            LastLandingVoice = robotId != null ? OzLandingVoice.Robot : OzLandingVoice.None;
            if (robotId != null) LandingRobot++; else LandingSilent++;
            OzSoundLog.Add("dir", RachelLandingId, null, robotId != null ? "landing voice: Rachel's line refused, the robot instead" : "landing voice: Rachel's line refused (a crash: nobody)");
            if (robotId == null) yield break;
            OzShuttleLandingVoice.SharedSpoke(Time.unscaledTime);
            Voice(robotId); LastAlanId = robotId; LastAlanAt = Time.unscaledTime;
        }
    }
}

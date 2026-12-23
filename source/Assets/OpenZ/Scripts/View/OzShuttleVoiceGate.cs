// OpenZ (GPL-3.0) - the playable shuttle's voices (rule DV118, K256e): Alan's shuttle lines and Rachel's lines never overlap. Plain numbers
// only (nothing of the engine), so the same rule is also counted outside the editor; AudioDirector.ShuttleRound3.cs feeds it once a frame.
using System;

namespace OpenZ
{
                 
                                                                                           
                            
                                                                                                                                        
                                                                                                                                            
                                                                                                            
                                                                                                                                              
                                                                                                                      
                                                                                                           
               
                                                                                           
                  
    public sealed class OzShuttleVoiceGate
    {
        public const string ShuttlePrefix = "vo_shuttle_";
        public static float GapSec = 0.3f, RachelWaitMaxSec = 3.5f, ShuttleHoldMaxSec = 3f;

        public static bool IsShuttleLine(string id) => id != null && id.StartsWith(ShuttlePrefix, StringComparison.Ordinal);

        bool shuttleOn, rachelOn; float shuttleEnd = -100f, rachelEnd = -100f, holdFrom = -1f;
                                                                                                              
        public string HeldId { get; private set; }
        public string HeldFilter { get; private set; }
        public float HeldAt { get; private set; }
                                                                                                                          
                                                                                                                                           
                                                                                                                                          
                                                      
        public float HoldExtraSec { get; private set; }
        public void ExtendHold(float sec) { if (HeldId != null && sec > 0f) HoldExtraSec += sec; }
                                                                                                                                          
                                                                                                                                         
                                                                                 
        public bool RachelNextFirst;
        /// <summary>Counts: Rachel's frames held back behind a shuttle line, her lines let go by the cap, shuttle lines held, said after her,
        /// dropped (waited too long).</summary>
        public int RachelHeldFrames, RachelCapped, Held, HeldPlayed, HeldDropped;

        /// <summary>Once a frame, first: is one of Alan's shuttle lines playing now, is Rachel speaking now.</summary>
        public void Tick(float now, bool shuttlePlaying, bool rachelPlaying)
        {
            if (shuttleOn && !shuttlePlaying) shuttleEnd = now;
            if (rachelOn && !rachelPlaying) rachelEnd = now;
            shuttleOn = shuttlePlaying; rachelOn = rachelPlaying;
        }

        public bool ShuttleSpeaking => shuttleOn;
        public bool RachelSpeaking => rachelOn;

        /// <summary>May Rachel's next line start now? False = it waits (a shuttle line plays, or ended less than GapSec ago); after
        /// RachelWaitMaxSec of waiting it may.</summary>
        public bool RachelMayStart(float now)
        {
            bool blocked = shuttleOn || now - shuttleEnd < GapSec;
            if (!blocked) { holdFrom = -1f; return true; }
            if (holdFrom < 0f) holdFrom = now;
            if (now - holdFrom >= RachelWaitMaxSec) { RachelCapped++; holdFrom = -1f; return true; }
            RachelHeldFrames++;
            return false;
        }

                                                                                                                            
        public bool ShuttleMustWait(float now) => rachelOn || now - rachelEnd < GapSec;

        /// <summary>Holds a shuttle line (the latest one replaces an older held one, which is then dropped).</summary>
        public void Hold(string id, string filter, float now)
        {
            if (HeldId != null) HeldDropped++;
            HeldId = id; HeldFilter = filter; HeldAt = now; Held++; HoldExtraSec = 0f;                // 1.4 radar_voice_fix: a new hold, no gaps added yet
        }

                                                                                                                                            
                                                                                 
        public int Poll(float now, out string id, out string filter)
        {
            id = HeldId; filter = HeldFilter;
            if (HeldId == null) return 0;
            if (now - HeldAt > ShuttleHoldMaxSec + HoldExtraSec) { HeldId = null; HeldFilter = null; HeldDropped++; return 2; }   // 1.4 radar_voice_fix: + the time the floor's gap held Rachel's lines back (HoldExtraSec)
            if (ShuttleMustWait(now) || RachelNextFirst) return 0;                                       // 1.4 radar_voice_fix: her waiting line goes first
            HeldId = null; HeldFilter = null; HeldPlayed++;
            return 1;
        }
    }
}

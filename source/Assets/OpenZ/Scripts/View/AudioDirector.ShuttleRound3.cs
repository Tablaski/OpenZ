using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                             
                                                                                                                                             
                                                                                                                                          
                                                                                                                     
                                                                                                                                          
                                                                                                     
                                                                                                                           
                                                                                           
                                                                                                                                            
                                               
                  
    public partial class AudioDirector
    {
        public static readonly OzShuttleVoiceGate ShuttleGate = new OzShuttleVoiceGate();
        /// <summary>Checks: shuttle lines said after Rachel, dropped while held; repair lines kept silent for the shuttle; hull hits heard.</summary>
        public static int ShuttleR3Said, ShuttleR3Dropped, ShuttleRepairMuted, HullHitsEnergy, HullHitsFlame;
        public static float HullHitGap = 0.25f;
        readonly System.Collections.Generic.Dictionary<int, float> hullHitLast = new System.Collections.Generic.Dictionary<int, float>();

        bool AlanShuttleLinePlaying =>
            (alanMain != null && alanMain.busy && alanMain.src && alanMain.src.isPlaying && alanMain.def != null && OzShuttleVoiceGate.IsShuttleLine(alanMain.def.id))
            || (alanAlert != null && alanAlert.busy && alanAlert.src && alanAlert.src.isPlaying && alanAlert.def != null && OzShuttleVoiceGate.IsShuttleLine(alanAlert.def.id));
        bool RachelPlayingNow => rachel != null && rachel.busy && rachel.src && rachel.src.isPlaying;

                                                                                                                                             
        bool ShuttleLineWaitsForRachel(string id, string filter)
        {
            if (shuttleR3Releasing || !OzShuttleVoiceGate.IsShuttleLine(id)) return false;
            float now = Time.unscaledTime;
            ShuttleGate.Tick(now, AlanShuttleLinePlaying, RachelPlayingNow);
            if (!ShuttleGate.ShuttleMustWait(now)) return false;
            ShuttleGate.Hold(id, filter, now);
            OzSoundLog.Add("dir", id, null, "held (Rachel speaks: said after her)");
            return true;
        }
        bool shuttleR3Releasing;

        /// <summary>UpdateChannels hook: Rachel's next line waits while a shuttle line plays (true = wait).</summary>
        bool RachelWaitsForShuttleLine(float now)
        {
            ShuttleGate.Tick(now, AlanShuttleLinePlaying, RachelPlayingNow);
            return !ShuttleGate.RachelMayStart(now);
        }

        /// <summary>Once a frame: the held shuttle line, once Rachel has finished.</summary>
        void ShuttleRound3Tick()
        {
            if (rachel == null || alanMain == null || alanAlert == null) return;
            float now = Time.unscaledTime;
            ShuttleGate.Tick(now, AlanShuttleLinePlaying, RachelPlayingNow);
            int r = ShuttleGate.Poll(now, out string id, out string filter);
            if (r == 2) { ShuttleR3Dropped++; OzSoundLog.Add("dir", id, null, "dropped (held too long behind Rachel)"); return; }
            if (r != 1) return;
            bool keep = shuttleReleasing; shuttleR3Releasing = true; shuttleReleasing = true;                                                                        
            try { SayImpl(id, filter); } finally { shuttleR3Releasing = false; shuttleReleasing = keep; }
            ShuttleR3Said++;
        }

        /// <summary>Apply hook: a shuttle line is never ducked under the robots' voice duck (the duck Rachel's lines put on the robots).</summary>
        float ShuttleLineUnduck(Voice v)
        {
            if (v == null || v.def == null || v.combatMix || !OzShuttleVoiceGate.IsShuttleLine(v.def.id) || v.def.bus != "Voice/Robots") return 1f;
            return duckRobots < 0f ? Db(-duckRobots) : 1f;
        }

                                                                                                                    
        static bool ShuttleRepairLine(ZObject a, string id)
        {
            if (a == null || !a.IsShuttle) return false;
            ShuttleRepairMuted++;
            OzSoundLog.Add("dir", id, null, "silent for the shuttle (on the repair station)");
            return true;
        }

        /// <summary>OnHitscan hook: a laser / electro bolt or a flame jet that hits the shuttle is heard on its hull.</summary>
        void ShuttleHullHit(string type, ZObject t, bool hit)
        {
            if (!hit || t == null || !t.IsShuttle || t.Destroyed) return;
            bool flame = type == "pyro", energy = type == "laser" || type == "electrobot";
            if (!flame && !energy) return;
            float now = Time.unscaledTime;
            if (hullHitLast.TryGetValue(t.Id, out var last) && now - last < HullHitGap) return;
            hullHitLast[t.Id] = now;
            var sv = OzPlayableShuttle.Of(t);
            var at = sv ? sv.transform.position + sv.transform.up * 2.6f : PosOf(t) + Vector3.up * 1.8f;
            string id = flame ? "shuttle_hull_hit_flame" : "shuttle_hull_hit_energy";
            if (!Has(id)) return;
            Fire(id, at, t.Id, 1f);
            if (flame) HullHitsFlame++; else HullHitsEnergy++;
        }
    }
}

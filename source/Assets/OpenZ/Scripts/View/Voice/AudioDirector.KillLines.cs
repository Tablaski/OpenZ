                                                                                                                                        
                                                                                                                                 
                                                  
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                    
                                                                                                                                          
                                                                                                                                             
                                                                                                                                   
                                                                                                                                        
                                                                                                                                          
                                                                                                                                       
                                 
                                                                                                                                       
                                                                                                                                         
                                                                                                                                        
                                                                                                                                        
                                                                                                                                     
                                                                                                                                          
                                          
                                                                                                                                      
                                                                                                       
                  
    public partial class AudioDirector
    {
        public const string KillQuipEvent = "vo_kill_quip", SmokinLine = "Smokin'!", BoomLine = "Boom!";
        /// <summary>Seconds after the kill when the cheer comes (run 10 1d: 0.6 s, the blast first; was 2.5 s, waiting for a lull).</summary>
        public static float BoomLull = 0.6f;
        readonly OzLineBag quipBag = new OzLineBag();
                                                                                                                                       
                                                                                               
        public static int QuipAsked, QuipSaid, QuipNotSaid, Smokins, CheerLull, CheerLate;
        /// <summary>Checks: the last kill quip lines said, oldest first (at most 32).</summary>
        public static readonly System.Collections.Generic.List<string> QuipLines = new System.Collections.Generic.List<string>();
        float cheerMomentFor = -1f;

        /// <summary>OnDeath: the kill quip, its line the next one of the pool's line bag.</summary>
        void KillQuip()
        {
            var d = Def(KillQuipEvent); QuipAsked++;
            string line = d != null && d.lines != null ? quipBag.Peek(d.lines, () => Random.value) : null;
            int before = Plays.TryGetValue(KillQuipEvent, out var n0) ? n0 : 0;
            Say(KillQuipEvent, line != null ? "=" + line : null);
            if ((Plays.TryGetValue(KillQuipEvent, out var n1) ? n1 : 0) <= before) { if (line != null && KillQuipWaits(line)) return; QuipNotSaid++; return; }   // 1.4 radar_voice_fix: a quip that waits for the voice floor is taken from the bag when it starts
            QuipSaid++;
            if (line == null) return;
            quipBag.Take(line);
            if (line == SmokinLine) Smokins++;
            QuipLines.Add(line); if (QuipLines.Count > 32) QuipLines.RemoveAt(0);
        }

                                                                                                                                                
        bool CheerMoment(float now, bool fight)
        {
            bool lull = !fight && boomQuietSince >= 0f && now - boomQuietSince >= BoomQuiet;
            if (!OzCheerRule.Moment(now, boomAt, fight, boomQuietSince, BoomQuiet, BoomLull)) return false;
            if (cheerMomentFor != boomAt)
            {
                cheerMomentFor = boomAt;
                if (lull) CheerLull++; else CheerLate++;
                OzSoundLog.Add("dir", "vo_boom", null, lull ? "cheer moment: a lull in the fight" : "cheer moment: " + BoomLull.ToString("0.0") + " s after the kill, the fight goes on");
            }
            return true;
        }
    }
}

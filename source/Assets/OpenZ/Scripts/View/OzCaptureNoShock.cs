                                                                                                                                             
// row; the rules' events of this frame are only read.
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                       
                                                                                                                                                     
                                                                                                                                               
                                                                                                                                                     
                                                                                                                                                       
                                                                                                                                                      
                                                                                                         
                  
    public static class OzCaptureNoShock
    {
        /// <summary>On = a fort taken by a unit walking in plays no exp_v2_6 at its fall (while the nuke strike is on); off = as before this kit.</summary>
        public static bool On = true;
                                                                                                                                                      
                                                                                                 
        public static bool AllStrikeFalls = true;                                                                                                     
        /// <summary>A fort part this close (m) to the entered one falls with it (fort_front + fort_back; the strike's own one-bomb rule is 60 m).</summary>
        public const float PairM = 60f;
        /// <summary>Counts for the Play check: fort parts that fell taken by a unit walking in (whatever the switch); SHOCKs left out.</summary>
        public static int TakenFalls, Skipped;
        public static string LastLine = "";

                                                                                                                                        
        public static bool Skips(ZObject o)
        {
            if (o == null || !o.IsFort) return false;
            bool taken = Taken(o);
            if (taken) TakenFalls++;
            if (!On || !OpenZNukeStrike.Enabled || !(taken || AllStrikeFalls)) return false;
            Skipped++;
            LastLine = $"{OzExpInGame.Tag} capture: {o.Type} #{o.Id} {(taken ? "taken by a unit walking in" : "falls")}: its exp_v2_6 ground wave left out, the nuke strike plays its fall";
            Debug.Log(LastLine);
            return true;
        }

        /// <summary>A FortEntered event in this frame's list of the rules (read before CombatView clears it) names this fort part or a fort part next to it.</summary>
        public static bool Taken(ZObject o)
        {
            var g = ZGame.I; var w = g ? g.World : null;
            if (w == null || o == null) return false;
            var ev = w.Events;
            for (int i = 0; i < ev.Count; i++)
            {
                if (ev[i].type != ZEventType.FortEntered) continue;
                var f = w.GetAny(ev[i].otherId);
                if (f == null || !f.IsFort) continue;
                if (f.Id == o.Id) return true;
                float dx = (f.CenterX - o.CenterX) / 8f, dy = (f.CenterY - o.CenterY) / 8f;                   // px -> m (ZGame.PxToWorld)
                if (dx * dx + dy * dy < PairM * PairM) return true;
            }
            return false;
        }
    }
}

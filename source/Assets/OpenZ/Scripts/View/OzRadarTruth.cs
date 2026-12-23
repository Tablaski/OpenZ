using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                         
                                                                                                                            
                            
                                                                                                                                     
                                                                                                                                      
                                                            
                                                                                                                                           
                                                                                                                                          
                                                                                                                                            
                                                                                                                                      
                                                                                                                      
               
                                                                                                                                       
                                                                                                                      
                  
    public static class OzRadarTruth
    {
        /// <summary>The zone of flag `flagId` holds a standing radar that `team` owns (the toast and the radar-online lines).</summary>
        public static bool StandingRadarOf(ZWorld w, int flagId, Team team)
        {
            var f = w != null ? w.GetAny(flagId) : null;
            if (f == null) return false;
            foreach (var b in f.LinkedObjects) if (b != null && b.Type == "radar" && b.Owner == team && !b.Destroyed) return true;
            return false;
        }

                                                                                                                                   
                                                                              
        public static bool RadarLostTrue(ZWorld w, int flagId, Team player, OzRadarLineRule rule, out string why)
        {
            var f = w != null ? w.GetAny(flagId) : null;
            if (f == null || rule == null) { why = "no flag / no radar rule"; return false; }
            bool taken = false, any = false;
            foreach (var b in f.LinkedObjects)
            {
                if (b == null || b.Type != "radar") continue;
                any = true;
                if (!b.Destroyed && b.Owner != player) { taken = true; break; }
            }
            if (!any) { why = "the zone has no radar"; return false; }
            if (!taken) { why = "the zone's radar is a ruin (it showed nothing)"; return false; }
            rule.Observe(w);
            if (rule.Covered(player)) { why = "another radar of ours still stands (the enemy dots stay on the minimap)"; return false; }
            if (!rule.Had(player)) { why = "the radar picture was too short to count (never announced, under " + OzRadarLineRule.HoldSec.ToString("0") + " s): the next radar line is the first-radar line"; return false; }
            why = "our last standing radar was taken: the enemy dots leave the minimap";
            return true;
        }
    }
}

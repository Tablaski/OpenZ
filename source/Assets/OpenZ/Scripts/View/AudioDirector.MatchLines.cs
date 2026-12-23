                                                                                                                              
using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                                     
                                                                                                                                         
                                                                                                                                          
                                                                                                                                       
                                                                                                                                      
                                                                                                                                  
                                                                                                                                      
                                                                                                                            
                                                       
                  
    public partial class AudioDirector
    {
        /// <summary>The lines about the state of a match (the announcer's and the robots').</summary>
        public static readonly HashSet<string> MatchStateLines = new HashSet<string>
        {
            "ann_youre_losing", "ann_victory", "ann_defeat", "ann_mission_completed", "ann_enemy_eliminated", "ann_enemy_fort_destroyed",
            "ann_fort_under_attack", "ann_fort_lost", "ann_territory_captured", "ann_territory_lost", "ann_level_start", "ann_battle_start",
            "ann_nuke_explain", "ann_nuke_incoming", "ann_nuke_detected", "ann_nuke_launched",
            "vo_push", "vo_win_lines", "vo_lose_lines", "vo_victory_cheer", "vo_we_won", "vo_game_start", "vo_territory_taken", "vo_nuke_delivery",
        };

        /// <summary>The help cries' takes (vo_under_attack_repeat) that speak of losing: swapped in the playground for another take.</summary>
        public static readonly HashSet<string> LosingTakes = new HashSet<string> { "We're losing it!", "It's hopeless! We can't hold them!" };

        /// <summary>Checks: match-state lines held, and losing takes swapped, in the playground since the game started.</summary>
        public static int MatchLinesHeld { get; private set; }
        public static int LosingTakesSwapped { get; private set; }

        /// <summary>True while the Unit editor's playground runs: there is no match there.</summary>
        public static bool NoMatchHere => OzUnitEditor.Active || OzUnitEditor.IsPlayground(SceneManager.GetActiveScene());

        /// <summary>SayImpl / AnnounceImpl: true = the line is held (a match-state line in the playground).</summary>
        public static bool HoldMatchLine(string id)
        {
            if (id == null || !MatchStateLines.Contains(id) || !NoMatchHere) return false;
            MatchLinesHeld++;
            OzSoundLog.Add("dir", id, null, "HELD match-state line (the Unit editor's playground has no match)");
            return true;
        }

                                                                                                                                         
                                                                                                                                          
        bool HoldMatchLine(string id, ref string filter)
        {
            if (HoldMatchLine(id)) return true;
            if (filter == null || filter.Length < 2 || filter[0] != '=' || !LosingTakes.Contains(filter.Substring(1)) || !NoMatchHere) return false;
            var d = Def(id);
            if (d == null || d.loaded == null || d.lines == null) return false;
            var other = new List<string>();
            for (int i = 0; i < d.loaded.Count && i < d.lines.Count; i++)
                if (!string.IsNullOrEmpty(d.lines[i]) && !LosingTakes.Contains(d.lines[i]) && !other.Contains(d.lines[i])) other.Add(d.lines[i]);
            if (other.Count == 0) return false;
            string was = filter.Substring(1);
            filter = "=" + other[UnityEngine.Random.Range(0, other.Count)];
            LosingTakesSwapped++;
            OzSoundLog.Add("dir", id, null, "SWAPPED take \"" + was + "\" for \"" + filter.Substring(1) + "\" (the Unit editor's playground has no match)");
            return false;
        }
    }
}

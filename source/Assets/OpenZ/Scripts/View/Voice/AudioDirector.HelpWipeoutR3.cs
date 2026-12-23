                                                                                                                                          
                                                                                                                                             
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                
                                                                                                                                                
                                                                                                                                             
                                                  
                                                                                                                                              
                                                                                                                                           
                                                                                                                                               
                                                                                                                                                
                                                                                                                                          
                                                                                                                                              
                                                                                                                                          
                                                                                        
                                                                                                                  
                  
    public partial class AudioDirector
    {
        public static float HelpWatchedGap = 50f, HelpLossWindow = 10f;
                                                                                                                                                
                                                                                                                                                     
        public const string VictoryInstalledLine = "Victory installed. Party mode on. Cool.";
        public static float VictoryInstalledChance = 0.3f;
                                                                                                              
        public static readonly string[] HelpOwnerPair = { "For Christ's sake, do something!", "For crying out loud, do something!" };
                                                                                                       
        public static int HelpWatchedCount, HelpV13Asked, WipeSaid;
        const string HelpV13Key = "vo_under_attack_repeat#v13";
        readonly List<string> helpOwnerFirst = new List<string>();                                  // per match (a new director per level)
        bool helpOwnerDealt;
        float lastWatchedHelp = -1000f;
        const string BoomOlderFilter = "!wipe";                                                                                                        
        int cheersR3; string wipeLineR3;                                                                                                                 
        readonly Dictionary<string, List<string>> wipeBags = new Dictionary<string, List<string>>();

        /// <summary>The group lost a member in the last HelpLossWindow s (NoteLoss).</summary>
        bool HelpLosing(int id) => pressure.TryGetValue(id, out var p) && Time.unscaledTime - p.lastLoss < HelpLossWindow;

                                                                                                                                                  
                                                                                                                                                           
        bool HelpHeavyLossR5(ZObject group) => group != null && Heavy(group.Id) && HelpLosing(group.Id);

        /// <summary>Distress: the player watches this group; true = it may still cry (heavy fire, losing people, the watched gap free).</summary>
        bool HelpWatchedOk(ZObject group, float now, ZObject victim = null)
        {
            if (group == null || group.Kind == ZKind.Building || now - lastWatchedHelp < HelpWatchedGap || !Heavy(group.Id) || !(HelpLosing(group.Id) || HelpLow(victim))) return false;   // 1.5 final_fixes_r12 (A41): losing people OR the hit unit low on health (losing a duel)
            lastWatchedHelp = now; HelpWatchedCount++;
            OzSoundLog.Add("dir", "vo_under_attack_repeat", null, "HELP watched: group #" + group.Id + " under heavy fire and " + (HelpLosing(group.Id) ? "losing people" : "low on health") + " on screen");
            return true;
        }

        /// <summary>UpdateDistress: the line of this call from the 1.3 bag, or null (the older bag of all lines then). 1.5 help_line_r5: the first cry of an
        /// episode that BEGAN under heavy fire while losing people (or is so now) takes the 1.3 bag, however long it waited for the radio.</summary>
        string HelpLineR3(string id, SoundEventDef def, DistressEp d, bool heavy)
        {
            if (id != "vo_under_attack_repeat" || def == null || def.clips == null || d.level > 0 || !(d.heavyLoss || d.watched || (heavy && HelpLosing(d.id)))) return null;   // 1.5 help_line_r5 (FAILS A4): the episode's own state, not the fire when the radio opens
            var lines = new List<string>();
            foreach (var c in def.clips) if (c != null && c.res != null && c.res.Contains("_v13_") && !string.IsNullOrEmpty(c.line) && !lines.Contains(c.line)) lines.Add(c.line);
            if (lines.Count == 0) return null;
            if (!helpOwnerDealt)
            {
                helpOwnerDealt = true;
                foreach (var l in HelpOwnerPair) if (lines.Contains(l)) helpOwnerFirst.Insert(UnityEngine.Random.Range(0, helpOwnerFirst.Count + 1), l);
            }
            string line = helpOwnerFirst.Count > 0 ? helpOwnerFirst[0] : Radio.Peek(HelpV13Key, lines, false);
            if (line != null) { HelpV13Asked++; OzSoundLog.Add("dir", id, null, "HELP 1.3 line asked: " + line); }
            return line;
        }

        /// <summary>UpdateDistress: a cry went out; its line leaves the 1.3 bag too.</summary>
        void HelpLinePlayedR3(string line)
        {
            if (line == null) return;
            if (helpOwnerFirst.Remove(line)) return;
            Radio.Played(HelpV13Key, line);
        }

                                                                                                                                           
                                                                                                                              
        string BoomFilterR3(string id)
        {
            wipeLineR3 = null;
            if (cheersR3 % 2 != 0) return BoomOlderFilter;
            var d = Def(id);
            if (d == null || d.clips == null) return null;
            if (!wipeBags.TryGetValue(id, out var bag)) wipeBags[id] = bag = new List<string>();
            if (bag.Count == 0)
            {
                foreach (var c in d.clips) if (c != null && c.res != null && c.res.Contains("_v13_") && !string.IsNullOrEmpty(c.line) && !bag.Contains(c.line)) bag.Insert(UnityEngine.Random.Range(0, bag.Count + 1), c.line);
                if (bag.Count == 0) return null;
            }
            wipeLineR3 = bag[0];
            return "=" + wipeLineR3;
        }

        /// <summary>BoomTick: the cheer was said: the next cheer takes the other turn; a wipeout line leaves its bag.</summary>
        void BoomSaidR3(string id)
        {
            cheersR3++;
            if (wipeLineR3 == null) return;
            WipeSaid++;
            if (wipeBags.TryGetValue(id, out var bag)) bag.Remove(wipeLineR3);
            OzSoundLog.Add("dir", id, null, "WIPEOUT cheer: " + wipeLineR3);
            wipeLineR3 = null;
        }
    }
}

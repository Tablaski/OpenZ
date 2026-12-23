                                                                                                                                             
                                                                                                                                          
                                                                                                                                         
                                                                                                                                        
          
                                                                                                                                  
                                                                                                                           
                                                                                                                                   
                                                                                        
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                                                                                                                             
                                                                                     
    public readonly struct OzEvilCue
    {
        public readonly string Text; public readonly float Start, End; public readonly string Who;
        public OzEvilCue(string text, float start, float end) : this(OzBlueScenes.EvilZod, text, start, end) { }
        public OzEvilCue(string who, string text, float start, float end) { Who = who; Text = text; Start = start; End = end; }
    }

                                                                                                                                            
                                                                                                                         
    public sealed class OzEvilCardLine
    {
        public readonly string Id, Level, Text; public readonly float Duration, KickAt; public readonly OzEvilCue[] Cues;
        public OzEvilCardLine(string id, string level, string text, float duration, float kickAt, params OzEvilCue[] cues)
        { Id = id; Level = level; Text = text; Duration = duration; KickAt = kickAt; Cues = cues; }

        /// <summary>The cue on screen at t: the last one started (the first from the voice's start; the last holds to the end).</summary>
        public string CueAt(float t)
        {
            string s = Cues[0].Text;
            for (int i = 1; i < Cues.Length; i++) if (t >= Cues[i].Start) s = Cues[i].Text;
            return s;
        }

                                                                                                                                                
        public string WhoAt(float t)
        {
            string w = Cues[0].Who;
            for (int i = 1; i < Cues.Length; i++) if (t >= Cues[i].Start) w = Cues[i].Who;
            return string.IsNullOrEmpty(w) ? OzBlueScenes.EvilZod : w;
        }

                                                                                                                                              
        public bool Pending => Duration <= 0f;
        /// <summary>1.3 item 30: more than one speaker (an exchange: BS-01, then EvilZod).</summary>
        public bool Exchange { get { foreach (var c in Cues) if (c.Who != OzBlueScenes.EvilZod) return true; return false; } }
    }

    public static class OzEvilCardLines
    {
        public const string VoicePath = "OpenZ/Blue/Voice/";
        /// <summary>The camera eases in to his close-up before his first word (s), and holds it this long after his last.</summary>
        public const float Preroll = 0.45f, Tail = 0.6f;

        /// <summary>The seven lines (the cue times: 0.12 s before the measured first word of each sentence).</summary>
        public static readonly OzEvilCardLine[] All =
        {
            new OzEvilCardLine("evil_card_L02_1", "L02", "Sand, sun, and scrap metal! The way I like it!", 4.417f, 1.53f,
                new OzEvilCue("Sand, sun, and scrap metal!", 0f, 2.78f), new OzEvilCue("The way I like it!", 2.78f, 4.417f)),
            new OzEvilCardLine("evil_card_L02_2", "L02", "The desert, where red robots come to rust!", 3.937f, 2.95f,
                new OzEvilCue("The desert, where red robots come to rust!", 0f, 3.937f)),
                                                                                                                                                      
            // (BS-01 from 0, EvilZod from 0.12 s before his first word) from the measured words, as for the lines above.
            new OzEvilCardLine("evil_card_L07_1", "L07", "Sir! The floor is lava! Oh, cut the crap and go win it. And bring me a burger!", 6.007f, 3.45f,
                new OzEvilCue(OzBlueScenes.Sidekick, "Sir! The floor is lava!", 0f, 1.96f), new OzEvilCue(OzBlueScenes.EvilZod, "Oh, cut the crap and go win it. And bring me a burger!", 1.96f, 6.007f)),
            new OzEvilCardLine("evil_card_L16_1", "L16", "Welcome to the jungle! Paint it blue!", 3.377f, 2.43f,
                new OzEvilCue("Welcome to the jungle!", 0f, 2.06f), new OzEvilCue("Paint it blue!", 2.06f, 3.377f)),
            new OzEvilCardLine("evil_card_L16_2", "L16", "Clear that jungle! I want a parking lot by lunch!", 3.617f, 2.67f,
                new OzEvilCue("Clear that jungle!", 0f, 1.30f), new OzEvilCue("I want a parking lot by lunch!", 1.30f, 3.617f)),
            new OzEvilCardLine("evil_card_L16_3", "L16", "Jungle with crocs? I prefer sharks with lasers!", 4.657f, 3.49f,
                new OzEvilCue("Jungle with crocs?", 0f, 2.40f), new OzEvilCue("I prefer sharks with lasers!", 2.40f, 4.657f)),
            new OzEvilCardLine("evil_card_L17_1", "L17", "This city needs a new mayor! Me! And you found one!", 4.977f, 2.57f,
                new OzEvilCue("This city needs a new mayor!", 0f, 2.50f), new OzEvilCue("Me! And you found one!", 2.50f, 4.977f)),
            new OzEvilCardLine("evil_card_L17_2", "L17", "One city, two armies, zero parking spaces! Let's fix that!", 5.137f, 4.27f,
                new OzEvilCue("One city, two armies, zero parking spaces!", 0f, 3.86f), new OzEvilCue("Let's fix that!", 3.86f, 5.137f)),
                                                                                                                                                   
            // other levels; the cue times (0.12 s before each sentence's first measured word) and the jolt (0.05 s before the stressed word) from the
            // takes' measured words, as the lines above (evil_card_L18_2 stays on him: every level's second line).
            new OzEvilCardLine("evil_card_L18_1", "L18", "A bridge too far? I blew up three! On purpose!", 4.337f, 3.03f,
                new OzEvilCue("A bridge too far?", 0f, 1.66f), new OzEvilCue("I blew up three! On purpose!", 1.66f, 4.337f)),
            new OzEvilCardLine("evil_card_L18_2", "L18", "Wrong button? There is no wrong button!", 3.217f, 1.87f,
                new OzEvilCue("Wrong button?", 0f, 1.26f), new OzEvilCue("There is no wrong button!", 1.26f, 3.217f)),
                                                                                                                                           
            // the cue times (0.12 s before each sentence's first measured word) and the jolt (0.05 s before the stressed word) from the takes'
            // measured words, as the lines above (evil_card_L10_2 stays on him: every level's second line).
            new OzEvilCardLine("evil_card_L10_1", "L10", "Tonight, hell freezes over!", 2.817f, 1.35f,
                new OzEvilCue("Tonight, hell freezes over!", 0f, 2.817f)),
            new OzEvilCardLine("evil_card_L10_2", "L10", "Winter is coming... Freeze well!", 3.617f, 2.43f,
                new OzEvilCue("Winter is coming...", 0f, 2.36f), new OzEvilCue("Freeze well!", 2.36f, 3.617f)),
        };

                                                                                                                                               
                                                                                                                                          
                                                                                                                                         
                                                                                                                                              
        public static bool StaysOnHim(OzEvilCardLine l) => l != null && l.Id.EndsWith("_2");

        /// <summary>The lines of a level, in the table's order (two, three for the jungle; none for an unknown level).</summary>
        public static List<OzEvilCardLine> ForLevel(string level)
        {
            var l = new List<OzEvilCardLine>(3);
            foreach (var x in All) if (x.Level == level) l.Add(x);
            return l;
        }

                                                                                                                                            
                                                                                      
        public static OzEvilCardLine Pick(string level) => Pick(level, Random.value);
        /// <summary>The pick for a draw r in [0, 1] among the level's N lines: r split into N equal parts, one a line (two lines: the
        /// halves; three: the thirds); r = 1 is the last line.</summary>
        public static OzEvilCardLine Pick(string level, float r)
        {
            var lines = ForLevel(level); lines.RemoveAll(x => x.Pending);                                       // 1.3 item 30
            if (lines.Count == 0) return null;
            return lines[Mathf.Clamp((int)(r * lines.Count), 0, lines.Count - 1)];
        }

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        /// <summary>The line's voice clip (loaded once).</summary>
        public static AudioClip Clip(OzEvilCardLine l)
        {
            if (l == null) return null;
            if (clips.TryGetValue(l.Id, out var c) && c) return c;
            c = Resources.Load<AudioClip>(VoicePath + l.Id);
            if (c && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
            clips[l.Id] = c;
            return c;
        }
    }
}

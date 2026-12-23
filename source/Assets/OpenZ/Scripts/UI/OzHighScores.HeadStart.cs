using System;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                 
                                                                                                                                    
                                                                                                                              
                                                                                                                               
                                                                      
       
                                                                                                                                 
                                                                                                                               
                                                                                                                           
                                                                                                                                 
                                                                                      
       
                                                                                                                              
                                                            
                  
    public static partial class OzHighScores
    {
        /// <summary>The switch. Off = 1.5's count (no head start, no recount of a file from before).</summary>
        public static bool HeadStartOn = true;
        /// <summary>Seconds of mission time with no speed points lost, per difficulty.</summary>
        public const int HeadStartEasy = 0, HeadStartMedium = 60, HeadStartHard = 120, HeadStartMayhem = 180, HeadStartAi2026 = 90;                                                              
                                                                                                                         
        public const int FileVersion = 2;

        static readonly GameDifficulty[] HeadStartOrder = { GameDifficulty.Easy, GameDifficulty.Medium, GameDifficulty.Ai2026, GameDifficulty.Hard, GameDifficulty.Mayhem };   // 1.6 kit ai16_2026

        /// <summary>The head start of a difficulty in seconds (0 while the switch is off). The end screen passes the difficulty
        /// the match is shown and tabled as (ZGame.ShownDifficulty), so a table and its head start always agree.</summary>
        public static int HeadStart(GameDifficulty d)
        {
            if (!HeadStartOn) return 0;
            return d == GameDifficulty.Mayhem ? HeadStartMayhem : d == GameDifficulty.Hard ? HeadStartHard : d == GameDifficulty.Ai2026 ? HeadStartAi2026 : d == GameDifficulty.Medium ? HeadStartMedium : HeadStartEasy;
        }

        /// <summary>The speed part of a victory: 9 000 minus 5 for every whole second after the head start, never below 0.</summary>
        public static int SpeedPart(int seconds, int headStartSeconds)
            => Math.Max(0, SpeedMax - SpeedPerSecond * Math.Max(0, Math.Max(0, seconds) - Math.Max(0, headStartSeconds)));

        /// <summary>The points a victory of this mission time gains on this difficulty against 1.5's count (0 while the switch is off).</summary>
        public static int SpeedGain(int seconds, GameDifficulty d) => SpeedPart(seconds, HeadStart(d)) - SpeedPart(seconds, 0);

                                      
        static string Clock(int s) => (s / 60) + ":" + (s % 60).ToString("00");

                                                                                                                                       
                                                                                                      
        public static string SpeedRule(GameDifficulty d)
        {
            int h = HeadStart(d);
            return Group(SpeedMax) + " minus " + SpeedPerSecond + " per second" + (h > 0 ? " after the first " + Clock(h) + " on " + OpenZDifficulty.Label(d) : "") + ", for a victory";
        }

                                                                                                                                                                       
        public static string HeadStartLine()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var d in HeadStartOrder) { if (sb.Length > 0) sb.Append(" · "); sb.Append(OpenZDifficulty.Label(d)).Append(' ').Append(Clock(HeadStart(d))); }
            return sb.ToString();
        }

                                                                                                                                                    
        public static GameDifficulty? DifficultyOf(string label)
        {
            foreach (var d in HeadStartOrder) if (OpenZDifficulty.Label(d) == label) return d;
            return null;
        }

        static int recountedEntries, recountedTables;

        /// <summary>Data (the file read): a table of a file from before gets its victories counted again with the head start of
        /// its difficulty. Called once per table before the table is sorted.</summary>
        static void RecountOld(OzScoreTable t, int fileVersion)
        {
            if (!HeadStartOn || fileVersion >= FileVersion || t == null || t.entries == null) return;
            var d = DifficultyOf(t.difficulty); if (d == null) return;
            bool any = false;
            foreach (var e in t.entries)
            {
                if (e == null || e.score < VictoryPoints) continue;                                         // only a victory has a speed part
                int gain = SpeedGain(e.seconds, d.Value); if (gain <= 0) continue;
                e.score = Math.Min(VictoryPoints + SpeedMax + CombatMax + TerritoryMax, e.score + gain);
                recountedEntries++; any = true;
            }
            if (any) recountedTables++;
        }

        /// <summary>Data (the file read): the file is marked as counted with the head start (written at the next new entry).</summary>
        static void MarkCounted(OzScoreFile f)
        {
            if (!HeadStartOn || f == null || f.version >= FileVersion) { recountedEntries = recountedTables = 0; return; }
            if (recountedEntries > 0)
                Debug.Log($"[OpenZ Scores] a table file from before 1.6: {recountedEntries} victories in {recountedTables} tables counted again with the difficulty head start ({HeadStartLine()}); file version {FileVersion} from the next entry on");
            f.version = FileVersion; recountedEntries = recountedTables = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void BootHeadStart()
        {
            HeadStartOn = true; recountedEntries = recountedTables = 0;
            if (!OzRelease.IsRelease)
            {
                try
                {
                    var a = Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length; i++)
                        if (string.Equals(a[i], "-ozrankclock", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) HeadStartOn = a[i + 1].Trim() != "0";
                }
                catch (Exception) { }
            }
            Debug.Log($"[OpenZ Scores] difficulty head start on the speed clock {(HeadStartOn ? "on: " + HeadStartLine() : "OFF (as 1.5)")}");
        }
    }
}

using System;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// The speed part of the score gets a head start by difficulty: the clock that takes 5 points a second starts
    /// only after the first 0:00 (EASY), 1:00 (MEDIUM), 2:00 (HARD) or 3:00 (MAYHEM) of mission time. The ceiling stays 9 000
    /// (25 000 in all), the ranks stay where they are. A fast MAYHEM win (about 7 minutes, every zone, more kills than losses)
    /// now reaches GENERAL; an EASY win is counted exactly as before.
    ///
    /// A table file from before (version 1) is counted again when it is read: every victory gets the speed points the head start
    /// of its table's difficulty gives for its stored mission time (the same as counting it again from its stored parts: time,
    /// kills, losses, zones). Every entry of a table won after the head start ran out gets the same points, so their order
    /// stays; a win shorter than the head start gets 5 a second it lasted, and the table is sorted best first again. The file is
    /// then marked version 2 (written at the next new entry) and never counted twice.
    ///
    /// Switch: HeadStartOn (default on). Off = 1.5's count exactly (no head start, a file from before stays as it is). A test
    /// player (never the release exe) takes -ozrankclock 0.
    /// </summary>
    public static partial class OzHighScores
    {
        /// <summary>The switch. Off = 1.5's count (no head start, no recount of a file from before).</summary>
        public static bool HeadStartOn = true;
        /// <summary>Seconds of mission time with no speed points lost, per difficulty.</summary>
        public const int HeadStartEasy = 0, HeadStartMedium = 60, HeadStartHard = 120, HeadStartMayhem = 180, HeadStartAi2026 = 90;   // 1.6 kit ai16_2026: 2026 AI 1:30, between MEDIUM and HARD
        /// <summary>The table file's version from this kit on: 2 = its scores are counted with the head start.</summary>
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

        /// <summary>"3:00".</summary>
        static string Clock(int s) => (s / 60) + ":" + (s % 60).ToString("00");

        /// <summary>The end screen's speed line, plain words: "9 000 minus 5 per second after the first 3:00 on MAYHEM, for a victory"
        /// (EASY, or the switch off: "9 000 minus 5 per second, for a victory", as in 1.5).</summary>
        public static string SpeedRule(GameDifficulty d)
        {
            int h = HeadStart(d);
            return Group(SpeedMax) + " minus " + SpeedPerSecond + " per second" + (h > 0 ? " after the first " + Clock(h) + " on " + OpenZDifficulty.Label(d) : "") + ", for a victory";
        }

        /// <summary>The head starts in one line (the deviation row): "EASY 0:00 · MEDIUM 1:00 · 2026 AI 1:30 · HARD 2:00 · MAYHEM 3:00" (1.6 kit ai16_2026).</summary>
        public static string HeadStartLine()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var d in HeadStartOrder) { if (sb.Length > 0) sb.Append(" · "); sb.Append(OpenZDifficulty.Label(d)).Append(' ').Append(Clock(HeadStart(d))); }
            return sb.ToString();
        }

        /// <summary>The difficulty of a table by its stored name (EASY, MEDIUM, 2026 AI, HARD, MAYHEM); null for a name it does not know.</summary>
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

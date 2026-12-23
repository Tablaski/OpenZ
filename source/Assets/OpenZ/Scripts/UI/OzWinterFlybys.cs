                                                                                                                                      
                                                                                                                                       
                                    
  
                                                                                                                                        
                                                                                                                                         
                                                                                                                                     
                                                                                                                                      
                                                                                                                
  
                                                                                                               
                                                                                                                              
  
                                                                                                                                         
                                                                                                                                      
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenZ
{
    public static class OzWinterFlybys
    {
        /// <summary>The one switch: false = no winter rule (the three still play in level 10's turn of the rotation).</summary>
        public static bool On = true;
        /// <summary>The level whose menu flybys are the winter ones (its Resources/OpenZ/Menu/&lt;id&gt;_preview_2 .. _4).</summary>
        public const string Level = "L10";
        /// <summary>The three films, by clip name: the shuttle flyby, the polar night, the sunset storm.</summary>
        public static readonly string[] Films = { "L10_preview_2", "L10_preview_3", "L10_preview_4" };
        /// <summary>The launch argument for a fake date (yyyy-MM-dd).</summary>
        public const string DateArg = "-ozmenudate";

        // ------------------------------------------------------------------ the date rule (pure)
                                                                                                
        public static bool IsWinter(DateTime d) => d.Month == 12 || d.Month == 1;

        /// <summary>The level index whose flyby opens the main menu: in the winter window the winter level when it is in the rotation and can
        /// play its video (canPlay), else usualFirst (the menu's own pick, unchanged).</summary>
        public static int FirstLevel(DateTime date, IList<string> levelIds, Func<int, bool> canPlay, int usualFirst)
        {
            if (!On || !IsWinter(date) || levelIds == null) return usualFirst;
            for (int i = 0; i < levelIds.Count; i++) if (levelIds[i] == Level && (canPlay == null || canPlay(i))) return i;
            return usualFirst;
        }

        /// <summary>The menu's flyby shuffle (UI/OzLevelPreview.cs, moved here unchanged so its test runs outside Unity): a new random order;
        /// notFirst (the flyby that just played) never opens it.</summary>
        public static void Shuffle<T>(IList<T> list, Random rng, T notFirst) where T : class
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var c = list[i]; list[i] = list[j]; list[j] = c; }
            if (list.Count > 1 && ReferenceEquals(list[0], notFirst)) { list[0] = list[list.Count - 1]; list[list.Count - 1] = notFirst; }
        }

        // ------------------------------------------------------------------ the date of this launch
        /// <summary>A fake date for this launch (yyyy-MM-dd; empty = the PC's local date). Filled from -ozmenudate; checks may set it
        /// before the main menu opens.</summary>
        public static string FakeDate = "";
        static bool argsRead;
        static void ReadArgs()
        {
            if (argsRead) return; argsRead = true;
            try
            {
                var a = Environment.GetCommandLineArgs();
                for (int i = 0; i + 1 < a.Length; i++) if (string.Equals(a[i], DateArg, StringComparison.OrdinalIgnoreCase)) FakeDate = a[i + 1];
            }
            catch (Exception) { }
        }

        public static bool TryParseDate(string s, out DateTime d) => DateTime.TryParseExact((s ?? "").Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);

        /// <summary>The date the rule reads: the fake date when one is set and valid, else the local date now.</summary>
        public static DateTime Today(out string why)
        {
            ReadArgs();
            if (FakeDate.Length > 0)
            {
                if (TryParseDate(FakeDate, out var f)) { why = "FAKE date " + FakeDate.Trim() + " (" + DateArg + ")"; return f; }
                why = "the local date (the fake date '" + FakeDate + "' is not yyyy-MM-dd: ignored)"; return DateTime.Now;
            }
            why = "the local date"; return DateTime.Now;
        }

                                                                                                        
                                                                                                                                               
        public static bool FirstTaken;
        /// <summary>The log line of that pick (checks read it: look file 'get OzWinterFlybys.LastLine').</summary>
        public static string LastLine = "";
                                                                                                            
        public static string FirstClip = "";

        // ------------------------------------------------------------------ the small date test (also run by the game at the first pick)
        public static string DateSelfTest()
        {
            int bad = 0, n = 0; var sb = new System.Text.StringBuilder();
            foreach (int y in new[] { 2026, 2027, 2028 })
            {
                Check(new DateTime(y, 11, 30), false, ref bad, ref n, sb); Check(new DateTime(y, 12, 1), true, ref bad, ref n, sb);
                Check(new DateTime(y, 12, 31), true, ref bad, ref n, sb); Check(new DateTime(y, 1, 1), true, ref bad, ref n, sb);
                Check(new DateTime(y, 1, 31), true, ref bad, ref n, sb); Check(new DateTime(y, 2, 1), false, ref bad, ref n, sb);
                Check(new DateTime(y, 7, 15), false, ref bad, ref n, sb); Check(new DateTime(y, 11, 30, 23, 59, 59), false, ref bad, ref n, sb);
                Check(new DateTime(y, 12, 1, 0, 0, 0), true, ref bad, ref n, sb); Check(new DateTime(y, 1, 31, 23, 59, 59), true, ref bad, ref n, sb);
                Check(new DateTime(y, 2, 1, 0, 0, 0), false, ref bad, ref n, sb); Check(new DateTime(y, 2, DateTime.DaysInMonth(y, 2)), false, ref bad, ref n, sb);
            }
            return (bad == 0 ? "OK" : "FAIL") + ": winter date test, " + n + " dates, " + bad + " wrong" + sb;
        }
        static void Check(DateTime d, bool want, ref int bad, ref int n, System.Text.StringBuilder sb)
        {
            n++; if (IsWinter(d) != want) { bad++; sb.Append("; ").Append(d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(" should be ").Append(want ? "winter" : "not winter"); }
        }
    }
}

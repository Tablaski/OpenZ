using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// 1.6 kit rank16_general: the checks of the difficulty head start on the speed clock (OzHighScores.HeadStart.cs), run by
    /// OzHighScoresProof.Report (menu OpenZ/QC/High Scores Proof (numbers)). No scene, no Play mode; files of their own in the
    /// temporary folder.
    ///  5. Head starts EASY 0, MEDIUM 60, HARD 120, MAYHEM 180 s; the speed clock's edges (MAYHEM 3:00 = 9 000, 3:01 = 8 995,
    ///     33:00 = 0; HARD 30:00 = 600; EASY = 1.5's count).
    ///  6. A MAYHEM win in 7:06 with every zone and 60 % of the losses on the enemy side: 10 000 + 7 770 + 1 800 + 3 000 = 22 570
    ///     GENERAL (1.5: 21 670 LIEUTENANT GENERAL). The same win on EASY stays 21 670 LIEUTENANT GENERAL.
    ///  7. The end screen's speed line names the head start (MAYHEM) and is 1.5's line on EASY.
    ///  8. A 1.5 table file (version 1) with the reported L18 MAYHEM top 5 (21 682 7:06, 21 564 8:05, 21 402 7:29, 21 086 7:08,
    ///     20 852 8:48) reads 22 582 / 22 464 / 22 302 GENERAL, 21 986 / 21 752 LIEUTENANT GENERAL, same order; an EASY table
    ///     unchanged, a MEDIUM entry +300, a HARD one +600; a MAYHEM win shorter than 3:00 gains 5 a second it lasted and the
    ///     table reads best first again; written as version 2; read again it is not counted twice.
    ///  9. The switch off: no head start, the 1.5 file reads as it is.
    /// </summary>
    public static partial class OzHighScoresProof
    {
        static string Rows(System.Collections.Generic.IReadOnlyList<OzScoreEntry> list)
        {
            var sb = new StringBuilder();
            foreach (var e in list) { if (sb.Length > 0) sb.Append(' '); sb.Append('E').Append(e.kills).Append(':').Append(e.score).Append('/').Append(e.seconds).Append(':').Append(OzHighScores.Rank(e.score)); }
            return sb.ToString();
        }

        const string OldFile = "{\"version\":1,\"tables\":["
            + "{\"level\":\"L18\",\"difficulty\":\"MAYHEM\",\"entries\":["
            +   "{\"score\":21682,\"seconds\":426,\"kills\":1},{\"score\":21564,\"seconds\":485,\"kills\":2},{\"score\":21402,\"seconds\":449,\"kills\":3},"
            +   "{\"score\":21086,\"seconds\":428,\"kills\":4},{\"score\":20852,\"seconds\":528,\"kills\":5}]},"
            + "{\"level\":\"L18\",\"difficulty\":\"EASY\",\"entries\":[{\"score\":20000,\"seconds\":500,\"kills\":6}]},"
            + "{\"level\":\"L02\",\"difficulty\":\"MEDIUM\",\"entries\":[{\"score\":19901,\"seconds\":754,\"kills\":7}]},"
            + "{\"level\":\"L02\",\"difficulty\":\"HARD\",\"entries\":[{\"score\":15000,\"seconds\":900,\"kills\":8}]},"
            + "{\"level\":\"L07\",\"difficulty\":\"MAYHEM\",\"entries\":[{\"score\":21500,\"seconds\":100,\"kills\":9},{\"score\":21300,\"seconds\":300,\"kills\":10}]}]}";

        static void HeadStartChecks(Action<string, bool, string> Check)
        {
            bool was = OzHighScores.HeadStartOn;
            var E = GameDifficulty.Easy; var M = GameDifficulty.Medium; var H = GameDifficulty.Hard; var X = GameDifficulty.Mayhem;
            string path = Path.Combine(Application.temporaryCachePath, "oz_highscores_proof_headstart.json");
            try
            {
                OzHighScores.HeadStartOn = true;
                // 5. head starts and the clock's edges
                Check("head starts EASY 0 / MEDIUM 60 / 2026 AI 90 / HARD 120 / MAYHEM 180 s", OzHighScores.HeadStart(E) == 0 && OzHighScores.HeadStart(M) == 60 && OzHighScores.HeadStart(GameDifficulty.Ai2026) == 90 && OzHighScores.HeadStart(H) == 120 && OzHighScores.HeadStart(X) == 180,
                      $"{OzHighScores.HeadStart(E)} {OzHighScores.HeadStart(M)} {OzHighScores.HeadStart(H)} {OzHighScores.HeadStart(X)}");
                int h = OzHighScores.HeadStart(X);
                int s1 = OzHighScores.Score(true, 179.9, 0, 0, 0, 0, h).speed, s2 = OzHighScores.Score(true, 180, 0, 0, 0, 0, h).speed, s3 = OzHighScores.Score(true, 181, 0, 0, 0, 0, h).speed;
                int s4 = OzHighScores.Score(true, 1979, 0, 0, 0, 0, h).speed, s5 = OzHighScores.Score(true, 1980, 0, 0, 0, 0, h).speed, s6 = OzHighScores.Score(true, 1800, 0, 0, 0, 0, OzHighScores.HeadStart(H)).speed;
                int s7 = OzHighScores.Score(false, 300, 0, 0, 0, 0, h).speed;
                Check("speed clock edges", s1 == 9000 && s2 == 9000 && s3 == 8995 && s4 == 5 && s5 == 0 && s6 == 600 && s7 == 0, $"MAYHEM 2:59 {s1}, 3:00 {s2}, 3:01 {s3}, 32:59 {s4}, 33:00 {s5}; HARD 30:00 {s6}; a defeat {s7}");
                bool easySame = true;
                foreach (double t in new[] { 0.0, 59.9, 426.4, 754.9, 1799.0, 2000.0 }) easySame &= OzHighScores.Score(true, t, 42, 18, 6, 7, OzHighScores.HeadStart(E)).total == OzHighScores.Score(true, t, 42, 18, 6, 7).total;
                Check("EASY = 1.5's count", easySame, easySame ? "same" : "differs");

                // 6. the reported kind of win
                var mx = OzHighScores.Score(true, 426.4, 60, 40, 14, 14, OzHighScores.HeadStart(X));
                var ez = OzHighScores.Score(true, 426.4, 60, 40, 14, 14, OzHighScores.HeadStart(E));
                Check("MAYHEM 7:06, every zone, 60 % = 22 570 GENERAL", mx.total == 22570 && mx.speed == 7770 && mx.combat == 1800 && mx.territory == 3000 && OzHighScores.Rank(mx.total) == "GENERAL",
                      $"{mx.victory}+{mx.speed}+{mx.combat}+{mx.territory}={mx.total} {OzHighScores.Rank(mx.total)}");
                Check("the same win on EASY = 21 670 LIEUTENANT GENERAL", ez.total == 21670 && OzHighScores.Rank(ez.total) == "LIEUTENANT GENERAL", $"{ez.total} {OzHighScores.Rank(ez.total)}");

                // 7. the end screen's speed line
                string lx = OzHighScores.SpeedRule(X), le = OzHighScores.SpeedRule(E), lm = OzHighScores.SpeedRule(M);
                Check("speed line names the head start", lx == "9 000 minus 5 per second after the first 3:00 on MAYHEM, for a victory" && le == "9 000 minus 5 per second, for a victory"
                      && lm == "9 000 minus 5 per second after the first 1:00 on MEDIUM, for a victory", $"\"{lx}\" / \"{lm}\" / \"{le}\"");

                // 8. a 1.5 file
                File.WriteAllText(path, OldFile, new UTF8Encoding(false));
                OzHighScores.UseFile(path);
                string may = Rows(OzHighScores.Top("L18", X));
                const string mayWant = "E1:22582/426:GENERAL E2:22464/485:GENERAL E3:22302/449:GENERAL E4:21986/428:LIEUTENANT GENERAL E5:21752/528:LIEUTENANT GENERAL";
                Check("the reported L18 MAYHEM top 5, counted again", may == mayWant, may);
                string easy = Rows(OzHighScores.Top("L18", E)), med = Rows(OzHighScores.Top("L02", M)), hard = Rows(OzHighScores.Top("L02", H)), l07 = Rows(OzHighScores.Top("L07", X));
                Check("EASY same, MEDIUM +300, HARD +600", easy == "E6:20000/500:MAJOR GENERAL" && med == "E7:20201/754:MAJOR GENERAL" && hard == "E8:15600/900:LIEUTENANT COLONEL", $"{easy} | {med} | {hard}");
                Check("a win shorter than the head start gains 5 a second; best first again", l07 == "E10:22200/300:GENERAL E9:22000/100:GENERAL", l07);
                int place = OzHighScores.Submit("L18", X, new OzScoreEntry { kills = 11, score = 20000, seconds = 600 });   // the next write of the file
                string written = File.ReadAllText(path);
                Check("written as version 2", place == 6 && System.Text.RegularExpressions.Regex.IsMatch(written, "\"version\"\\s*:\\s*2"), "place " + place + ", " + (written.Contains("\"version\": 2") ? "version 2" : "no version 2"));
                OzHighScores.UseFile(path);                                                                   // read again from the file: no second count
                string again = Rows(OzHighScores.Top("L18", X));
                Check("read again: not counted twice", again.StartsWith(mayWant + " E11:20000/600", StringComparison.Ordinal) && Rows(OzHighScores.Top("L02", M)) == med, again);

                // 9. the switch off
                OzHighScores.HeadStartOn = false;
                File.WriteAllText(path, OldFile, new UTF8Encoding(false));
                OzHighScores.UseFile(path);
                string off = Rows(OzHighScores.Top("L18", X));
                Check("switch off: no head start, a 1.5 file as it is", OzHighScores.HeadStart(X) == 0 && OzHighScores.Score(true, 426.4, 60, 40, 14, 14, OzHighScores.HeadStart(X)).total == 21670
                      && off.StartsWith("E1:21682/426", StringComparison.Ordinal) && OzHighScores.SpeedRule(X) == "9 000 minus 5 per second, for a victory", off);
            }
            catch (Exception ex) { Check("the head start checks ran without an error", false, ex.GetType().Name + ": " + ex.Message); }
            finally
            {
                OzHighScores.HeadStartOn = was;
                OzHighScores.UseFile(null);
                try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
            }
        }
    }
}

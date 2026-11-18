using System.Text.RegularExpressions;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit rank16_general, round 2 (critic 27 Nov): a wrapped tooltip line broke "SERGEANT 4 000" into "SERGEANT 4" and
    /// "000 ...". Score and rank texts now hold their numbers together with a no-break space (U+00A0): the thousands space
    /// ("4 000"), the space between a word and its number ("SERGEANT 4 000", "Speed 8 750") and the spaces inside a rank name
    /// ("LIEUTENANT GENERAL"). A line may still wrap at " · " and at every other space. The words and numbers do not change.
    /// Used by the ladder tooltip, the end screen's score hover, its table hover and BEST note, and the menu's best chip. The
    /// stored file, the table cells and the deviation row keep plain spaces.
    /// Switch: NoBreakOn (default on). Off = the plain spaces of round 1.
    /// </summary>
    public static partial class OzHighScores
    {
        /// <summary>The switch. Off = plain spaces (a tooltip may break inside a number again).</summary>
        public static bool NoBreakOn = true;
        /// <summary>The no-break space.</summary>
        public const char NoBreakSpace = ' ';

        static readonly Regex NoBreakDigits = new Regex(@"(?<=\d) (?=\d{3}(?!\d))", RegexOptions.CultureInvariant);
        static readonly Regex NoBreakWordNumber = new Regex(@"(?<=[A-Za-z]) (?=\d)", RegexOptions.CultureInvariant);
        static readonly string[] RankNamesWithSpace = { "LIEUTENANT GENERAL", "MAJOR GENERAL", "BRIGADIER GENERAL", "LIEUTENANT COLONEL", "SERGEANT MAJOR", "STAFF SERGEANT" };

        /// <summary>"SERGEANT 4 000 · STAFF SERGEANT 6 000" with no-break spaces inside each "name number" (the " · " stays breakable).</summary>
        public static string NoBreak(string s)
        {
            if (!NoBreakOn || string.IsNullOrEmpty(s)) return s;
            s = NoBreakDigits.Replace(s, NoBreakSpace.ToString());
            s = NoBreakWordNumber.Replace(s, NoBreakSpace.ToString());
            foreach (var n in RankNamesWithSpace) if (s.Contains(n)) s = s.Replace(n, n.Replace(' ', NoBreakSpace));
            return s;
        }
    }
}

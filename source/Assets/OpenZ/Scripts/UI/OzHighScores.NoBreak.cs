using System.Text.RegularExpressions;

namespace OpenZ
{
                 
                                                                                                                            
                                                                                                                           
                                                                                                                              
                                                                                                                             
                                                                                                                              
                                                                             
                                                                          
                  
    public static partial class OzHighScores
    {
        /// <summary>The switch. Off = plain spaces (a tooltip may break inside a number again).</summary>
        public static bool NoBreakOn = true;
        /// <summary>The no-break space.</summary>
        public const char NoBreakSpace = ' ';

        static readonly Regex NoBreakDigits = new Regex(@"(?<=\d) (?=\d{3}(?!\d))", RegexOptions.CultureInvariant);
        static readonly Regex NoBreakWordNumber = new Regex(@"(?<=[A-Za-z]) (?=\d)", RegexOptions.CultureInvariant);
        static readonly string[] RankNamesWithSpace = { "LIEUTENANT GENERAL", "MAJOR GENERAL", "BRIGADIER GENERAL", "LIEUTENANT COLONEL", "SERGEANT MAJOR", "STAFF SERGEANT" };

                                                                                                                                                  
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

using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                       
                                                                                                                                             
                                                                                                                               
                                                                                                                           
                                                                                                                                            
                                                                                                                                              
                                                                                                                       
                                                                                                                                           
                                                                                                                                          
                                                                            
                                                      
                  
    public static class OzScoreSides
    {
        public const int Red = 0, Blue = 1;
        /// <summary>The rows' tags: the generals' names of the faction screen without GENERAL.</summary>
        public static readonly string[] Tag = { "ZOD", "EVILZOD" };

        /// <summary>The side of a human team: blue = 1, anything else = 0 (red).</summary>
        public static int Of(Team human) => human == Team.Blue ? Blue : Red;

        /// <summary>The side an entry was won with: 1 only for blue; an older entry (no side), null or any other number = 0 (red).</summary>
        public static int Side(OzScoreEntry e) => e != null && e.side == Blue ? Blue : Red;

                                                  
        public static string TagOf(OzScoreEntry e) => Tag[Side(e)];

        /// <summary>The tag's chip: the side's team paint (OzUi.Red / OzUi.Blue), never swapped.</summary>
        public static Color Paint(int side) => side == Blue ? (Color)OzUi.Blue : (Color)OzUi.Red;

        /// <summary>The side's text colour (OzUi.RedText / OzUi.BlueText, as the battlefield screen's GENERAL ZOD / GENERAL EVILZOD).</summary>
        public static Color Text(int side) => side == Blue ? (Color)OzUi.BlueText : (Color)OzUi.RedText;

        /// <summary>The tag as rich text in the side's text colour (the end screen's TOP 10 tooltip).</summary>
        public static string Rich(OzScoreEntry e)
        {
            int s = Side(e);
            return "<color=" + OzUi.Hex(s == Blue ? OzUi.BlueText : OzUi.RedText) + ">" + Tag[s] + "</color>";
        }

        /// <summary>The end screen's table entry (the only place an entry is made): the result as the end screen shows it, and the side of
        /// the human player who won it. missionSeconds is the mission time (whole seconds are kept, as before).</summary>
        public static OzScoreEntry Entry(int score, double missionSeconds, int kills, int losses, int built, int zones, int zonesTotal, Team human)
            => new OzScoreEntry { score = score, seconds = (int)missionSeconds, kills = kills, losses = losses, built = built, zones = zones, zonesTotal = zonesTotal, side = Of(human) };
    }
}

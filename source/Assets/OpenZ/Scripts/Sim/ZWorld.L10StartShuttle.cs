                                                                                                                                           
                                                                                                                    
                                                                                              
                                                                                                                                        
                                                                                                                                             
                                                                                                              
                                                                                                                                       
                                                                                                                                        
                                                                                                                                            
                                                                                           
                                                                                                                                        
using System;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        public static bool L10StartShuttleDeviation = true;
        /// <summary>The SHUTTLE box's answer for this level start (ZGame: level 10, EASY / MEDIUM, the box on); consumed by the world made next.</summary>
        public static bool L10StartShuttle = false;
        /// <summary>Red: the intro's rest point (tile x, tile y, heading deg; 0 = east, 90 = south).</summary>
        public static readonly int[] L10RedShuttleSpot = { 55, 102, 68 };
        bool l10Wanted; int[] l10Spot; Team l10Team;
        public ZObject L10FortShuttle { get; private set; }
        public string L10ShuttleWhy { get; private set; } = "";
        public int L10ShuttlesMade { get; private set; }
        public bool L10ShuttleHidden { get; private set; }

        /// <summary>ZWorld.Create hook, after level 18's: level 10's box ship by the player's fort.</summary>
        void AddL10Shuttle()
        {
            bool want = L10StartShuttle; L10StartShuttle = false;                                       // one shot: a later world (a check, another level) never sees it
            l10Wanted = false; L10FortShuttle = null; L10ShuttleWhy = ""; L10ShuttlesMade = 0; L10ShuttleHidden = false;
            if (!want) return;
            if (!L10StartShuttleDeviation || !ShuttlePlayableDeviation || !ShuttleOn) { L10ShuttleWhy = "a switch is off"; return; }
            if (ShuttleTeam != Team.Red && ShuttleTeam != Team.Blue) { L10ShuttleWhy = "no player team"; return; }
            l10Wanted = true; l10Team = ShuttleTeam;
            L10Make();
        }

        void L10MakeTurns()   // kit l10_start_shuttle_spot: called by L10Make (ZWorld.L10ShuttleSpot.cs) with the ford guard on, then off if no spot
        {
            L10FortShuttle = null;
            var red = FortMiddle(Team.Red); var mine = FortMiddle(l10Team);
            int rx = L10RedShuttleSpot[0], ry = L10RedShuttleSpot[1], rh = L10RedShuttleSpot[2];
            int ox = rx - red.tx, oy = ry - red.ty;                                                      // the rest point from the red fort's middle (tiles)
            int[] turns = l10Team == Team.Blue ? new[] { 180, 90, 270, 0 } : new[] { 0, 90, 180, 270 };
            string why = "";
            foreach (int t in turns)
            {
                int[] spot;
                if (l10Team == Team.Red && t == 0) spot = L10RedShuttleSpot;
                else
                {
                    if (red.n == 0 || mine.n == 0) continue;
                    int dx = t == 0 ? ox : t == 90 ? -oy : t == 180 ? -ox : oy, dy = t == 0 ? oy : t == 90 ? ox : t == 180 ? -oy : -ox;
                    spot = new[] { mine.tx + dx, mine.ty + dy, (rh + t) % 360 };
                }
                if (spot[0] < ShuttleEdgeTiles || spot[1] < ShuttleEdgeTiles || spot[0] >= Map.width - ShuttleEdgeTiles || spot[1] >= Map.height - ShuttleEdgeTiles) continue;
                SideShuttleWhy = "";
                var s = SidePlace(spot, l10Team, "level 10 fort");
                if (s == null) { why += $"turn {t}: {SideShuttleWhy.Trim()} "; continue; }
                L10FortShuttle = s; L10ShuttlesMade++; PlayableShuttle = s;
                L10ShuttleWhy = (t == 0 && l10Team == Team.Red ? "the intro's rest point" : "turned " + t + " deg about the fort") + (SideShuttleWhy.Length > 0 ? " (" + SideShuttleWhy.Trim() + ")" : "") + $", tile {s.CenterX / 16}, {s.CenterY / 16}";
                return;
            }
            L10ShuttleWhy = "no free spot: " + why;
        }

        (int tx, int ty, int n) FortMiddle(Team team)
        {
            long sx = 0, sy = 0; int n = 0;
            foreach (var o in Objects) if (o != null && o.IsFort && o.Owner == team && !o.Destroyed) { sx += o.CenterX; sy += o.CenterY; n++; }
            return n == 0 ? (0, 0, 0) : ((int)(sx / n) / 16, (int)(sy / n) / 16, n);
        }

        /// <summary>The red intro's stage is built: the box ship leaves the rules and the world until the hand-back (the film's ship is the only one).
        /// Returns the id that left (the view removes its picture), or -1.</summary>
        public int L10FilmHide()
        {
            var s = L10FortShuttle;
            if (!l10Wanted || L10ShuttleHidden || s == null) return -1;
            L10ShuttleHidden = true;
            int id = s.Id;
            if (Get(id) == s) RemoveNow(s);
            if (PlayableShuttle == s) PlayableShuttle = null;
            L10FortShuttle = null;
            return id;
        }

        /// <summary>The stage's end: the box ship is made again on its spot (the same rule as at the start). Null = nothing to do or no spot.</summary>
        public ZObject L10HandBack()
        {
            if (!l10Wanted || !L10ShuttleHidden) return null;
            L10ShuttleHidden = false;
            L10Make();
            return L10FortShuttle;
        }
    }
}

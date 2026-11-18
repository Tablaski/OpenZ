// OpenZ (GPL-3.0) - version 1.6, kit l10_select_lines: the commander's level line on the map selection screen (red side) may be one of
// lines for each general, "one of two random plays".
// The level's lines are "zod_select_<level>" and "zod_select_<level>_2" (and _3, _4 if ever added) in zod_lines.json, each with its
// clip. A level with one line (L02, L07, L16, L17, L18) plays it exactly as before. Switch: SelectPoolOn (false = always the first line,
// the 1.5 rule).
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodBriefing
    {
        /// <summary>1.6 l10_select_lines: true = a level with two or more voiced lines says one of them at random (each as likely, a new
        /// draw each time the line is due); false = always "zod_select_&lt;level&gt;", the 1.5 rule.</summary>
        public static bool SelectPoolOn = true;
        /// <summary>Checks: the last line id the map selection screen picked (empty until one is picked).</summary>
        public static string LastSelectPick { get; private set; } = "";

        /// <summary>The level's voiced lines: "zod_select_&lt;level&gt;" first, then "_2" .. "_4" (only those with an entry and a clip).</summary>
        public static List<string> SelectLines(ZodLibrary lib, string lvl)
        {
            var l = new List<string>(2);
            if (lib == null || string.IsNullOrEmpty(lvl)) return l;
            string id = "zod_select_" + lvl;
            if (lib.Line(id) != null && lib.Clip(id)) l.Add(id);
            for (int n = 2; n <= 4; n++) { string x = id + "_" + n; if (lib.Line(x) != null && lib.Clip(x)) l.Add(x); }
            return l;
        }

        /// <summary>The pick for a draw r in [0, 1] among N lines: r split into N equal parts (two lines: the halves); r = 1 is the last.
        /// Fewer than two lines, or the switch off: "zod_select_&lt;level&gt;" (the caller's old rule, its own null check unchanged).</summary>
        public static string SelectPick(ZodLibrary lib, string lvl, float r)
        {
            string first = "zod_select_" + lvl;
            if (!SelectPoolOn) return first;
            var l = SelectLines(lib, lvl);
            if (l.Count < 2) return first;
            return l[Mathf.Clamp((int)(r * l.Count), 0, l.Count - 1)];
        }

        string SelectLineFor(string lvl)
        {
            string id = SelectPick(lib, lvl, Random.value);
            LastSelectPick = id;
            return id;
        }
    }
}

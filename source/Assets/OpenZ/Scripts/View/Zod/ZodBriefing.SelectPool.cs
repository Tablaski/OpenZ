                                                                                                                                       
                                                                                                                                         
                                                     
                                                                                                                                    
                                                                                                                                         
                 
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodBriefing
    {
                                                                                                                                         
                                                                                                               
        public static bool SelectPoolOn = true;
                                                                                                                    
        public static string LastSelectPick { get; private set; } = "";

                                                                                                                                                   
        public static List<string> SelectLines(ZodLibrary lib, string lvl)
        {
            var l = new List<string>(2);
            if (lib == null || string.IsNullOrEmpty(lvl)) return l;
            string id = "zod_select_" + lvl;
            if (lib.Line(id) != null && lib.Clip(id)) l.Add(id);
            for (int n = 2; n <= 4; n++) { string x = id + "_" + n; if (lib.Line(x) != null && lib.Clip(x)) l.Add(x); }
            return l;
        }

                                                                                                                                          
                                                                                                                                                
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

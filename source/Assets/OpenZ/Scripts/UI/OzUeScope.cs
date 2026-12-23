using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                                  
                                                                                                                                         
                                                                                                                                         
                                                                                                                                            
                                       
                  
    internal sealed class OzUeScope
    {
        OzText text; float width; UeSet shown = (UeSet)(-1);
        /// <summary>Checks: the line's text as shown (rich text) and whether the longest words were used.</summary>
        internal string Text => text != null ? text.text : null;
        internal bool Long { get; private set; }
        internal RectTransform Rt => text != null ? text.rectTransform : null;

        internal static OzUeScope Build(RectTransform box, UeBoxLayout L, int prio)
        {
            var s = new OzUeScope { width = L.w - 22f };
            float size = L.compact ? OzUePlan.ScopeSizeCompact : OzUePlan.ScopeSize;
            float cell = OzUePlan.CellH(L.compact), mid = OzUePlan.ScopeMid(L.setTop, L.bodyTop, L.compact);
            s.text = OzUeGfx.Text(box, "Scope", "", size, OzUi.Muted, 0f, 11f, mid, OzH.L, s.width);
            var zone = OzUeGfx.Node(box, "ScopeTip", 11f, L.setTop + cell, s.width, Mathf.Max(8f, L.bodyTop - L.setTop - cell));
            OzUeSideTip.Add(zone, OzUePlan.ScopeTip, OzUeSideTip.Place.Side, prio, box);
            return s;
        }

        /// <summary>The set in use now (the box's PaintSets).</summary>
        internal void Paint(UeSet set)
        {
            if (text == null || set == shown) return;
            shown = set;
            string name = OzUeGfx.Col(OzUeSets.Name(set), OzUeSets.Colour(set));
            string t = OzUePlan.ScopeFor(name, width, text.FontSize, (s, size, k) => text.WidthAt(s), out _);
            Long = t == OzUePlan.ScopeLong(name);
            text.Set(t);
        }
    }
}

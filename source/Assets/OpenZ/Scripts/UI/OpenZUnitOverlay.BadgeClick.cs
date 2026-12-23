using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                                       
                                                                                                                                         
                                                                                                                                     
                                               
       
                                                                                                                                      
                                                                                                                                      
                                                                                                                                 
                                                                                                                                    
                                                                                                                                 
                                                                                                                                       
                                                                                                                                     
                                                                                                                
                                                          
                  
    public partial class OpenZUnitOverlay
    {
        /// <summary>Off = a click on a badge goes to the map, as before.</summary>
        public static bool BadgeClicks = true;
        /// <summary>A badge drawn at least this opaque takes the click.</summary>
        public static float ClickMinAlpha = 0.5f;
                                                                                                              
        public static int BadgeClickHits;

        struct ClickBox { public int id; public Rect r; }
        static readonly List<ClickBox> clickBoxes = new List<ClickBox>();                               // in draw order: the last one lies on top
        static readonly Dictionary<int, Rect> clickMain = new Dictionary<int, Rect>(), clickChip = new Dictionary<int, Rect>();
        static int clickFrame = -10;

        /// <summary>DrawBadges, first thing: this frame's boxes start empty.</summary>
        void BadgeClickBegin() { clickBoxes.Clear(); clickMain.Clear(); clickChip.Clear(); clickFrame = Time.frameCount; }

        static void AddBox(int id, Rect r) { if (r.width > 0f && r.height > 0f) clickBoxes.Add(new ClickBox { id = id, r = r }); }

        /// <summary>DrawBadges, for a drawn level tag: its rect (screen px, origin bottom-left) and drawn alpha.</summary>
        void BadgeClickNote(int id, Rect px, float alpha)
        {
            if (alpha < ClickMinAlpha || px.width <= 0f || px.height <= 0f) return;
            AddBox(id, px); clickMain[id] = px;
        }

                                                                                                                                           
                                                                                                                           
        void BadgeClickNote(int id, Rect px, float alpha, bool reminder, Vector2 at, float k, float compact, bool flag, float sf)
        {
            if (alpha < ClickMinAlpha || px.width <= 0f || px.height <= 0f) return;
            AddBox(id, px); clickMain[id] = px;
            if (!reminder) return;
            float u = Mathf.Max(0.01f, k) * sf;
            var c = new Vector2(at.x * sf, at.y * sf);
            float ring = OzReminderTip.RingR * u;
            AddBox(id, new Rect(c.x - ring, c.y - ring, 2f * ring, 2f * ring));                          // the amber ring, at its largest
            var chip = OzReminderTip.ChipLocal(compact, flag); float r = OzProductionBadge.RemChipR * OzReminderTip.Lift * u;
            var cc = new Vector2(c.x + chip.x * u, c.y - chip.y * u);                                    // badge-local y runs down, the screen's up
            var cr = new Rect(cc.x - r, cc.y - r, 2f * r, 2f * r);
            AddBox(id, cr); clickChip[id] = cr;                                                                                         
        }

        /// <summary>The player's own standing fort / factory whose badge (drawn this frame or the last) holds the screen point, or null.</summary>
        public static ZObject BadgeUnder(ZWorld w, Team player, Vector2 mp)
        {
            if (!BadgeClicks || w == null || w.FactoryOrdersClosed || player == Team.Neutral || Time.frameCount - clickFrame > 1) return null;
            for (int i = clickBoxes.Count - 1; i >= 0; i--)
            {
                var cb = clickBoxes[i];
                if (!cb.r.Contains(mp)) continue;
                var b = w.Get(cb.id);
                if (b != null && b.IsProducer && b.Owner == player && !b.Destroyed) return b;
            }
            return null;
        }

        /// <summary>OpenZHud.Update, on a left press over an own producer: true = the press is on its badge, which wins over an own unit
        /// behind it (counted in BadgeClickHits).</summary>
        public static bool PressOnBadge(ZWorld w, Team player, Vector2 mp)
        {
            if (BadgeUnder(w, player, mp) == null) return false;
            BadgeClickHits++;
            return true;
        }

                                                                                                                                                
        public static bool BadgeClickRect(int id, out Rect r) { r = default; return Time.frameCount - clickFrame <= 1 && clickMain.TryGetValue(id, out r); }
        public static bool BadgeChipRect(int id, out Rect r) { r = default; return Time.frameCount - clickFrame <= 1 && clickChip.TryGetValue(id, out r); }
    }
}

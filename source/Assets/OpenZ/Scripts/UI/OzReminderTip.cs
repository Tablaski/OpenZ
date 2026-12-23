using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                    
                                                                                                                                   
                                                                                                                                 
                                                                                                                                     
                                                                                                                                         
                                                                                                                                      
                                                                                                                                     
                                                
                                                                                                                                     
                                                                                        
                  
    public static class OzReminderTip
    {
        /// <summary>Gap = u between the badge and the tip (the badges' own spacing); BarMid = the middle of the tooltip panel's amber
        /// edge bar from its left edge (Panels/tooltip: px 4..9 of 96, 2 px per u); Lift = the chip's largest bounce scale; RingR =
        /// the reminder ring's outer edge at its own largest scale (k312: on the medallion's edge TagR at rest, RemRingGrow).</summary>
        public const float Gap = OzLayout.TagGap, BarMid = 3.5f, Lift = 1f + OzProductionBadge.RemGrow;
        public const float RingR = (OzProductionBadge.RemRingR + OzProductionBadge.RemRingW * 0.5f) * (1f + OzProductionBadge.RemRingGrow);

                                                                                                                                         
                                          
        public const int Under = 0, Above = 1, Clamped = 2;

                                                                                                                                   
                                                                                                                                  
                                          
        public static Vector2 ChipLocal(float compact, bool flag) =>
            Vector2.Lerp(flag ? OzProductionBadge.RemChipAside : OzProductionBadge.RemChipAt,
                flag ? new Vector2(-OzProductionBadge.RemChipCompact.x, OzProductionBadge.RemChipCompact.y) : OzProductionBadge.RemChipCompact, Mathf.Clamp01(compact));

        /// <summary>The lowest drawn point of the badge over the columns x0..x1 (badge-local u, y down): the plate with its shadow
        /// (while it shows), the medallion with the reminder ring at its largest, the notch with its shadow, the chip at its largest;
        /// a part whose edge column the panel only touches counts too (the safe side).</summary>
        public static float Bottom(float x0, float x1, float compact, bool flag, float plateW)
        {
            float y = 0f;
            if (compact < 0.996f && x1 >= 0f && x0 <= plateW + OzLayout.TagShadowX) y = OzLayout.TagPlateH * 0.5f + OzLayout.TagShadowY;
            float m = x0 > 0f ? x0 : x1 < 0f ? -x1 : 0f;                                                   // the column nearest the centre
            if (m <= RingR) y = Mathf.Max(y, Mathf.Sqrt(RingR * RingR - m * m));
            float n = OzLayout.TagNotchW * 0.5f;
            if (x1 >= -n && x0 <= n) y = Mathf.Max(y, OzLayout.TagNotchTip + OzLayout.TagShadowY);
            var c = ChipLocal(compact, flag); float r = OzProductionBadge.RemChipR * Lift;
            if (x1 >= c.x - r && x0 <= c.x + r) y = Mathf.Max(y, c.y + r);
            return y;
        }

        /// <summary>The highest drawn point of the badge over the columns x0..x1, as u above the centre: the plate's top edge (while it
        /// shows), the medallion with the reminder ring at its largest, the chip at its largest, a cue flag on the plate's top edge.</summary>
        public static float Top(float x0, float x1, float compact, bool flag, float plateW)
        {
            float y = 0f;
            bool plate = compact < 0.996f;
            if (plate && x1 >= 0f && x0 <= plateW + OzLayout.TagShadowX) y = OzLayout.TagPlateH * 0.5f;
            float m = x0 > 0f ? x0 : x1 < 0f ? -x1 : 0f;
            if (m <= RingR) y = Mathf.Max(y, Mathf.Sqrt(RingR * RingR - m * m));
            var c = ChipLocal(compact, flag); float r = OzProductionBadge.RemChipR * Lift;
            if (x1 >= c.x - r && x0 <= c.x + r) y = Mathf.Max(y, -c.y + r);
            if (flag && plate && x1 >= OzLayout.TagFlagX - 1f && x0 <= plateW + OzLayout.TagShadowX) y = Mathf.Max(y, 1f - OzLayout.TagFlagY);
            return y;
        }

                                                                                                                                      
                                                                                                                                      
                                                                                                                                     
                                                                                                                                    
                                                                                                                                       
                                                                                                                                        
                                                                                                                                                 
        public static Vector2 Place(Vector2 at, float k, float compact, bool flag, float plateW, Vector2 size, Vector2 canvas, float margin,
                                    System.Func<Rect, bool> blocked, out int side, out float edge)
        {
            k = Mathf.Max(0.01f, k);
            var c = ChipLocal(compact, flag);
            float chipX = at.x + c.x * k, lo = margin, hi = Mathf.Max(margin, canvas.x - margin - size.x);
            float x = Mathf.Clamp(chipX - BarMid, lo, hi);                                                                              
            if (Try(at, k, compact, flag, plateW, size, canvas, margin, blocked, x, out var p, out side, out edge)) return p;
            if (blocked != null)
            {                                                                                                                                   
                float maxX = Mathf.Clamp(chipX + OzProductionBadge.RemChipR * k - BarMid, x, hi), minX = Mathf.Clamp(chipX + BarMid - size.x, lo, x);
                if (maxX > x + 0.01f && Try(at, k, compact, flag, plateW, size, canvas, margin, blocked, maxX, out p, out side, out edge)) return p;
                for (float xs = x - Slide; xs > minX - Slide; xs -= Slide)
                    if (Try(at, k, compact, flag, plateW, size, canvas, margin, blocked, Mathf.Max(xs, minX), out p, out side, out edge)) return p;
            }
            edge = at.y - Bottom((x - Gap - at.x) / k, (x + size.x + Gap - at.x) / k, compact, flag, plateW) * k;
            for (int i = 1; i <= Drops && blocked != null; i++)                                                                                                                 
            {
                float y = edge - Gap - i * Slide;
                if (y - size.y < margin) break;
                if (!Hit(blocked, x, y, size)) { side = Under; return new Vector2(x, y); }
            }
                                                                                                                                
            if (Try(at, k, compact, flag, plateW, size, canvas, margin, null, x, out p, out _, out edge)) { side = Clamped; return p; }
            side = Clamped;
            return new Vector2(x, Mathf.Clamp(edge - Gap, margin + size.y, Mathf.Max(margin + size.y, canvas.y - margin)));
        }

                                                                                                                                        
                                            
        public const float Slide = 12f; public const int Drops = 8;

        /// <summary>The panel with its left edge at x: under the badge if that is on screen and free, else above it; false = neither.</summary>
        static bool Try(Vector2 at, float k, float compact, bool flag, float plateW, Vector2 size, Vector2 canvas, float margin,
                        System.Func<Rect, bool> blocked, float x, out Vector2 p, out int side, out float edge)
        {
            float x0 = (x - Gap - at.x) / k, x1 = (x + size.x + Gap - at.x) / k;                           // the badge columns the panel spans, Gap wider each side:
            float low = at.y - Bottom(x0, x1, compact, flag, plateW) * k, high = at.y + Top(x0, x1, compact, flag, plateW) * k;   // Gap clear every way, also at its corners
            float under = low - Gap, above = high + Gap + size.y;
            if (under - size.y >= margin && !Hit(blocked, x, under, size)) { side = Under; edge = low; p = new Vector2(x, under); return true; }
            if (above <= canvas.y - margin && !Hit(blocked, x, above, size)) { side = Above; edge = high; p = new Vector2(x, above); return true; }
            side = Clamped; edge = low; p = new Vector2(x, under);
            return false;
        }

        static bool Hit(System.Func<Rect, bool> blocked, float x, float top, Vector2 size) => blocked != null && blocked(new Rect(x, top - size.y, size.x, size.y));
    }
}

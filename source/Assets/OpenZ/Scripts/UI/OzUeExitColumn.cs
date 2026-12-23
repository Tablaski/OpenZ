                                                                                                                                           
                                                                                                                                        
using System;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                             
                                                                                                                                             
                                                                                                                                               
                            
                                                                                                                                           
                                                                                            
                                                                                                   
                                                                                          
               
                                                                                                                                        
                                                                                                                             
                  
    public static class OzUeExitColumn
    {
        public const float RemoveW = 76.7f, ExitW = 106f, BtnH = 28f, BtnHCompact = 23f, Gap = 4f, GapCompact = 3f, TopNormal = 21f;
        /// <summary>The least room each side of the words EXIT DRIVER (REMOVE has 9.5 u): a wider font widens the button, never cuts it.</summary>
        public const float MinPadX = 8f;
        /// <summary>A row of the head stops this far before a button beside it (UeHead.Right: REMOVE's x - 10).</summary>
        public const float RowGap = 10f;

        /// <summary>REMOVE and EXIT DRIVER in a head of w x h (head-local, top-left origin). exit is empty when exitOn is false.</summary>
        public static void Lay(float w, float h, bool compact, bool exitOn, float exitW, out UeBox remove, out UeBox exit)
        {
            float right = w - (compact ? 10f : 12f);
            exit = default;
            if (!exitOn) { remove = new UeBox(right - RemoveW, (h - BtnH) * 0.5f, RemoveW, BtnH); return; }
            float bh = compact ? BtnHCompact : BtnH, gap = compact ? GapCompact : Gap;
            float top = compact ? (h - 2f * bh - gap) * 0.5f : TopNormal;
            remove = new UeBox(right - RemoveW, top, RemoveW, bh);
            exit = new UeBox(right - exitW, top + bh + gap, exitW, bh);
        }

        /// <summary>The right edge of a head row (centre mid, half its height half): right0 (UeHead.Right, REMOVE's rule), and 10 u before
        /// EXIT DRIVER when the row stands beside it.</summary>
        public static float RowRight(float right0, float mid, float half, bool exitOn, UeBox exit) =>
            exitOn && mid + half > exit.y && mid - half < exit.Bottom ? Math.Min(right0, exit.x - RowGap) : right0;
    }
}

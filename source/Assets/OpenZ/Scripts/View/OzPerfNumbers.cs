                                                                                                                              
                                                                                                                                   
                                                                                                        
                                                                                                                                
                                                                                                                                     
                                                                                                                                     
                                                                                                                                  
                                                                                                                                     
                                                                                                                                     
                                                                                                                                     
                                      
                                                                                                                                   
                                                                               
                                                                                                     
                                                                                                                                
                                
using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace OpenZ
{
                                                                                                                                        
    public static class OzPerfNumbers
    {
        static long overlaySum, overlayWorst, hoverSum, hoverWorst;
        static int overlayN, hoverN;
        static long heapLast = -1, heapGrowth, allocSum;
        static bool counterSeen;
        static int gcAtStart;

        /// <summary>A Stopwatch timestamp (the start of a timed part).</summary>
        public static long Now() => Stopwatch.GetTimestamp();

        /// <summary>UI/OpenZUnitOverlay.cs: its LateUpdate started at t0 and has ended.</summary>
        public static void OverlayDone(long t0)
        {
            long d = Stopwatch.GetTimestamp() - t0;
            overlaySum += d; overlayN++; if (d > overlayWorst) overlayWorst = d;
        }

        /// <summary>View/PlayerInput.cs: HoverAt started at t0 and has ended.</summary>
        public static void HoverDone(long t0)
        {
            long d = Stopwatch.GetTimestamp() - t0;
            hoverSum += d; hoverN++; if (d > hoverWorst) hoverWorst = d;
        }

        /// <summary>A level started: the heap growth starts again from this level's first frame (not from the loading).</summary>
        public static void LevelStart() { heapLast = -1; }

        /// <summary>A new minute (and a new level): every sum back to zero, the collection count read.</summary>
        public static void Reset()
        {
            overlaySum = overlayWorst = hoverSum = hoverWorst = 0; overlayN = hoverN = 0;
            heapGrowth = allocSum = 0; counterSeen = false;
            gcAtStart = GC.CollectionCount(0);
        }

                                                                                                                                   
                                                                                
        public static void Frame(bool counter, long allocLastFrame)
        {
            long used = GC.GetTotalMemory(false);
            if (heapLast >= 0 && used > heapLast) heapGrowth += used - heapLast;
            heapLast = used;
            if (counter && allocLastFrame > 0) { allocSum += allocLastFrame; counterSeen = true; }
        }

        /// <summary>The minute's part of the perf line (frames: the minute's frames).</summary>
        public static void AppendMinute(StringBuilder sb, int frames)
        {
            double f = Math.Max(1, frames);
            sb.Append("garbage ");
            if (counterSeen) sb.Append(F(allocSum / f / 1024.0, "0.0")).Append(" KB a frame, heap growth ");
            else sb.Append("n/a (release exe), heap growth ");
            sb.Append(F(heapGrowth / f / 1024.0, "0.0")).Append(" KB a frame, collections ").Append(GC.CollectionCount(0) - gcAtStart)
              .Append(", heap ").Append(F(Math.Max(0, heapLast) / 1048576.0, "0.0")).Append(" MB; ");
            sb.Append("overlay ").Append(Ms(overlaySum, overlayN, f)).Append(" ms a frame (worst ").Append(Ms(overlayWorst, overlayN, 1)).Append("), ");
            sb.Append("hover ").Append(Ms(hoverSum, hoverN, f)).Append(" ms a frame (worst ").Append(Ms(hoverWorst, hoverN, 1)).Append("); ");
        }

        static string Ms(long ticks, int n, double per) => n > 0 ? F(ticks * 1000.0 / Stopwatch.Frequency / per, "0.000") : "n/a";
        static string F(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
    }
}

using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                                 
                                                                                                                                     
                                                                                                                                         
                                                                                                       
                            
                                                                                                                                         
                                                                                                                          
                                                                                                                                         
                                          
                                                                                                                                     
                                        
                                                                                                                                         
                                                                                                                             
                                                                                                                                   
               
                  
                  
    public sealed partial class OzStaticSolid
    {
        /// <summary>The making of the colliders ahead starts no further one in a frame once the slowest so far would pass this (ms).</summary>
        public static float FrameCapMs = 1f;
        /// <summary>Seconds after the level start when every living static's part was made: the first time, and the latest (-1 = not yet).</summary>
        public static float FirstAllMadeAt = -1f, AllMadeAt = -1f;
        /// <summary>The heaviest frame of making colliders ahead (ms).</summary>
        public static float MaxMakeFrameMs;
        static int madeNow; static bool madePending = true;

        /// <summary>Clear: the counts of this level start again.</summary>
        static void ResetMade()
        {
            MeshParts = BoxParts = Built = Prebuilt = BuiltLate = 0; MaxBuildMs = 0f; BakeMsTotal = 0f;
            MaxMakeFrameMs = 0f; FirstAllMadeAt = AllMadeAt = -1f; madeNow = 0; madePending = true;
        }

                                                                                                                                      
        static void Rewind() { prebuildCursor = 0; prebuildPart = 0; madePending = true; }

                                                                                           
        static bool Room()
        {
            double e = buildWatch.Elapsed.TotalMilliseconds;
            if (e >= BuildBudgetMs) return false;
            if (madeNow == 0) return true;                                                                // the first of a frame always
            float slowest = Built > 0 ? MaxBuildMs : 0.3f;
            return e + slowest <= FrameCapMs;
        }

                                                                                            
        static void Made(float ms) { madeNow++; }

                                                                                                                                                   
        static void NoteFrame(double ms)
        {
            if (madeNow > 0 && ms > MaxMakeFrameMs) MaxMakeFrameMs = (float)ms;
            madeNow = 0;
            if (!madePending || prebuildCursor < statics.Count || queue.Count > 0 || statics.Count == 0) return;
            Count(out int made, out int all, out _, out _, out _, out _);
            if (made < all) return;
            madePending = false; AllMadeAt = Time.timeSinceLevelLoad;
            if (FirstAllMadeAt < 0f) FirstAllMadeAt = AllMadeAt;
        }

        static void Count(out int made, out int all, out int waiting, out int notYet, out int goneParts, out int taken)
        {
            made = all = waiting = notYet = goneParts = taken = 0;
            foreach (var st in statics)
            {
                if (st.dead) { goneParts += st.parts.Count; continue; }
                foreach (var p in st.parts)
                {
                    if (!p.t) { taken++; continue; }                                                     // taken away from its static (a tossed cannon, a wreck's piece)
                    all++;
                    if (p.built) made++;
                    else if (!Ready(p)) waiting++;
                    else notYet++;
                }
            }
        }

        /// <summary>The colliders made of the living statics' parts, for the State line.</summary>
        public static string MadeState()
        {
            Count(out int made, out int all, out int waiting, out int notYet, out int goneParts, out int taken);
            string when = AllMadeAt < 0f ? "not all made yet" : FirstAllMadeAt == AllMadeAt ? $"all made {AllMadeAt:0.0} s after the level start"
                : $"all made {FirstAllMadeAt:0.0} s after the level start, and again {AllMadeAt:0.0} s after it (a static listed again)";
            return $"{made} of {all} ({when}; waiting for the bake {waiting}, not reached yet {notYet}; left out: parts of gone statics {goneParts}, parts taken away {taken}; " +
                   $"the heaviest frame of making them {MaxMakeFrameMs:0.00} ms)";
        }

        /// <summary>Play check: every living static's part made, all of them within `seconds` of the level start, no frame over the cap.</summary>
        public static bool MadeOk(float seconds, float frameMs, out string line)
        {
            Count(out int made, out int all, out _, out _, out _, out _);
            bool ok = all > 0 && made == all && FirstAllMadeAt >= 0f && FirstAllMadeAt <= seconds && MaxMakeFrameMs <= frameMs;
            line = $"colliders made {MadeState()} (wanted N of N within {seconds:0} s, every frame <= {frameMs:0.0} ms)";
            return ok;
        }
    }
}

                                                                                                                                        
                                                                      
                                                                                                                                     
                                                                                                                                      
                                          
                                                                                                                               
                                                                                                                                       
                                                                                                                                     
                                                                                                                                       
                                                                                                                                
                                                                                                                                        
                                                                                                                                        
                                                                                                                                  
                                                                                                                                         
                                                                                                                                         
                                                                                                                          
                                                                                                                   
                                                                                                                  
                                                  
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    [DefaultExecutionOrder(218)]
    public sealed class OzStartAhead : MonoBehaviour
    {
        public static OzStartAhead I { get; private set; }
        /// <summary>Off = every start job runs over the first frames as before.</summary>
        public static bool On = true;
        /// <summary>The levels whose start does it (level ids, comma separated), and whether a red start does it too (no: as before).</summary>
        public static string Levels = "L16";
        public static bool RedToo;
        /// <summary>The most the first frame may give the jobs (ms); past it the rest goes back to the frames.</summary>
        public static float MaxMs = 6000f;
                                                                                                                                                     
        public static bool CollectAfter = true;
        /// <summary>The sounds that began with the level (the jungle, the briefing window's opening crackle) wait while the jobs run, so they
        /// go on with the first picture as they did before (the jobs are one stretch of work: no frame and no other script runs in it).</summary>
        public static bool QuietWhileWorking = true;
        /// <summary>Counters of this level's start: done, the jobs' time in the first frame, the collection's, jobs taken, slices gone on at
        /// once, jobs whose rest went back to the frames, over the time limit, failed.</summary>
        public static bool Done { get; private set; }
        public static float WorkMs, CollectMs;
        public static int Jobs, Slices, HandedBack, OverTime, Failed;
        public static string LastLine = "not run", WhyNot = "no level loaded yet";

        sealed class Job { public MonoBehaviour owner; public string what; public OzStartAheadPump pump; public float ms; }
        readonly List<Job> queue = new List<Job>();
        readonly StringBuilder parts = new StringBuilder();
        bool pumped, rimOnly;
                                                                                                      
        const float RimBudgetMs = 1200f;
        int holdFrame = -1;
        float holdSeconds;
        public static bool RedRimOnly => I && I.rimOnly;
        // Unscaled delta includes the previous frame's paused audio interval. Charge it to neither voice preroll nor camera.
        public static float RedRimHold => RedRimOnly && I.holdFrame == Time.frameCount ? I.holdSeconds : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            I = null; On = true; Levels = "L16"; RedToo = false; MaxMs = 6000f; CollectAfter = true; QuietWhileWorking = true;
            Clear(); WhyNot = "no level loaded yet";
        }

        static void Clear() { Done = false; WorkMs = CollectMs = 0f; Jobs = Slices = HandedBack = OverTime = Failed = 0; LastLine = "not run"; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; }

        static void OnScene(Scene s, LoadSceneMode m)
        {
            if (m != LoadSceneMode.Single || !Application.isPlaying) return;
            Clear();
            var g = ZGame.I ? ZGame.I : FindFirstObjectByType<ZGame>();
            if (!g) { WhyNot = "not a level"; return; }
            bool blue = OzPlayBlue.Active;
            bool full = Wanted(g.level, blue, out WhyNot);
            bool rim = !full && !blue && g.level == OzL16Outskirts.Level && OzL16Outskirts.On && Wanted(g.level, true, out _);
            if ((!full && !rim) || I) return;
            if (rim) WhyNot = "";
            var go = new GameObject("OzStartAhead");
            if (s.IsValid() && go.scene != s) SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<OzStartAhead>().rimOnly = rim;
        }

        /// <summary>Policy for the full queue. The red L16 rim alone can opt in separately.</summary>
        public static bool Wanted(string level, bool blue, out string why)
        {
            bool listed = false;
            foreach (var l in (Levels ?? "").Split(',')) if (l.Trim().Length > 0 && l.Trim() == level) listed = true;
            bool both = OzLevelWarm.StartAheadBothSides(level); if (both) listed = true;              // 1.4: a level added from 1.4 on (level 7 first), on either side (View/OzLevelWarm.cs); the three 1.2 levels as before
            why = !On ? "off (OzStartAhead.On)" : !listed ? "not this level (" + level + "; OzStartAhead.Levels " + Levels + ")"
                : !blue && !RedToo && !both ? "a red start: as before (OzStartAhead.RedToo)" : "";
            return why.Length == 0;
        }

        /// <summary>A start job (instead of StartCoroutine in its Start): on a start this is for, its first step now and the rest in the
        /// level's first frame before its first picture; otherwise its own routine over the frames, exactly as before.</summary>
        public static void Run(MonoBehaviour owner, IEnumerator work, string what)
        {
            if (!owner || work == null) return;
            var d = I;
            if (d && d.rimOnly && !(owner is OzL16Outskirts)) d = null;
            if (!d || d.pumped || !owner.isActiveAndEnabled) { owner.StartCoroutine(work); return; }
            var job = new Job { owner = owner, what = what, pump = new OzStartAheadPump(work, IsWait) };
            float t0 = Time.realtimeSinceStartup;
            var r = job.pump.First();
            job.ms += (Time.realtimeSinceStartup - t0) * 1000f;
            if (r == OzStartAheadPump.Result.Failed) { Failed++; Debug.LogException(job.pump.Error); return; }
            if (r == OzStartAheadPump.Result.Finished) return;
            if (r == OzStartAheadPump.Result.Waits) { d.Hand(job); return; }
            d.queue.Add(job);
        }

                                                                                                                                    
        public static bool IsWait(object o) => o is CustomYieldInstruction;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void LateUpdate()
        {
            if (pumped) return;
            pumped = true;
            bool hush = QuietWhileWorking && queue.Count > 0 && !AudioListener.pause;
            double before = rimOnly && hush ? Time.realtimeSinceStartupAsDouble : 0d;
            if (hush) AudioListener.pause = true;
            try { Work(); }
            finally
            {
                if (hush) AudioListener.pause = false;
                if (rimOnly && hush)
                {
                    holdFrame = Time.frameCount + 1;
                    holdSeconds = (float)(Time.realtimeSinceStartupAsDouble - before);
                }
            }
            if (hush) LastLine += "; the level's sounds waited with it";
            Debug.Log("[OzStartAhead] " + LastLine);
        }

        void Work()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            parts.Length = 0;
            foreach (var job in queue)
            {
                if (!job.owner || !job.owner.isActiveAndEnabled) { Note(job.what + ": its object is gone (as its routine would have stopped)"); continue; }
                Jobs++;
                double left = (rimOnly ? System.Math.Min(MaxMs, RimBudgetMs) : MaxMs) - sw.Elapsed.TotalMilliseconds;
                double j0 = sw.Elapsed.TotalMilliseconds;
                var r = left > 0 ? job.pump.Run(left) : OzStartAheadPump.Result.OverTime;
                job.ms += (float)(sw.Elapsed.TotalMilliseconds - j0);
                Slices += job.pump.Slices;
                string tail = job.what + " " + job.ms.ToString("0") + " ms, " + job.pump.Slices + " slices";
                if (r == OzStartAheadPump.Result.Failed) { Failed++; Debug.LogException(job.pump.Error); Note(tail + ", stopped by an error"); continue; }
                if (r == OzStartAheadPump.Result.OverTime) OverTime++;
                if (r != OzStartAheadPump.Result.Finished) { Hand(job, r == OzStartAheadPump.Result.OverTime && job.owner is OzL16Outskirts); tail += ", the rest in the frames from " + (left <= 0 ? "the time limit" : job.pump.StopWhy); }
                Note(tail);
            }
            queue.Clear();
            WorkMs = (float)sw.Elapsed.TotalMilliseconds;
            bool collect = CollectAfter && !rimOnly;
            if (collect) { var c = System.Diagnostics.Stopwatch.StartNew(); System.GC.Collect(); CollectMs = (float)c.Elapsed.TotalMilliseconds; }
            Done = true;
            var g = ZGame.I;
            LastLine = $"{(g ? g.level : "?")} {(OzPlayBlue.Active ? "blue" : "red")} start: first-picture preparation {WorkMs:0} ms ({parts}); "
                     + $"{HandedBack} went back to the frames, {OverTime} over the time limit, {Failed} failed; garbage collected {(collect ? CollectMs.ToString("0") + " ms" : "off")}";
            if (g && g.level == OzL16Outskirts.Level && OzL16Outskirts.On)
                LastLine += $"; {(rimOnly ? "rim only" : "full queue")}, rim ready before first picture {OzL16Outskirts.LandReady}";
        }

        void Note(string s) { if (parts.Length > 0) parts.Append("; "); parts.Append(s); }

        // StartCoroutine steps immediately. Defer that step after a timeout so it cannot consume a second slice now.
        static IEnumerator NextFrame(IEnumerator rest)
        {
            yield return null;
            while (rest.MoveNext()) yield return rest.Current;
        }

        void Hand(Job job, bool defer = false)
        {
            if (!job.owner || !job.owner.isActiveAndEnabled) return;                                     // its routine would have stopped with it
            HandedBack++;
            var rest = job.pump.Rest();
            job.owner.StartCoroutine(defer ? NextFrame(rest) : rest);
        }

        /// <summary>One-line state for the Play check.</summary>
        public static string Status() => Done ? "OzStartAhead: " + LastLine
            : I ? $"OzStartAhead: waiting for the level's first frame ({I.queue.Count} jobs taken)" : "OzStartAhead: not on this start: " + WhyNot;
    }
}

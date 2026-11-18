// OpenZ (GPL-3.0) - version 1.6 task 1 (deep optimisation), kit perf16_bench: the editor half of the bench. In Play (a level with
// both sides on the computer) OzBench16.EditorWar(140) starts the bench's 280-unit war without its stations; Begin() starts the
// profiler, Dump(label) stops it and lists the main thread's top markers by self time (ms a frame, calls a frame, garbage a frame).
// Editor numbers are slower than the exe's; the ORDER of the markers is what this is for.
//   OpenZ.EditorTools.OzBench16Profile.Begin();   ... a few seconds ...   return OpenZ.EditorTools.OzBench16Profile.Dump("HOME", 60, 45);
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static class OzBench16Profile
    {
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        public static string OutDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../../../work/staging/v1_6/records/profile280"));

        public static string Begin()
        {
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.deepProfiling = false;
            ProfilerDriver.enabled = true;
            return "profiler on";
        }

        /// <summary>Top markers by self time over the last whole frames recorded (main thread); the text is also written to OutDir.</summary>
        public static string Dump(string label, int frames = 60, int top = 45)
        {
            ProfilerDriver.enabled = false;
            int last = ProfilerDriver.lastFrameIndex - 1, first = Mathf.Max(ProfilerDriver.firstFrameIndex, last - frames + 1);
            if (last < 0 || first > last) return "profile " + label + ": no frames recorded";
            var self = new Dictionary<string, double>(); var total = new Dictionary<string, double>(); var calls = new Dictionary<string, double>(); var gc = new Dictionary<string, double>();
            double frameMs = 0; int n = 0;
            var kids = new List<int>();
            for (int f = first; f <= last; f++)
            {
                using (var v = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false))
                {
                    if (v == null || !v.valid) continue;
                    n++; frameMs += v.frameTimeMs;
                    var stack = new Stack<int>(); stack.Push(v.GetRootItemID());
                    while (stack.Count > 0)
                    {
                        int id = stack.Pop();
                        kids.Clear(); v.GetItemChildren(id, kids);
                        foreach (var k in kids) stack.Push(k);
                        if (id == v.GetRootItemID()) continue;
                        string name = v.GetItemName(id);
                        self[name] = (self.TryGetValue(name, out var a) ? a : 0) + v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime);
                        total[name] = (total.TryGetValue(name, out var t) ? t : 0) + v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime);
                        calls[name] = (calls.TryGetValue(name, out var c) ? c : 0) + v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls);
                        gc[name] = (gc.TryGetValue(name, out var gm) ? gm : 0) + v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                    }
                }
            }
            if (n == 0) return "profile " + label + ": no valid frames";
            var sb = new StringBuilder();
            var g = ZGame.I;
            sb.AppendLine($"PROFILE {label}: {n} frames, main thread frame {(frameMs / n).ToString("0.0", CI)} ms (editor Play, deep profile off); live views {(g ? g.LiveViewValues.Count : 0)}, unit views {(g ? g.Views.Count : 0)}");
            sb.AppendLine("| # | marker | self ms | total ms | calls | GC KB |");
            int i = 0;
            foreach (var kv in self.OrderByDescending(x => x.Value))
            {
                if (i >= top) break; i++;
                sb.AppendLine($"| {i} | {kv.Key} | {(kv.Value / n).ToString("0.000", CI)} | {(total[kv.Key] / n).ToString("0.00", CI)} | {(calls[kv.Key] / n).ToString("0", CI)} | {(gc[kv.Key] / n / 1024.0).ToString("0.0", CI)} |");
            }
            string text = sb.ToString();
            try { System.IO.Directory.CreateDirectory(OutDir); System.IO.File.WriteAllText(System.IO.Path.Combine(OutDir, "PROFILE_" + label.Replace(' ', '_') + ".md"), text); } catch { }
            return text;
        }
    }
}

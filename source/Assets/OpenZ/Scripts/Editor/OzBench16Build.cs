// OpenZ (GPL-3.0) - version 1.6 task 1 (deep optimisation), kit perf16_bench: the TEST player the off-against-on bench runs in.
// The release build's own settings (Windows x64, IL2CPP, Release C++ configuration, Minimal stripping, non-development) WITHOUT the
// OZ_RELEASE define, so the test switches (-ozperfold, -ozgrowth, -ozfar, -ozexp2warm, -ozhover, -ozbench16, -level, -demo) work.
// Never a release: built into <job>\builds\bench16_<time>\, never uploaded. The project goes back to Mono2x whatever happens.
//   return OpenZ.EditorTools.OzBench16Build.Build();      (an editor script)   or the menu OpenZ/Perf/Build bench16 test player
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static class OzBench16Build
    {
        public static string LastDir = "", LastResult = "not run";

        [MenuItem("OpenZ/Perf/Build bench16 test player", false, 70)]
        static void Menu() { Debug.Log("[OpenZ Bench16 build] " + Build()); }

        /// <summary>force = false: a build that was started less than 60 minutes ago is not started again (a long editor call that timed
        /// out is sent a second time by the tool that made it).</summary>
        public static string Build(bool force = false)
        {
            string marker = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "../../../..")), "builds", "_bench16_build_started.txt");
            if (!force && File.Exists(marker) && (DateTime.Now - File.GetLastWriteTime(marker)).TotalMinutes < 60.0) return "SKIPPED: a bench16 build was started " + (DateTime.Now - File.GetLastWriteTime(marker)).TotalMinutes.ToString("0") + " min ago (" + LastResult + "); Build(true) builds again";
            if (EditorApplication.isPlaying) return LastResult = "FAIL: stop Play first";
            if (EditorApplication.isCompiling) return LastResult = "FAIL: wait for the compile to finish";
            if (PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Split(';').Contains("OZ_RELEASE")) return LastResult = "FAIL: OZ_RELEASE is in the project's Standalone defines";
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
            var scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, e => e.enabled), e => e.path);
            if (scenes.Length == 0) return LastResult = "FAIL: no enabled scenes in Build Settings";
            string job = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
            string dir = Path.Combine(job, "builds", "bench16_test");   // ONE folder, built over each time (a test player is 7.3 GB: five dated folders took 36 GB on 25 Nov)
            Directory.CreateDirectory(dir);
            File.WriteAllText(marker, dir);

            var oldIlConfig = PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.Standalone);
            var oldStrip = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Standalone);
            string oldPdb = EditorUserBuildSettings.GetPlatformSettings("Standalone", "CopyPDBFiles");
            Debug.Log("[OpenZ Bench16 build] " + OpenZBuild.IncludeRuntimeShaders());
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(dir, "OpenZ.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            BuildReport rep = null; string thrown = null;
            try
            {
                EditorUserBuildSettings.SetPlatformSettings("Standalone", "CopyPDBFiles", "false");
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Standalone, Il2CppCompilerConfiguration.Release);
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Minimal);
                rep = BuildPipeline.BuildPlayer(opts);
            }
            catch (Exception e) { thrown = e.GetType().Name + ": " + e.Message; }
            finally
            {
                EditorUserBuildSettings.SetPlatformSettings("Standalone", "CopyPDBFiles", string.IsNullOrEmpty(oldPdb) ? "false" : oldPdb);
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Standalone, oldIlConfig);
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, oldStrip);
                AssetDatabase.SaveAssets();
            }
            LastDir = dir;
            if (thrown != null) return LastResult = "FAIL: BuildPlayer threw " + thrown;
            if (rep == null) return LastResult = "FAIL: no build report";
            var s = rep.summary;
            LastResult = (s.result == BuildResult.Succeeded ? "OK" : "FAIL") + $": {s.result}, {s.totalErrors} errors, {s.totalWarnings} warnings, {s.totalTime.TotalMinutes:0.0} min, IL2CPP Release, no OZ_RELEASE, backend now {PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone)}, output {dir}";
            try { File.WriteAllText(Path.Combine(dir, "BENCH16_BUILD_INFO.txt"), LastResult + "\r\nTEST PLAYER: not a release, never upload.\r\n"); } catch { }
            return LastResult;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// Experimental macOS Universal Mono for 1.7 only. Use an isolated project copy.
    /// The app still needs privacy checks, final signing, a launcher, packaging and playback tests.
    /// </summary>
    public static class OpenZMacExperimentalBuild
    {
        const string GuardKey = "oz_mac_experimental_build_started";
        const string ResultKey = "oz_mac_experimental_build_result";
        const string MacBundleId = "com.OpenZ.OpenZ";
        const string Done = "Mac 1.7 Universal Mono staging finished.";
        const BuildOptions DebugOptions = BuildOptions.Development | BuildOptions.AllowDebugging
            | BuildOptions.ConnectWithProfiler | BuildOptions.EnableDeepProfilingSupport;
        public enum MacArch { Universal, AppleChip, Intel }
        /// <summary>The module's own names (UnityEditor.Build.OSArchitecture in this editor's Mac module: x64, ARM64, x64ARM64) and the
        /// processor types every program file must then carry.</summary>
        static string ArchName(MacArch a) => a == MacArch.Universal ? "x64ARM64" : a == MacArch.AppleChip ? "ARM64" : "x64";
        static string ArchWant(MacArch a) => a == MacArch.Universal ? "arm64+x86_64" : a == MacArch.AppleChip ? "arm64" : "x86_64";
        static string ArchWords(MacArch a) => a == MacArch.Universal ? "Universal (Intel 64-bit + Apple chip)" : a == MacArch.AppleChip ? "Apple chip only (arm64)" : "Intel 64-bit only";
        static string Suffix(MacArch a) => "_mac_" + ArchName(a) + "_MONO_STAGE";
        static readonly string[] RequiredScenes = { "Intro", "MainMenu", "L01_VirginSoldiers", "L02_Desert", "L03_DeathValley", "L04_DesertIslands", "L05_Volcanic", "L06_Volcanic", "L07_Volcanic", "L08_Volcanic", "L09_Arctic", "L10_TheWall", "L11_Arctic", "L12_Arctic", "L13_Jungle", "L14_Jungle", "L15_Jungle", "L16_Jungle", "L17_CarPark", "L18_BridgeGame", "L19_Mayhem", "L20_Z" };

        static string JobRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
        static bool ModuleSeen => BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);

        [MenuItem("OpenZ/Mac 1.7 Universal Mono/1 Switch the editor to macOS", false, 60)]
        public static string SwitchToMac()
        {
            if (EditorApplication.isPlaying) return Note("stop Play first");
            if (EditorApplication.isCompiling) return Note("wait for the compile to finish");
            if (!ModuleSeen) return Fail("this editor does not see the Mac build module: quit the editor and start it again once");
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneOSX) return Note("the editor is on macOS already");
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
            DateTime t0 = DateTime.Now;
            bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);
            return Note((ok ? "switched to macOS" : "the switch to macOS was REFUSED") + $" after {(DateTime.Now - t0).TotalMinutes:F1} min; active target now {EditorUserBuildSettings.activeBuildTarget}");
        }

        [MenuItem("OpenZ/Mac 1.7 Universal Mono/2 Build the Mac test app (Universal: Intel + Apple chip)", false, 61)]
        public static string BuildMac() => BuildMac(MacArch.Universal);

        // Use this entry point for -executeMethod. A textual menu error must never return exit code zero in CI.
        public static void BuildUniversalBatch()
        {
            string result = BuildMac(MacArch.Universal);
            if (!result.StartsWith(Done, StringComparison.Ordinal)) throw new BuildFailedException(result);
        }

        public static string BuildMac(MacArch arch)
        {
            if (!string.Equals(OzVersion.Number, "1.7", StringComparison.Ordinal) || arch != MacArch.Universal)
                return Fail("The experimental Mono exception applies only to OpenZ 1.7 Universal macOS.");
            if (EditorUtility.scriptCompilationFailed) return Fail("Editor compilation failed.");
            if (SessionState.GetBool(GuardKey, false))
                return Note("the Mac build was already started in this editor session and is not started twice. Its result: "
                            + SessionState.GetString(ResultKey, "none recorded yet (still running, or interrupted: read the console and the build record)"));
            if (EditorApplication.isPlaying) return Note("stop Play first");
            if (EditorApplication.isCompiling) return Note("wait for the compile to finish");
            if (!ModuleSeen) return Fail("this editor does not see the Mac build module: quit the editor and start it again once");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
                return Fail("the editor is not on macOS: call '1 Switch the editor to macOS' first and wait until it has finished compiling");
            if (Application.unityVersion != "6000.3.27f2")
                return Fail("The Mac editor must match ProjectVersion.txt (6000.3.27f2).");
            var defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Split(';');
            if (defines.Any(d => d.Trim().StartsWith("OPENZ_QA", StringComparison.Ordinal) || d.Trim().StartsWith("OPENZ_DESK", StringComparison.Ordinal) || d.Trim() == "DEVELOPMENT_BUILD"))
                return Fail("Remove private QA and development defines in the staging copy first.");
            string finale = Path.Combine(Application.dataPath, "..", Intro.OzStartupMovie.SourceFolder, OpenZVictory.ChaseHD);
            if (!File.Exists(finale) || new FileInfo(finale).Length < 1000000) return Fail("Missing or short final movie.");

            // ---- pre-flight, the same two checks as the Windows release build
            var scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, e => e.enabled), e => e.path);
            if (scenes.Length != 23 || scenes[0] != "Assets/OpenZ/Scenes/MainMenu.unity")
                return Fail("Unexpected menu or scene inventory.");
            for (int i = 1; i <= 20; i++)
                if (!scenes[i].StartsWith("Assets/OpenZ/Scenes/L" + i.ToString("00") + "_", StringComparison.Ordinal))
                    return Fail("Unexpected campaign scene " + i);
            var missing = RequiredScenes.Where(r => !scenes.Any(s => Path.GetFileNameWithoutExtension(s) == r)).ToArray();
            if (missing.Length > 0) return Fail("Build Settings scenes miss " + string.Join(", ", missing));
            var introProblem = OzStartupGate17.Problem(BuildTarget.StandaloneOSX);
            if (introProblem != null) return Fail(introProblem);

            SessionState.SetBool(GuardKey, true);          // from here on a repeated call builds nothing
            string result;
            try { result = Run(scenes, arch); }
            catch (Exception e) { result = Fail("the Mac build method threw " + e.GetType().Name + ": " + e.Message); }
            SessionState.SetString(ResultKey, result.Length > 1500 ? result.Substring(0, 1500) : result);
            return result;
        }

        [MenuItem("OpenZ/Mac 1.7 Universal Mono/3 Switch the editor back to Windows", false, 62)]
        public static string SwitchBackToWindows()
        {
            if (EditorApplication.isPlaying) return Note("stop Play first");
            if (EditorApplication.isCompiling) return Note("wait for the compile to finish");
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64) return Note("the editor is on Windows already");
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
            DateTime t0 = DateTime.Now;
            bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            return Note((ok ? "switched back to Windows" : "the switch back to Windows was REFUSED") + $" after {(DateTime.Now - t0).TotalMinutes:F1} min; active target now {EditorUserBuildSettings.activeBuildTarget}");
        }

        [MenuItem("OpenZ/Mac 1.7 Universal Mono/State", false, 80)]
        public static string State()
        {
            return Note($"Mac module seen: {ModuleSeen}; active target: {EditorUserBuildSettings.activeBuildTarget}; build started in this session: {SessionState.GetBool(GuardKey, false)}; "
                        + "last result: " + SessionState.GetString(ResultKey, "none"));
        }

        [MenuItem("OpenZ/Mac 1.7 Universal Mono/Allow one more Mac build in this session", false, 81)]
        public static string AllowOneMore()
        {
            SessionState.EraseBool(GuardKey); SessionState.EraseString(ResultKey);
            return Note("the guard is cleared: '2 Build the Mac test app' will build once more");
        }

        static string Run(string[] scenes, MacArch want)
        {
            DateTime now = DateTime.Now;
            string tag = OzVersion.Tag(now);
            string staging = Path.Combine(JobRoot, "mac_mono");
            string dir = Path.Combine(staging, "OpenZ_" + tag + Suffix(want) + now.ToString("_HHmmss"));
            string app = Path.Combine(dir, "OpenZ.app");
            string evidence = dir + "_EVIDENCE";
            if (Directory.Exists(dir) || Directory.Exists(evidence)) return Fail("Staging output already exists.");
            Directory.CreateDirectory(evidence);
            Directory.CreateDirectory(dir);
            string record = Path.Combine(evidence, "BUILD_INFO.txt");
            var log = new StringBuilder();
            log.AppendLine($"PRIVATE STAGING ONLY: OpenZ {tag}, {ArchWords(want)}, Unity {Application.unityVersion}");
            log.AppendLine("Output " + app);
            log.AppendLine("Release blocked pending postprocessing, signature verification, packaging, launcher and real-device QA.");
            File.WriteAllText(record, log.ToString());

            var target = NamedBuildTarget.Standalone;
            var oldBackend = PlayerSettings.GetScriptingBackend(target);
            var oldStrip = PlayerSettings.GetManagedStrippingLevel(target);
            string oldCompany = PlayerSettings.companyName, oldVersion = PlayerSettings.bundleVersion;
            string oldId = PlayerSettings.GetApplicationIdentifier(target);
            var oldMode = PlayerSettings.fullScreenMode;
            bool oldNative = PlayerSettings.defaultIsNativeResolution, oldSwitch = PlayerSettings.allowFullscreenSwitch;
            int oldWidth = PlayerSettings.defaultScreenWidth, oldHeight = PlayerSettings.defaultScreenHeight;
            bool oldResize = PlayerSettings.resizableWindow, oldBackground = PlayerSettings.runInBackground;
            PropertyInfo arch = ArchitectureProperty();
            object oldArch = arch.GetValue(null, null);
            var opts = new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = app, target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.DetailedBuildReport,
                extraScriptingDefines = new[] { OpenZReleaseBuild.Define }
            };
            BuildReport rep;
            try
            {
                var audit = OzCampaignMapGuard.Audit();
                if (!audit.Contains("L20 frozen")) throw new BuildFailedException("Incomplete campaign layout checks.");
                log.AppendLine(audit);
                Debug.Log("[OpenZ Mac] " + audit);
                Debug.Log("[OpenZ Mac] " + OpenZBuild.IncludeRuntimeShaders());
                arch.SetValue(null, Enum.Parse(arch.PropertyType, ArchName(want), true), null);
                if (arch.GetValue(null, null).ToString() != ArchName(want))
                    throw new BuildFailedException("Could not select the requested Mac architecture.");
                PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
                PlayerSettings.defaultIsNativeResolution = true;
                PlayerSettings.allowFullscreenSwitch = true;
                PlayerSettings.defaultScreenWidth = 1920;
                PlayerSettings.defaultScreenHeight = 1080;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = true;
                PlayerSettings.companyName = OpenZReleaseBuild.ReleaseCompany;
                PlayerSettings.bundleVersion = tag;
                PlayerSettings.SetApplicationIdentifier(target, MacBundleId);
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
                PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Disabled);
                RequireReleaseSettings(target);
                log.AppendLine($"Backend {PlayerSettings.GetScriptingBackend(target)}, non-development Universal, stripping {PlayerSettings.GetManagedStrippingLevel(target)}");
                log.AppendLine($"Company {PlayerSettings.companyName}, id {PlayerSettings.GetApplicationIdentifier(target)}, version {PlayerSettings.bundleVersion}, define {OpenZReleaseBuild.Define}");
                log.AppendLine("Scenes " + string.Join(", ", scenes));
                File.WriteAllText(record, log.ToString());
                OpenZReleaseBuild.Building = true;
                rep = BuildPipeline.BuildPlayer(opts);
                RequireReleaseSettings(target);
            }
            finally
            {
                OpenZReleaseBuild.Building = false;
                try
                {
                    PlayerSettings.SetScriptingBackend(target, oldBackend);
                    PlayerSettings.SetManagedStrippingLevel(target, oldStrip);
                    PlayerSettings.companyName = oldCompany;
                    PlayerSettings.bundleVersion = oldVersion;
                    PlayerSettings.SetApplicationIdentifier(target, oldId);
                    PlayerSettings.fullScreenMode = oldMode;
                    PlayerSettings.defaultIsNativeResolution = oldNative;
                    PlayerSettings.allowFullscreenSwitch = oldSwitch;
                    PlayerSettings.defaultScreenWidth = oldWidth;
                    PlayerSettings.defaultScreenHeight = oldHeight;
                    PlayerSettings.resizableWindow = oldResize;
                    PlayerSettings.runInBackground = oldBackground;
                    arch.SetValue(null, oldArch, null);
                }
                finally
                {
                    OzMenuVideoBuildFilter.RestoreAll("the Mac build returned");
                    AssetDatabase.SaveAssets();
                }
            }
            if (rep == null) return Fail("BuildPlayer returned no report.");
            var s = rep.summary;
            log.AppendLine($"Unity report {s.guid}, result {s.result}, platform {s.platform}, options {s.options}, errors {s.totalErrors}, warnings {s.totalWarnings}, duration {s.totalTime}");
            log.AppendLine(BuildMessages(rep));
            log.AppendLine(OzMenuVideoBuildFilter.Audit(rep));
            File.WriteAllText(record, log.ToString());
            string report = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/LastBuild.buildreport"));
            if (File.Exists(report) && File.GetLastWriteTimeUtc(report) >= now.ToUniversalTime().AddSeconds(-1))
                File.Copy(report, Path.Combine(evidence, "LastBuild.buildreport"));
            if (s.result != BuildResult.Succeeded || s.totalErrors != 0 || s.platform != opts.target ||
                (s.options & DebugOptions) != 0 || !Directory.Exists(app))
                return Fail("Mac build did not pass the release configuration gate. See " + record);
            string data = Path.Combine(app, "Contents", "Resources", "Data");
            try
            {
                var menu = OzMenuVideoBuildFilter.MenuDir;
                var packed = new HashSet<string>(rep.packedAssets.SelectMany(p => p.contents)
                    .Select(c => c.sourceAssetPath ?? "").Where(p => p.StartsWith(menu + "/", StringComparison.Ordinal)));
                var expected = Directory.GetFiles(menu, "*.mp4").Select(p => p.Replace('\\','/')).ToArray();
                if (expected.Length == 0 || expected.Any(p => !packed.Contains(p)) ||
                    packed.Any(p => p.EndsWith(".webm", StringComparison.OrdinalIgnoreCase)))
                    throw new BuildFailedException("Menu movie inventory failed. Check the detailed build report.");
                log.AppendLine("All " + expected.Length + " MP4 menu sources present in the report, no WebM menu sources.");
                CheckApp(app, data, want, log);
                // Pack before final signing. Changing resources.assets invalidates the original bundle seal.
                log.AppendLine(OzSoundBank.Pack(data, Path.Combine(evidence, "AudioBank")));
                log.AppendLine("RE-SIGN REQUIRED. Verify the final signed app and every nested executable on macOS.");
            }
            catch (Exception e)
            {
                log.AppendLine("BLOCKED: " + e.Message);
                throw;
            }
            finally { File.WriteAllText(record, log.ToString()); }
            return Note(Done + " Still blocked for release. See " + record);
        }

        static void RequireReleaseSettings(NamedBuildTarget target)
        {
            if (PlayerSettings.GetScriptingBackend(target) != ScriptingImplementation.Mono2x ||
                PlayerSettings.GetManagedStrippingLevel(target) != ManagedStrippingLevel.Disabled)
                throw new BuildFailedException("The selected editor did not retain the experimental Mono settings for 1.7.");
        }

        static PropertyInfo ArchitectureProperty()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("UnityEditor.OSXStandalone.UserBuildSettings", false);
                var p = t?.GetProperty("architecture", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (p != null && p.CanRead && p.CanWrite && p.PropertyType.IsEnum) return p;
            }
            throw new BuildFailedException("Cannot verify or restore the Unity Mac module architecture.");
        }

        static void CheckApp(string app, string data, MacArch want, StringBuilder log)
        {
            string exe = Path.Combine(app, "Contents", "MacOS", "OpenZ");
            string expected = ArchWant(want);
            if (MachoSlices(exe) != expected) throw new BuildFailedException("Missing or wrong Mac executable architecture.");
            var required = new HashSet<string>(StringComparer.Ordinal)
            {
                "Contents/MacOS/OpenZ",
                "Contents/Frameworks/UnityPlayer.dylib",
                "Contents/Frameworks/libmonobdwgc-2.0.dylib",
                "Contents/Frameworks/libmono-native.dylib",
                "Contents/Frameworks/libMonoPosixHelper.dylib",
                "Contents/Resources/Data/StreamingAssets/Recorder/ffmpeg"
            };
            int recorder = 0;
            string runtime = Path.Combine(data, "Managed", "Assembly-CSharp.dll");
            if (!File.Exists(runtime) || new FileInfo(runtime).Length < 1024)
                throw new BuildFailedException("Missing the OpenZ managed game assembly.");
            foreach (string f in Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(f);
                string rel = f.Substring(app.Length + 1).Replace(Path.DirectorySeparatorChar, '/');
                if (name == "GameAssembly.dylib" || name == "libGameAssembly.dylib" || name == "global-metadata.dat")
                    throw new BuildFailedException("Mixed player runtimes " + rel);
                bool requiredNative = required.Remove(rel) || name.EndsWith(".dylib", StringComparison.OrdinalIgnoreCase);
                string slices = MachoSlices(f, out bool signatureHeaders);
                if (slices == null && !requiredNative) continue;
                log.AppendLine($"{rel}: {slices}, signature headers on all slices: {signatureHeaders}");
                if (slices != expected) throw new BuildFailedException("Wrong architecture: " + rel);
                if (name == "libOpenZCapture.dylib") recorder++;
            }
            if (required.Count != 0 || recorder != 1)
                throw new BuildFailedException("Missing native code: " + string.Join(", ", required) + ", capture plug-ins: " + recorder);
            string streaming = Path.Combine(data, "StreamingAssets");
            if (!File.Exists(Path.Combine(streaming, "Recorder", "ffmpeg")))
                throw new BuildFailedException("No Mac recorder encoder.");
            string intro = Path.Combine(streaming, Intro.OzStartupMovie.PlayerFolder);
            foreach (string movie in new[] { Intro.OzStartupMovie.Full, Intro.OzStartupMovie.Light, OpenZVictory.ChaseHD })
            {
                string src = Path.Combine(Application.dataPath, "..", Intro.OzStartupMovie.SourceFolder, movie);
                string dst = Path.Combine(intro, movie);
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var original = File.OpenRead(src))
                using (var delivered = File.OpenRead(dst))
                {
                    byte[] digest = sha.ComputeHash(original);
                    if (original.Length != delivered.Length || !digest.SequenceEqual(sha.ComputeHash(delivered)))
                        throw new BuildFailedException("Movie differs from its source: " + movie);
                    log.AppendLine(movie + " SHA256 " + BitConverter.ToString(digest).Replace("-", ""));
                }
            }
        }

        /// <summary>The processor type in the header of a Mach-O file: "x86_64", "arm64", or a text that says what else it is.</summary>
        public static string MachoProcessor(string path)
        {
            try
            {
                var h = new byte[8];
                using (var fs = File.OpenRead(path)) { if (fs.Read(h, 0, 8) < 8) return "too short to be a program"; }
                uint magic = BitConverter.ToUInt32(h, 0), cpu = BitConverter.ToUInt32(h, 4);
                if (magic == 0xFEEDFACF) return cpu == 0x01000007 ? "x86_64" : cpu == 0x0100000C ? "arm64" : "processor type 0x" + cpu.ToString("X8");
                if (magic == 0xBEBAFECA || magic == 0xBFBAFECA) return "universal (more than one processor type)";
                return "not a 64-bit Mach-O file (first bytes 0x" + magic.ToString("X8") + ")";
            }
            catch (Exception e) { return "unreadable: " + e.Message; }
        }

        /// <summary>1.3 item 13: the processor types of a Mach-O file, sorted and joined with "+" ("x86_64", "arm64", "arm64+x86_64"),
        /// or null when the file is no 64-bit Mach-O program; signedAll = every slice has a code signature (LC_CODE_SIGNATURE pointing
        /// at a signature superblob). The one-argument form returns a text for the record.</summary>
        public static string MachoSlices(string path) => MachoSlices(path, out _) ?? "not a 64-bit Mach-O program";
        public static string MachoSlices(string path, out bool signedAll)
        {
            signedAll = false;
            try
            {
                byte[] b;
                using (var fs = File.OpenRead(path))
                {
                    if (fs.Length < 32) return null;
                    var h = new byte[4]; if (fs.Read(h, 0, 4) < 4) return null;
                    uint m = BitConverter.ToUInt32(h, 0);
                    if (m != 0xFEEDFACF && m != 0xBEBAFECA && m != 0xBFBAFECA) return null;                   // thin 64-bit (little endian) or fat (big endian on disk)
                    fs.Position = 0; b = new byte[fs.Length]; int got = 0;
                    while (got < b.Length) { int r = fs.Read(b, got, b.Length - got); if (r <= 0) break; got += r; }
                }
                uint magic = BitConverter.ToUInt32(b, 0);
                var cpus = new List<string>(); bool all = true;
                if (magic == 0xFEEDFACF) { cpus.Add(Cpu(BitConverter.ToUInt32(b, 4))); all = HasSignature(b, 0); }
                else
                {
                    bool fat64 = magic == 0xBFBAFECA; uint n = BE32(b, 4);
                    if (n == 0 || n > 8) return null;                                                          // a Java class file starts the same: never 1..8 slices of 64-bit Mach-O
                    for (int i = 0; i < n; i++)
                    {
                        int at = 8 + i * (fat64 ? 32 : 20);
                        uint cpu = BE32(b, at);
                        long off = fat64 ? (long)BE64(b, at + 8) : BE32(b, at + 8);
                        if (off < 0 || off + 32 > b.Length || BitConverter.ToUInt32(b, (int)off) != 0xFEEDFACF) return null;
                        cpus.Add(Cpu(cpu)); all &= HasSignature(b, (int)off);
                    }
                }
                cpus.Sort(StringComparer.Ordinal);
                signedAll = all;
                return string.Join("+", cpus);
            }
            catch (Exception) { return null; }
        }
        static string Cpu(uint c) => c == 0x01000007 ? "x86_64" : c == 0x0100000C ? "arm64" : "cpu 0x" + c.ToString("X8");
        static uint BE32(byte[] b, int at) => (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]);
        static ulong BE64(byte[] b, int at) => (ulong)BE32(b, at) << 32 | BE32(b, at + 4);
        /// <summary>A thin 64-bit Mach-O image at `at` has an LC_CODE_SIGNATURE load command pointing at a signature superblob.</summary>
        static bool HasSignature(byte[] b, int at)
        {
            uint ncmds = BitConverter.ToUInt32(b, at + 16); int off = at + 32;
            for (int i = 0; i < ncmds && off + 16 <= b.Length; i++)
            {
                uint cmd = BitConverter.ToUInt32(b, off), size = BitConverter.ToUInt32(b, off + 4);
                if (cmd == 0x1D)
                {
                    long so = at + (long)BitConverter.ToUInt32(b, off + 8);
                    return so + 12 <= b.Length && BE32(b, (int)so) == 0xFADE0CC0;
                }
                if (size < 8) return false;
                off += (int)size;
            }
            return false;
        }

        /// <summary>The error lines of the build report, and every line that names a shader, for the build record (at most 30).</summary>
        static string BuildMessages(BuildReport rep)
        {
            var lines = new List<string>(); int errors = 0, shader = 0;
            try
            {
                foreach (var step in rep.steps)
                    foreach (var m in step.messages)
                    {
                        bool isError = m.type == LogType.Error || m.type == LogType.Exception || m.type == LogType.Assert;
                        bool isShader = m.content != null && m.content.IndexOf("shader", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (isError) errors++;
                        if (isShader) shader++;
                        if ((isError || isShader) && lines.Count < 30)
                        {
                            string c = (m.content ?? "").Replace("\r", " ").Replace("\n", " ");
                            lines.Add("   " + m.type + ": " + (c.Length > 300 ? c.Substring(0, 300) : c));
                        }
                    }
            }
            catch (Exception e) { lines.Add("   (the build report's messages could not be read: " + e.GetType().Name + ")"); }
            return $"build report messages: {errors} error line(s), {shader} line(s) that name a shader" + (lines.Count > 0 ? "\n" + string.Join("\n", lines) : "");
        }

        static string Note(string what) { Debug.Log("[OpenZ Mac] " + what); return what; }
        static string Fail(string why) { Debug.LogError("[OpenZ Mac] NOT BUILT: " + why); return "FAILED: " + why; }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenZ.EditorTools
{
    /// <summary>
    ///    project itself stays Mono2x, put back after every build), the Build Settings scenes (Intro, MainMenu, L02_Desert,
    ///    L17_CarPark all required; the intro ships but stays OFF by default, checked in OzIntroData.cs);
    ///  * scripting define OZ_RELEASE for this build only (extraScriptingDefines): every -ozdev / take / capture / cheat path is
    ///  * version from ONE source: OzVersion.Number + the build day (OzVersion.Tag) -> PlayerSettings.bundleVersion (build only),
    ///    output release\OpenZ_&lt;tag&gt;\OpenZ.exe (an older same-day folder is kept as OpenZ_&lt;tag&gt;_prev_&lt;yyyyMMdd_HHmm&gt;,
    ///    nothing deleted, the builds\ convention);
    ///  * company name "OpenZ" set again for this build, in case the project's own ever differs (exe properties, app.info, registry
    ///    and AppData folders carry this name only); PDB copy off; restored afterwards;
    ///  * post-build: the Burst debug info (*_DoNotShip), IL2CPP's *_BackUpThisFolder_ButDontShipItWithYourGame and any *.pdb move to
    ///    writes into GameAssembly.dll are overwritten with neutral text of the same length BEFORE the checksums and the leak check;
    ///    README.txt (player readme, no personal info) + LICENSES.txt at the top, then SHA256SUMS.txt over every shipped file;
    ///    the dev record goes NEXT to the folder (release\OpenZ_&lt;tag&gt;_BUILD_INFO.txt), not into it.
    /// </summary>
    public static class OpenZReleaseBuild
    {
        public const string Define = "OZ_RELEASE";
        public const string ReleaseCompany = "OpenZ";
        static readonly string[] RequiredScenes = { "Intro", "MainMenu", "L02_Desert", "L07_Volcanic", "L10_TheWall", "L16_Jungle", "L17_CarPark", "L18_BridgeGame" };
        internal static bool Building;
        /// <summary>A letter after the day tag for a second private test build on one day (release\OpenZ_&lt;tag&gt;&lt;suffix&gt;); empty by
        /// default. Only the folder names change: bundleVersion stays the day tag, so the in-game version text still reads the build day.</summary>
        public static string FolderSuffix = "";
        /// <summary>
        /// 1.3 settings), the test exe and the final one alike: ONE Windows download, no Mono Windows exe. A constant, so no bridge can
        /// switch it off. The project keeps Mono2x on disk (the editor's own runs; the Mac and Linux builders require it): BuildFinal sets
        /// IL2CPP for the build only and puts Mono2x back in its finally, also when the build fails or throws. (1.3 item 25 step b.)</summary>
        public const bool Il2CppWindows = true;
        static string Il2CppVariation => Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "windowsstandalonesupport", "Variations", "win64_player_nondevelopment_il2cpp");

        static string JobRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));

        [MenuItem("OpenZ/Release/Build final exe", false, 30)]
        public static string BuildFinal()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[OpenZ Release] stop Play first"); return "playing"; }
            if (EditorApplication.isCompiling) { Debug.LogWarning("[OpenZ Release] wait for the compile to finish"); return "compiling"; }
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();

            // ---- pre-flight
            var scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, e => e.enabled), e => e.path);
            var missing = RequiredScenes.Where(r => !scenes.Any(s => Path.GetFileNameWithoutExtension(s) == r)).ToArray();
            if (missing.Length > 0) return Fail("Build Settings scenes miss " + string.Join(", ", missing) + " (Intro, MainMenu, L02_Desert, L07_Volcanic, L10_TheWall, L16_Jungle, L17_CarPark, L18_BridgeGame must be enabled)");
            string introSrc = Path.Combine(Application.dataPath, "OpenZ/Scripts/Intro/OzIntroData.cs");
            if (File.Exists(introSrc) && !File.ReadAllText(introSrc).Contains("PlayerPrefs.GetInt(Pref, 0) == 1"))
                return Fail("the intro default is not OFF in OzIntroData.cs (expected PlayerPrefs.GetInt(Pref, 0) == 1)");
            if (!Directory.Exists(Il2CppVariation))   // 1.4: IL2CPP only
                return Fail("this editor has no Windows IL2CPP player (" + Il2CppVariation + "): add 'Windows Build Support (IL2CPP)' in the Hub, and the Visual Studio C++ build tools");

            DateTime now = DateTime.Now;
            string tag = OzVersion.Tag(now);
            string relRoot = Path.Combine(JobRoot, "release");
            string dir = Path.Combine(relRoot, "OpenZ_" + tag + FolderSuffix);
            Directory.CreateDirectory(relRoot);
            string kept = null;
            if (Directory.Exists(dir))
            {
                kept = dir + "_prev_" + now.ToString("yyyyMMdd_HHmm");
                if (Directory.Exists(kept)) kept = dir + "_prev_" + now.ToString("yyyyMMdd_HHmmss");
                try { Directory.Move(dir, kept); }
                catch (Exception e) { return Fail("could not keep the older same-day release " + dir + " (open in Explorer / the exe running?): " + e.Message); }
            }
            Directory.CreateDirectory(dir);

            // ---- release settings (build only, restored in finally)
            string oldCompany = PlayerSettings.companyName, oldVersion = PlayerSettings.bundleVersion;
            string oldPdb = EditorUserBuildSettings.GetPlatformSettings("Standalone", "CopyPDBFiles");
            var oldBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);                 // 1.4: recorded; Mono2x is what goes back after the build
            var oldIlConfig = PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.Standalone);
            var oldStrip = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Standalone);
            PlayerPrefs.SetInt("oz_testmode", 0); PlayerPrefs.SetInt("oz_gate", 0); PlayerPrefs.Save();
            Debug.Log("[OpenZ Release] " + OpenZBuild.IncludeRuntimeShaders());
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true; PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;

            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(dir, "OpenZ.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { Define },
            };
            if ((opts.options & (BuildOptions.Development | BuildOptions.AllowDebugging | BuildOptions.ConnectWithProfiler | BuildOptions.EnableDeepProfilingSupport)) != 0)
                return Fail("development options set");

            BuildReport rep;
            try
            {
                PlayerSettings.companyName = ReleaseCompany;
                PlayerSettings.bundleVersion = tag;
                EditorUserBuildSettings.SetPlatformSettings("Standalone", "CopyPDBFiles", "false");
                // code is stripped: link.xml keeps it whole too). Set inside the try: the finally below puts Mono2x back whatever happens.
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Standalone, Il2CppCompilerConfiguration.Release);
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Minimal);
                Building = true;
                rep = BuildPipeline.BuildPlayer(opts);
            }
            catch (Exception e) { return Fail("BuildPlayer threw " + e.GetType().Name + ": " + e.Message); }
            finally
            {
                Building = false;
                PlayerSettings.companyName = oldCompany;
                PlayerSettings.bundleVersion = oldVersion;
                EditorUserBuildSettings.SetPlatformSettings("Standalone", "CopyPDBFiles", string.IsNullOrEmpty(oldPdb) ? "false" : oldPdb);
                // 1.4: Mono2x again on disk (the editor's own runs; the Mac / Linux builders refuse anything else), also after a failed or
                // thrown build. Mono2x, not oldBackend: a project that an interrupted earlier build left on IL2CPP is put right here too.
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Standalone, oldIlConfig);
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, oldStrip);
                AssetDatabase.SaveAssets();
            }

            if (rep == null) return Fail("BuildPlayer returned no report");
            var s = rep.summary;
            var info = new StringBuilder();
            info.AppendLine($"OpenZ release build {OzVersion.Display(now)}  (tag {tag}{(string.IsNullOrEmpty(FolderSuffix) ? "" : ", folder OpenZ_" + tag + FolderSuffix)})");
            info.AppendLine($"result: {s.result}");
            info.AppendLine($"time: {now:yyyy-MM-dd HH:mm}  duration: {s.totalTime}");
            info.AppendLine($"errors: {s.totalErrors}, warnings: {s.totalWarnings}");
            info.AppendLine($"options: {s.options} (non-development), define {Define}, company {ReleaseCompany}, bundleVersion {tag} (both restored to '{oldCompany}' / '{oldVersion}')");
            var nowBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);                 // 1.4: IL2CPP only
            info.AppendLine("scripting: IL2CPP (Release, Minimal stripping); the project setting after the build: " + nowBackend
                            + (oldBackend == ScriptingImplementation.Mono2x ? "" : " (it was " + oldBackend + " before this build: put back to Mono2x)"));
            info.AppendLine("scenes: " + string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension)));
            info.AppendLine("output: " + dir);
            if (kept != null) info.AppendLine("older same-day release kept: " + kept);
            if (nowBackend != ScriptingImplementation.Mono2x)   // 1.4: the editor and the Mac / Linux builders need Mono2x on disk
            {
                File.WriteAllText(dir + "_BUILD_INFO.txt", info.ToString());
                return Fail("the project's scripting backend is " + nowBackend + " after the build, not Mono2x: set it back in Player Settings before anything else; record " + dir + "_BUILD_INFO.txt");
            }
            if (s.result != BuildResult.Succeeded || (s.options & BuildOptions.Development) != 0)
            {
                File.WriteAllText(dir + "_BUILD_INFO.txt", info.ToString());
                return Fail($"build {s.result} ({s.totalErrors} errors), see the console; record {dir}_BUILD_INFO.txt");
            }

            // ---- post-build: nothing debug ships
            string sym = Path.Combine(relRoot, "_symbols", "OpenZ_" + tag + FolderSuffix + (kept != null ? "_" + now.ToString("HHmm") : ""));
            if (Directory.Exists(sym)) sym += "_" + now.ToString("HHmmss");
            try
            {
            int moved = 0;
            foreach (var d in Directory.GetDirectories(dir))
            {
                string n = Path.GetFileName(d);
                if (n.EndsWith("_DoNotShip", StringComparison.OrdinalIgnoreCase) || n.IndexOf("ButDontShipItWithYourGame", StringComparison.OrdinalIgnoreCase) >= 0)
                { Directory.CreateDirectory(sym); Directory.Move(d, Path.Combine(sym, n)); moved++; }
            }
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".pdb" || ext == ".mdb" || ext == ".log" || ext == ".dmp")
                {
                    string to = Path.Combine(sym, f.Substring(dir.Length + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Move(f, to); moved++;
                }
            }
            info.AppendLine($"debug files moved out of the release: {moved} -> {sym}");

            info.AppendLine(ScrubPdbPaths(dir));
            string form = Il2CppForm(dir);                                       // 1.4: IL2CPP only, nothing of a Mono player in the folder
            info.AppendLine("IL2CPP form: " + form);
            if (form != "ok") throw new InvalidOperationException("the folder is not a clean IL2CPP build: " + form);
            info.AppendLine(ScrubIl2CppPaths(dir));                              // before SHA256SUMS.txt and the quick leak check
            File.WriteAllText(Path.Combine(dir, "README.txt"), PlayerReadme(now).Replace("\n", "\r\n"), new UTF8Encoding(false));
            string lic = Path.Combine(dir, "OpenZ_Data", "StreamingAssets", "LICENSES.txt");
            if (File.Exists(lic)) File.Copy(lic, Path.Combine(dir, "LICENSES.txt"), true);
            else info.AppendLine("WARNING: OpenZ_Data/StreamingAssets/LICENSES.txt missing (the licence texts must ship)");
            string licAssets = Path.Combine(dir, "OpenZ_Data", "StreamingAssets", "LICENSE_ASSETS.txt");
            if (File.Exists(licAssets)) File.Copy(licAssets, Path.Combine(dir, "LICENSE_ASSETS.txt"), true);
            else info.AppendLine("WARNING: OpenZ_Data/StreamingAssets/LICENSE_ASSETS.txt missing (the assets licence text must ship)");

            int n2 = WriteSha256(dir, out long bytes);
            info.AppendLine($"SHA256SUMS.txt: {n2} files, {bytes / (1024.0 * 1024.0):F0} MB");
            info.AppendLine(QuickLeakCheck(dir, oldCompany));
            }
            catch (Exception e)
            {
                info.AppendLine("POST-BUILD FAILED (" + e.GetType().Name + ": " + e.Message + "): do NOT ship this folder, fix and build again");
                File.WriteAllText(dir + "_BUILD_INFO.txt", info.ToString());
                return Fail("post-build step threw " + e.GetType().Name + ": " + e.Message + "; record " + dir + "_BUILD_INFO.txt");
            }
            info.AppendLine("next: the release chain's post-build (scrub_authtoken.py, scrub_il2cpp_paths as the check, scan_build_privacy.py with the engine's own hits accepted by name, check_defaults.py --build), then the 2-minute smoke test");
            File.WriteAllText(dir + "_BUILD_INFO.txt", info.ToString());
            Debug.Log("[OpenZ Release] " + info);
            return info.ToString();
        }

        /// <summary>Our assemblies carry the absolute path of their PDB in the PE debug directory (CodeView "RSDS" record:
        /// with the bare file name (zero padded, same length), in every Managed / Plugins dll whose record holds a drive path.
        /// Unity's own signed binaries (the exe stub, UnityPlayer.dll, MonoBleedingEdge) are not touched.</summary>
        public static string ScrubPdbPaths(string dir)
        {
            int files = 0, recs = 0;
            var roots = new[] { Path.Combine(dir, "OpenZ_Data", "Managed"), Path.Combine(dir, "OpenZ_Data", "Plugins"), dir };
            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;
                var dlls = root == dir ? Directory.GetFiles(dir, "GameAssembly.dll", SearchOption.TopDirectoryOnly)   // 1.3 item 25 step b: an IL2CPP build's game code (ours; Unity's own signed binaries beside it stay untouched)
                                       : Directory.GetFiles(root, "*.dll", SearchOption.AllDirectories);
                foreach (var f in dlls)
                {
                    byte[] d = File.ReadAllBytes(f); int changed = 0;
                    for (int i = 0; i + 24 < d.Length; i++)
                    {
                        if (d[i] != (byte)'R' || d[i + 1] != (byte)'S' || d[i + 2] != (byte)'D' || d[i + 3] != (byte)'S') continue;
                        int p0 = i + 24, p1 = p0;
                        while (p1 < d.Length && d[p1] != 0 && p1 - p0 < 1024) p1++;
                        if (p1 >= d.Length || p1 - p0 < 4) continue;
                        string path = Encoding.UTF8.GetString(d, p0, p1 - p0);
                        if (path.Length < 3 || path[1] != ':' || !path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) continue;
                        byte[] name = Encoding.UTF8.GetBytes(Path.GetFileName(path.Replace('/', '\\')));
                        for (int k = p0; k < p1; k++) d[k] = k - p0 < name.Length ? name[k - p0] : (byte)0;
                        changed++; i = p1;
                    }
                    if (changed > 0) { File.WriteAllBytes(f, d); files++; recs += changed; }
                }
            }
            return $"PDB paths scrubbed: {recs} record(s) in {files} dll(s)";
        }

        /// <summary>1.4: the folder must be an IL2CPP player: GameAssembly.dll and the metadata there, nothing of a Mono player.</summary>
        static string Il2CppForm(string dir)
        {
            var bad = new List<string>();
            if (!File.Exists(Path.Combine(dir, "GameAssembly.dll"))) bad.Add("no GameAssembly.dll");
            if (!File.Exists(Path.Combine(dir, "OpenZ_Data", "il2cpp_data", "Metadata", "global-metadata.dat"))) bad.Add("no OpenZ_Data/il2cpp_data/Metadata/global-metadata.dat");
            if (Directory.Exists(Path.Combine(dir, "OpenZ_Data", "Managed"))) bad.Add("OpenZ_Data/Managed is there");
            if (Directory.Exists(Path.Combine(dir, "MonoBleedingEdge"))) bad.Add("MonoBleedingEdge is there");
            return bad.Count == 0 ? "ok" : string.Join("; ", bad);
        }

        /// <summary>
        /// (the error texts of the engine's libil2cpp, ...\Editor\Data\il2cpp\libil2cpp\...) and the project folder (the debug file
        /// record, if ScrubPdbPaths left one). Each prefix, worked out at run time (this file names no folder), is overwritten in place by
        /// neutral text of the SAME length: underscores, then its last folder names (the file keeps its size and every offset; the rest of
        /// each text stays), in UTF-8 and UTF-16. The release chain's scrub_il2cpp_paths_1_4.py writes the same bytes and runs again after
        /// the build as the check. GameAssembly.dll and il2cpp_data/Metadata/global-metadata.dat only; Unity's own binaries stay.</summary>
        public static string ScrubIl2CppPaths(string dir)
        {
            string editorData = Path.GetFullPath(EditorApplication.applicationContentsPath).TrimEnd('\\', '/');
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd('\\', '/');
            var prefixes = new[]
            {
                new[] { editorData + "\\", "\\" + Path.GetFileName(Path.GetDirectoryName(editorData)) + "\\" + Path.GetFileName(editorData) + "\\" },
                new[] { project + "\\", "\\" + Path.GetFileName(project) + "\\" },
            };
            var parts = new List<string>();
            foreach (var rel in new[] { "GameAssembly.dll", "OpenZ_Data/il2cpp_data/Metadata/global-metadata.dat" })
            {
                string p = Path.Combine(dir, rel);
                if (!File.Exists(p)) { parts.Add(rel + " not there"); continue; }
                byte[] d = File.ReadAllBytes(p); int n = 0;
                foreach (var pr in prefixes) n += SameLengthScrub(d, pr[0], pr[1]);
                if (n > 0) File.WriteAllBytes(p, d);
                parts.Add(rel + " " + n);
            }
            return "IL2CPP paths scrubbed (same length, before the checksums and the leak check): " + string.Join(", ", parts) + " prefix(es)";
        }

        // >>> same-length scrub (pure: no Unity API; the release kit's proof compiles this block alone)
        /// <summary>Overwrites every copy of prefix in d (ASCII letters in either case; UTF-8 and UTF-16 LE) with underscores and then
        /// tail, the same number of bytes. Returns how many copies it overwrote.</summary>
        public static int SameLengthScrub(byte[] d, string prefix, string tail)
        {
            int n = 0;
            string neutral = new string('_', Math.Max(0, prefix.Length - tail.Length)) + tail;
            foreach (var enc in new Encoding[] { new UTF8Encoding(false), new UnicodeEncoding(false, false) })
            {
                byte[] pat = enc.GetBytes(prefix), rep = enc.GetBytes(neutral);
                if (pat.Length == 0 || rep.Length != pat.Length) continue;          // a path with other letters: never another length
                byte first = LowerAscii(pat[0]);
                for (int i = 0; i + pat.Length <= d.Length; i++)
                {
                    if (LowerAscii(d[i]) != first) continue;
                    int k = 1;
                    while (k < pat.Length && LowerAscii(d[i + k]) == LowerAscii(pat[k])) k++;
                    if (k < pat.Length) continue;
                    Buffer.BlockCopy(rep, 0, d, i, rep.Length); n++; i += pat.Length - 1;
                }
            }
            return n;
        }

        static byte LowerAscii(byte c) { return c >= (byte)'A' && c <= (byte)'Z' ? (byte)(c + 32) : c; }
        // <<< same-length scrub

        static string Fail(string why) { Debug.LogError("[OpenZ Release] NOT BUILT: " + why); return "FAILED: " + why; }

        /// <summary>SHA256SUMS.txt in the `sha256sum -c` format ("&lt;hex&gt; *&lt;path&gt;", forward slashes), every file but itself.</summary>
        public static int WriteSha256(string dir, out long bytes)
        {
            bytes = 0;
            var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
                .Select(f => f.Substring(dir.Length + 1).Replace('\\', '/'))
                .Where(r => !r.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                .OrderBy(r => r, StringComparer.Ordinal).ToList();
            var sb = new StringBuilder();
            try
            {
                using (var sha = SHA256.Create())
                    for (int i = 0; i < files.Count; i++)
                    {
                        string p = Path.Combine(dir, files[i]);
                        if (i % 8 == 0) EditorUtility.DisplayProgressBar("OpenZ release", "SHA256 " + files[i], i / (float)files.Count);
                        using (var fs = File.OpenRead(p)) { bytes += fs.Length; sb.Append(BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant()).Append(" *").Append(files[i]).Append('\n'); }
                    }
            }
            finally { EditorUtility.ClearProgressBar(); }
            File.WriteAllText(Path.Combine(dir, "SHA256SUMS.txt"), sb.ToString(), new UTF8Encoding(false));
            return files.Count;
        }

        /// <summary>A fast in-editor look at the game dll + app.info for the job folder, user and company names.</summary>
        static string QuickLeakCheck(string dir, string projectCompany)
        {
            // project's own company name), so this source file carries no dev folder or channel name itself
            var terms = new List<string> { Path.GetFileName(Path.GetDirectoryName(JobRoot)), Environment.UserName, projectCompany == ReleaseCompany ? null : projectCompany };   // the game's own name is no leak
            var hits = new List<string>();
            foreach (var rel in new[] { "OpenZ_Data/Managed/Assembly-CSharp.dll", "OpenZ_Data/app.info", "OpenZ.exe",
                                        "GameAssembly.dll", "OpenZ_Data/il2cpp_data/Metadata/global-metadata.dat" })   // (the last two: an IL2CPP build only, 1.3 item 25 step b)
            {
                string p = Path.Combine(dir, rel);
                if (!File.Exists(p)) continue;
                byte[] data = File.ReadAllBytes(p);
                string a = Encoding.ASCII.GetString(data), u = Encoding.Unicode.GetString(data);
                foreach (var t in terms)
                    if (!string.IsNullOrEmpty(t) && t.Length >= 3 && (a.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 || u.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0))
                        hits.Add(rel + ": " + (t == Environment.UserName ? "<windows user name>" : t == projectCompany ? "<project company name>" : "<job-root folder name>"));
            }
            if (hits.Count > 0) Debug.LogError("[OpenZ Release] quick leak check FAILED: " + string.Join("; ", hits));
            return hits.Count == 0 ? "quick leak check (dll / app.info / exe): clean" : "quick leak check FAILED: " + string.Join("; ", hits);
        }

        static string PlayerReadme(DateTime d)
        {
            return
$@"{OzVersion.Display(d)}
==============================
A faithful fan tribute remake of Z by The Bitmap Brothers (1996), made for its 30th anniversary.
Free and non-commercial. Six maps: Z level 2 (desert), Z level 7 (volcano), Z level 10 ""The Wall"" (winter), Z level 16 (jungle), Z level 17 ""Car Park"" (city) and Z level 18 ""Bridge Game"" (city).

START
- Run OpenZ.exe. The game opens full screen at your screen's resolution (Alt+Enter or OPTIONS > FULLSCREEN for a window).
- A desktop shortcut: right-click OpenZ.exe > Send to > Desktop (create shortcut). Keep OpenZ.exe in its folder: a copy of OpenZ.exe on its own does not start (Windows says UnityPlayer.dll was not found).
- Pick a map in the main menu, choose the difficulty and deploy.
- Capture the territory flags, build robots and vehicles in your factories and fort, and destroy the enemy fort.
- CONTROLS in the main menu lists every key and lets you change them. OPTIONS holds music, screen and game settings.

SYSTEM
- Windows 10 / 11, 64-bit, a DirectX 12 graphics card. About 7 GB on disk.
- Settings are stored per Windows user. A log for bug reports is written to
  %USERPROFILE%\AppData\LocalLow\OpenZ\OpenZ\Player.log
- If the game crashes or is closed by force, the log of that session is kept at the next start (the last 10) in
  %USERPROFILE%\AppData\LocalLow\OpenZ\OpenZ\CrashLogs
  Please attach the newest file from there to a bug report. The game itself sends nothing anywhere.

NEW IN 1.6
New:
- A new winter level, THE WALL (level 10): a frozen land cut by open water, where only a few ice fords lead across. Robots walk over the ice and the jeep crosses freely; a light tank gets over a ford twice and sinks the third time, every other vehicle gets over once and sinks the second time, until the ice has healed after some minutes; and any vehicle heavier than a light tank that stops on the ice breaks it. Cracks and the lamps beside the fords (green, amber, blinking red) show what the ice can still carry.
- Your own order takes a vehicle over a cracked ford, at its own risk; a ford with a fresh hole in it is closed to vehicles until it has frozen over. Hold Ctrl and right-click a ford to break its ice: units with explosives shell it, Pyros burn it through, and grenades and rockets that burst on it wear it too.
- A vehicle that breaks through goes down in a burst of water, ice and snow dust, its driver has a last word, and the ship's computer reports the loss. Robots swimming in the icy water freeze after about 14 seconds; a blue thermometer over each one shows how cold it is.
- Snow weather on THE WALL: snowfall that can grow into a storm, drifting snow and the northern lights at night; on the blue side the battle opens at midnight. Penguins, white hares and terns live along its shores.
- On snowy ground, vehicles that stand still slowly gather snow on their roofs and decks; shots, hits and a wreck knock it off.
- Two new briefings for THE WALL, one for each side, a Christmas line for the blue general's win, new lines of both generals on its level card, a short flyby on the card and its own loading picture. With the SHUTTLE option on (EASY, MEDIUM) it starts with your shuttle near your fort.
- Three winter flybys of THE WALL in the main menu; from 1 December to 31 January the menu opens on one of them.
- On 24, 25 and 31 December and on 1 January the pines of the snow levels carry Christmas ornaments and warm lights.
- Grunts, Lasers and Snipers hurry for a moment when they are hit while walking: about a quarter faster for 2 seconds at most, then a rest of about 9 seconds.
- New voice lines in the style of Z: more robots answer with the classic reporting line when selected, and squads in trouble have new calls for help.
- The crane's driver can now get out, like a tank's: select the crane and press EXIT; the empty crane can be taken by any robot. (Not while it is repairing.)
- OPTIONS > MAIN has a new INTERFACE volume for button clicks, menu and message sounds; 0 turns them off. It starts at 100 %, as loud as before.
- OPTIONS > GAME: a new row TERRITORY BORDERS. NONE (the default) shows nothing, as before; DOTTED LINES draws rows of dots along the territory borders in the owner's colour, grey for ground nobody holds; STROKE lays a soft band of the owner's colour along each frontier.
- OPTIONS > GAME: a new row GROUPED RANGE. ON (the default) joins the range rings of a selected group into one outline round all its units instead of many overlapping circles; OFF draws the rings as before. Guns keep their own rings.
- OPTIONS > GRAPHICS: three new rows, each starting on the look and behaviour you know. HEAT GUARD 30 FPS: the game has always held 30 frames a second while the graphics card is over 90 C; now it says so at the top of the screen, and you can turn the guard off. ANTI-ALIASING (FULL, SMAA ONLY, MSAA ONLY): on a very sharp screen one of the two edge smoothers is often enough. MIST DETAIL (FULL, LIGHT): LIGHT draws the mist with less work.
- The repair station sends the orange light of the bridge repair from its crane into the vehicle it repairs.
- UNIT EDITOR: a new background, Arctic, the deep snow of THE WALL with tracks, footprints and snow on parked vehicles, and its own SNOW COVER, SNOW ON VEHICLES and SNOWFALL settings.
Changed:
- The GENERAL rank can now be reached: the speed score gets a head start of one minute on MEDIUM, two on HARD and three on MAYHEM (EASY counts as before), and results you saved earlier are counted again by the same rule.
- The repair station fits the big tanks: the heavy tank stands inside, and the MAMMOTH and the BIZON are repaired on the apron in front of it.
- Big battles run faster: destroyed units are cleared away sooner (wrecks, craters and scorch marks stay), units far from your view cost less, and the pointer, the water mirror and big armies need less work; nothing looks or plays differently.
- Every driver who stands up in a hatch holds a gun, the MAMMOTH and BIZON drivers and an Electrobot at the wheel included; veteran drivers come up four times less often, then fire and can be sniped like any driver.
- Finer stun arcs on the hull of a stunned vehicle, a smoother Pyro flame, a red thermometer over robots in lava, and a destroyed gatling's head lands in about a second instead of spinning in the air.
- The head thrown off a destroyed gun is now a solid piece of wreckage; in open water it splashes and sinks.
- The shuttle's two engine mouths are rebuilt: clean nozzles with glowing rings.
Fixed:
- Clicking one of your buildings while units are selected now drops those units, so setting the building's rally point no longer sends them off.
- Vehicles stay steady at a very low frame rate: their springs no longer run wild when the game runs slowly.
- An APC carrying Pyros can now burn enemy buildings and bridges: hold Ctrl and right-click the building.
- A vehicle at exactly 40 % health is now slowed down like any badly damaged vehicle.
- Shots at a fort's building no longer hurt its tower guns: to destroy a tower gun, aim at the gun itself.
- After RESTART LEVEL the game no longer runs slightly slow when ESC was pressed just as the tactical pause began: the new start always runs at normal speed.
- CHANGES & UPDATES in the main menu lists every change, those of 1.5, 1.4, 1.3, 1.2, 1.1 and 1.0 included, and opens with the main additions of 1.6.

EXPERIMENTAL (provided as is, not tried on real devices: tell us how it works for you)
- Touch screen and gamepad input (the TOUCH and GAMEPAD row on the ADVANCED tab of OPTIONS).
- Mac and Linux versions, as separate downloads.

FILES
- LICENSES.txt: the licence texts (GPL-3.0, the Zod Engine notices, the SIL Open Font License of the Inter Tight font).
- LICENSE_ASSETS.txt: the licence of the art, sound and all other assets (CC BY-NC-SA 4.0).
- SHA256SUMS.txt: a checksum of every file. Check one in PowerShell: Get-FileHash OpenZ.exe -Algorithm SHA256

NOTES
- OpenZ is an unofficial, free, non-commercial fan remake, not affiliated with or endorsed by Rebellion.
- No copyrighted material is used: every asset was made from scratch. The game rules follow the open-source Zod Engine (GPL-3.0).
- The program code is under the GNU GPL v3; the art, sound and all other assets are under the Creative Commons
  Attribution-NonCommercial-ShareAlike 4.0 International licence (CC BY-NC-SA 4.0). See LICENSES.txt and LICENSE_ASSETS.txt.
";
        }
    }

    /// <summary>
    /// of the release player. Other builds are untouched.</summary>
    class OzReleaseAssemblyFilter : IFilterBuildAssemblies
    {
        public int callbackOrder => 0;
        public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies)
        {
            if (!OpenZReleaseBuild.Building) return assemblies;
            var keep = assemblies.Where(a => !Path.GetFileName(a).StartsWith("EditorBridge", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (keep.Length != assemblies.Length) Debug.Log($"[OpenZ Release] left out of the player: {string.Join(", ", assemblies.Except(keep).Select(Path.GetFileName))}");
            return keep;
        }
    }
}

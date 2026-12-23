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
                 
                                                                                                                                 
                                                                              
                                                                                                                                     
                                                                                                                            
                                                                                
                                                                                                                                 
                                                                                                                       
    ///  * version from ONE source: OzVersion.Number + the build day (OzVersion.Tag) -> PlayerSettings.bundleVersion (build only),
    ///    output release\OpenZ_&lt;tag&gt;\OpenZ.exe (an older same-day folder is kept as OpenZ_&lt;tag&gt;_prev_&lt;yyyyMMdd_HHmm&gt;,
    ///    nothing deleted, the builds\ convention);
    ///  * company name "OpenZ" set again for this build, in case the project's own ever differs (exe properties, app.info, registry
    ///    and AppData folders carry this name only); PDB copy off; restored afterwards;
    ///  * post-build: the Burst debug info (*_DoNotShip), IL2CPP's *_BackUpThisFolder_ButDontShipItWithYourGame and any *.pdb move to
    ///    release\_symbols\OpenZ_&lt;tag&gt; (never shipped); the IL2CPP form is checked; the private folder paths the IL2CPP compile
    ///    writes into GameAssembly.dll are overwritten with neutral text of the same length BEFORE the checksums and the leak check;
    ///    README.txt (player readme, no personal info) + LICENSES.txt at the top, then SHA256SUMS.txt over every shipped file;
    ///    the dev record goes NEXT to the folder (release\OpenZ_&lt;tag&gt;_BUILD_INFO.txt), not into it.
    /// A heavy job: run it alone (no Play, no render, GPU cool, the owner's exe closed).
    /// </summary>
    public static class OpenZReleaseBuild
    {
        public const string Define = "OZ_RELEASE";
        public const string ReleaseCompany = "OpenZ";
        static readonly string[] RequiredScenes = { "Intro", "MainMenu", "L01_VirginSoldiers", "L02_Desert", "L03_DeathValley", "L04_DesertIslands", "L05_Volcanic", "L06_Volcanic", "L07_Volcanic", "L08_Volcanic", "L09_Arctic", "L10_TheWall", "L11_Arctic", "L12_Arctic", "L13_Jungle", "L14_Jungle", "L15_Jungle", "L16_Jungle", "L17_CarPark", "L18_BridgeGame", "L19_Mayhem", "L20_Z" };
        internal static bool Building;
                                                                                                                                              
                                                                                                                                                    
        public static string FolderSuffix = "";
                                                                                                                                           
                                                                                                                                        
                                                                                                                                           
                                                                                                                                               
        public const bool Il2CppWindows = true;
        static string Il2CppVariation => Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "windowsstandalonesupport", "Variations", "win64_player_nondevelopment_il2cpp");

        static string JobRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));

        [MenuItem("OpenZ/Release/Build final exe", false, 30)]
        public static string BuildFinal()
        {
            OpenZ.EditorTools.OzCampaignMapGuard.Audit();
            if (EditorApplication.isPlaying) { Debug.LogWarning("[OpenZ Release] stop Play first"); return "playing"; }
            if (EditorApplication.isCompiling) { Debug.LogWarning("[OpenZ Release] wait for the compile to finish"); return "compiling"; }
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();

            // ---- pre-flight
            var scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, e => e.enabled), e => e.path);
            var missing = RequiredScenes.Where(r => !scenes.Any(s => Path.GetFileNameWithoutExtension(s) == r)).ToArray();
            if (missing.Length > 0) return Fail("Build Settings scenes miss " + string.Join(", ", missing) + " (all campaign scenes must be enabled)");
            var introProblem = OzStartupGate17.Problem(BuildTarget.StandaloneWindows64);
            if (introProblem != null) return Fail(introProblem);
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

            info.AppendLine(OzSoundBank.Pack(Path.Combine(dir, "OpenZ_Data"), Path.Combine(sym, "AudioBank")));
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
Free and non-commercial. The maps cover the desert, volcano, winter, jungle and city.
The campaign now opens with Level 1, Virgin Soldiers, and closes with Level 20, Z.

START
- Run OpenZ.exe. The game opens full screen at your screen's resolution (Alt+Enter or OPTIONS > FULLSCREEN for a window).
- A desktop shortcut: right-click OpenZ.exe > Send to > Desktop (create shortcut). Keep OpenZ.exe in its folder: a copy of OpenZ.exe on its own does not start (Windows says UnityPlayer.dll was not found).
- Pick a map in the main menu, choose the difficulty and deploy.
- Capture the territory flags, build robots and vehicles in your factories and fort, and destroy the enemy fort.
- CONTROLS in the main menu lists every key and lets you change them. OPTIONS holds music, screen and game settings.

GAME RECORDING
- Press F1 or click REC in the menu to start. A brief red flash confirms the start.
- F1 stops recording. The game saves 10 seconds after results appear, or sooner if you leave results or quit.
- Clips contain the game image and game sounds only. Hover over REC after saving to see the folder.
- Windows normally saves to Videos\OpenZ. An existing D:\GAME_RECORDINGS_PC1 on a fixed drive takes priority.
- If necessary, OpenZ tries your profile Videos folder and then Recordings inside the game's user data.
- Keep 8 GB free beyond the space you need for the clip. Each MP4 has a new name.
- Output is 3840 x 2160 at 60 fps. A smaller window is upscaled. Slow frames are repeated to keep time.
- Keep the Recorder folder with the game. It includes FFmpeg and its licence notices.

SYSTEM
- Windows 10 / 11, 64-bit, a DirectX 12 graphics card. Allow 18 GB for the game plus space for recordings.
- Settings are stored per Windows user. A log for bug reports is written to
  %USERPROFILE%\AppData\LocalLow\OpenZ\OpenZ\Player.log
- If the game crashes or is closed by force, the log of that session is kept at the next start (the last 10) in
  %USERPROFILE%\AppData\LocalLow\OpenZ\OpenZ\CrashLogs
  Please attach the newest file from there to a bug report. The game itself sends nothing anywhere.

NEW IN 1.7
- Race for the robot factories in Virgin Soldiers or reopen the broken crossings in Z.
- Press Space to skip the opening film. Use PLAY INTRO in Options to change the startup setting.
- Find FLAG SIZE with the search box in OPTIONS. Six sizes are available, from 1x to 2.5x.
- Click the banner to order a capture. The first eligible squad member can take the flag.
- Fort visibility extends farther into the fog.
- Mech health is down 10% from 1.6. Its standard range is now 122 instead of 128.
- Open CHANGES & UPDATES in the menu for the version history.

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

    //                                                                                                                                
    /// of the release player. Other builds are untouched.</summary>
    class OzReleaseAssemblyFilter : IFilterBuildAssemblies
    {
        public int callbackOrder => 0;
        public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies)
        {
            if (!OpenZReleaseBuild.Building) return assemblies;
            var keep = assemblies.Where(a => !Path.GetFileName(a).StartsWith("MCPForUnity", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (keep.Length != assemblies.Length) Debug.Log($"[OpenZ Release] left out of the player: {string.Join(", ", assemblies.Except(keep).Select(Path.GetFileName))}");
            return keep;
        }
    }
}

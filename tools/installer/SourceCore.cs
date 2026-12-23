using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace OpenZVK.Update
{
    public sealed class CommitAuthor { public string date; }
    public sealed class CommitBody { public string message; public CommitAuthor author; }
    public sealed class CommitChoice
    {
        public string sha; public CommitBody commit;
        public override string ToString() { return sha.Substring(0, 10) + " · " + (commit.message ?? "").Split('\n')[0]; }
    }
    public sealed class SourceFile { public string path, sha256; }
    public sealed class SourceIdentity
    {
        public string repository = Format.Repository, commit, branch, mode;
        public bool compatibilityPatch;
        public List<SourceFile> files = new List<SourceFile>();
    }
    public sealed class ResourceArchive { public string name, sha256; public long length; }
    public sealed class ResourceFile { public string path, sha256, archive; public long length; }
    public sealed class ResourceIndex { public int schema; public string version, releaseTag; public List<ResourceArchive> archives; public List<ResourceFile> files; }
    public sealed class ResourceState { public string version; public List<ResourceFile> files = new List<ResourceFile>(); }
    public sealed class SourceManager
    {
        readonly GitHub github;
        public SourceManager(GitHub github) { this.github = github; }
        public static void ValidateWorkspace(string workspace)
        {
            string full = Path.GetFullPath(workspace);
            using (var running = ActiveBuild(LastBuild(full)))
                if (running != null) throw new IOException("Unity is building this project. Resume the local project to follow its progress.");
            string unityLock = Path.Combine(full, "source", "Temp", "UnityLockfile");
            if (File.Exists(unityLock))
            {
                try { using (File.Open(unityLock, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
                catch (IOException) { throw new IOException("Unity is using this project. Wait for the build to finish or close the editor."); }
            }
            if (full.Substring(Path.GetPathRoot(full).Length).Split(Path.DirectorySeparatorChar).Any(p => p.StartsWith(".", StringComparison.Ordinal)))
                throw new IOException("Unity source projects cannot be inside dot-prefixed folders. Choose a regular folder such as D:\\OpenZ-VK-Source.");
        }
        public static string FindGit()
        {
            var candidates = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(p => Path.Combine(p.Trim('"'), "git.exe")).ToList();
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "cmd", "git.exe"));
            return candidates.FirstOrDefault(File.Exists);
        }
        public static async Task<string> Run(string executable, string directory, IEnumerable<string> arguments, Action<string> log, CancellationToken cancellation)
        {
            var info = new ProcessStartInfo(executable, String.Join(" ", arguments.Select(Quote))) { WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            using (var process = Process.Start(info))
            {
                var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
                while (!process.HasExited)
                {
                    if (cancellation.IsCancellationRequested) { try { process.Kill(); } catch { } cancellation.ThrowIfCancellationRequested(); }
                    await Task.Delay(200).ConfigureAwait(false);
                }
                string output = await stdout.ConfigureAwait(false), error = await stderr.ConfigureAwait(false);
                if (!String.IsNullOrWhiteSpace(output)) log(output.Trim()); if (!String.IsNullOrWhiteSpace(error)) log(error.Trim());
                if (process.ExitCode != 0) throw new IOException(Path.GetFileName(executable) + " failed (" + process.ExitCode + "). " + error);
                return output.Trim();
            }
        }
        static string Quote(string value)
        {
            // Windows command-line quoting; no command shell is involved.
            var result = new StringBuilder("\""); int slashes = 0;
            foreach (char c in value) { if (c == '\\') { slashes++; continue; } if (c == '"') result.Append('\\', slashes * 2 + 1); else result.Append('\\', slashes); result.Append(c); slashes = 0; }
            result.Append('\\', slashes * 2); return result.Append('"').ToString();
        }
        public async Task<List<CommitChoice>> Commits(string branch, int page, CancellationToken cancellation)
        {
            if (branch != "main" && branch != "dev") throw new ArgumentException("Choose main or dev.");
            return await github.Api<List<CommitChoice>>("commits?sha=" + branch + "&per_page=100&page=" + page, cancellation).ConfigureAwait(false);
        }
        public async Task<SourceIdentity> Retrieve(string workspace, string branch, string revision, bool useGit, Action<string> log, CancellationToken cancellation, Action<long,long> progress = null)
        {
            if (branch != "main" && branch != "dev") throw new ArgumentException("Choose main or dev.");
            if (!Regex.IsMatch(revision ?? "", "^[a-fA-F0-9]{7,40}$")) throw new ArgumentException("Choose a commit or enter its 7–40 character hexadecimal ID.");
            var commit = await github.Api<CommitChoice>("commits/" + revision, cancellation).ConfigureAwait(false);
            if (!Regex.IsMatch(commit.sha ?? "", "^[a-f0-9]{40}$")) throw new InvalidDataException("GitHub did not identify the source commit.");
            workspace = Path.GetFullPath(workspace).TrimEnd(Path.DirectorySeparatorChar);
            ValidateWorkspace(workspace);
            Format.SafePath(Path.GetDirectoryName(workspace), Path.GetFileName(workspace));
            string marker = Path.Combine(workspace, "FORK_SOURCE.json");
            SourceIdentity previous = null;
            if (File.Exists(marker)) { previous = Format.Json().Deserialize<SourceIdentity>(File.ReadAllText(marker)); if (previous.repository != Format.Repository) throw new IOException("This workspace belongs to another project."); }
            else if (Directory.Exists(workspace) && Directory.EnumerateFileSystemEntries(workspace).Any()) throw new IOException("Choose an empty source workspace. Existing projects can be used as a resource source.");
            var identity = new SourceIdentity { commit = commit.sha, branch = branch, mode = useGit ? "git" : "archive" };
            if (useGit)
            {
                string git = FindGit(); if (git == null) throw new IOException("Git is not installed. Continue without Git or install it from git-scm.com.");
                bool cloned = false;
                if (!Directory.Exists(Path.Combine(workspace, ".git")))
                {
                    if (Directory.Exists(workspace) && Directory.EnumerateFileSystemEntries(workspace).Any()) throw new IOException("Use a new empty workspace when switching from archive mode to Git.");
                    Directory.CreateDirectory(Path.GetDirectoryName(workspace));
                    await Run(git, Path.GetDirectoryName(workspace), new[] { "clone", "--filter=blob:none", "--no-checkout", "https://github.com/" + Format.Repository + ".git", workspace }, log, cancellation).ConfigureAwait(false);
                    cloned = true;
                }
                string exclude = Path.Combine(workspace, ".git", "info", "exclude");
                File.AppendAllText(exclude, "\n/FORK_SOURCE.json\n/.local/\n/builds/\n");
                string dirty = cloned ? "" : await Run(git, workspace, new[] { "status", "--porcelain", "--untracked-files=no" }, log, cancellation).ConfigureAwait(false);
                if (dirty.Length != 0) throw new IOException("This checkout contains local source changes. Save them or choose another workspace before switching versions.");
                await Run(git, workspace, new[] { "fetch", "origin", branch }, log, cancellation).ConfigureAwait(false);
                await Run(git, workspace, new[] { "checkout", "--detach", commit.sha }, log, cancellation).ConfigureAwait(false);
                string tracked = await Run(git, workspace, new[] { "ls-files" }, s => { }, cancellation).ConfigureAwait(false);
                foreach (string path in tracked.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    if (File.Exists(Format.SafePath(workspace, path))) identity.files.Add(new SourceFile { path = path, sha256 = Format.FileHash(Format.SafePath(workspace, path)) });
            }
            else
            {
                if (Directory.Exists(Path.Combine(workspace, ".git"))) throw new IOException("This workspace uses Git. Install Git or choose a separate archive workspace.");
                Directory.CreateDirectory(workspace);
                if (previous == null) File.WriteAllText(marker, Format.Json().Serialize(new SourceIdentity { mode = "archive", branch = branch }), new UTF8Encoding(false));
                if (previous != null)
                    foreach (var file in previous.files)
                    {
                        string path = Format.SafePath(workspace, file.path);
                        if (File.Exists(path) && Format.FileHash(path) != file.sha256) throw new IOException("Local source changes are preserved. Use another workspace or save your changes before switching: " + file.path);
                    }
                string archive = Path.Combine(workspace, ".local", "downloads", commit.sha + ".zip");
                log("Downloading source snapshot " + commit.sha.Substring(0, 10) + " without Git. Game resources will be retained.");
                await github.DownloadFile("https://codeload.github.com/" + Format.Repository + "/zip/" + commit.sha, archive, null, (n, total) => { if (progress != null) progress(n, total); log("Source download: " + Format.Size(n)); }, cancellation).ConfigureAwait(false);
                ApplyArchive(workspace, archive, previous, identity, cancellation);
                string stamp = Path.Combine(workspace, "source/Assets/OpenZ/Scripts/Multiplayer/Unity/Editor/OzForkBuildStamp.cs");
                if (File.Exists(stamp) && !File.ReadAllText(stamp).Contains("FORK_SOURCE.json"))
                {
                    using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("OpenZVK.BuildStamp"))
                    using (var input = new StreamReader(resource)) File.WriteAllText(stamp, input.ReadToEnd(), new UTF8Encoding(false));
                    identity.compatibilityPatch = true;
                    // This is an explicit build-provenance compatibility change. Keep
                    // it visible in the player stamp and permit a later source switch.
                    identity.files.First(f => f.path == "source/Assets/OpenZ/Scripts/Multiplayer/Unity/Editor/OzForkBuildStamp.cs").sha256 = Format.FileHash(stamp);
                }
            }
            File.WriteAllText(marker, Format.Json().Serialize(identity), new UTF8Encoding(false));
            log("Source ready: " + branch + " · " + commit.sha + " · " + identity.mode + ".");
            return identity;
        }
        public static void ApplyArchive(string workspace, string archive, SourceIdentity previous, SourceIdentity identity, CancellationToken cancellation)
        {
            var entries = ReadArchive(archive, true);
            string staging = Path.Combine(workspace, ".local", "source-stage-" + Guid.NewGuid().ToString("N"));
            string backup = Path.Combine(staging, "backup"), incoming = Path.Combine(staging, "incoming");
            var touched = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var zip = ZipFile.OpenRead(archive)) foreach (var item in entries)
                {
                    cancellation.ThrowIfCancellationRequested(); string output = Format.SafePath(incoming, item.Key); Directory.CreateDirectory(Path.GetDirectoryName(output));
                    using (var input = zip.GetEntry(item.Value).Open()) using (var stream = File.Create(output)) input.CopyTo(stream);
                    identity.files.Add(new SourceFile { path = item.Key, sha256 = Format.FileHash(output) });
                }
                foreach (string relative in entries.Keys.Concat(previous == null ? new string[0] : previous.files.Select(f => f.path)).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    cancellation.ThrowIfCancellationRequested(); string target = Format.SafePath(workspace, relative);
                    bool existed = File.Exists(target);
                    if (existed) { string saved = Format.SafePath(backup, relative); Directory.CreateDirectory(Path.GetDirectoryName(saved)); File.Copy(target, saved); }
                    touched.Add(relative, existed);
                    if (entries.ContainsKey(relative)) { Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(Format.SafePath(incoming, relative), target, true); }
                    else if (existed) File.Delete(target);
                }
            }
            catch
            {
                foreach (var item in touched) { string path = Format.SafePath(workspace, item.Key); if (item.Value) File.Copy(Format.SafePath(backup, item.Key), path, true); else if (File.Exists(path)) File.Delete(path); }
                throw;
            }
            finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
        }
        public static Dictionary<string, string> ReadArchive(string archive, bool source)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); long total = 0;
            using (var zip = ZipFile.OpenRead(archive))
                foreach (var entry in zip.Entries)
                {
                    if (entry.FullName.EndsWith("/")) continue;
                    string path = entry.FullName;
                    if (source) { int slash = path.IndexOf('/'); if (slash < 0) throw new InvalidDataException("Missing snapshot root."); path = path.Substring(slash + 1); }
                    Format.SafePath(Path.Combine(Path.GetPathRoot(Environment.CurrentDirectory), "source-check"), path);
                    if (path.Split('/').Any(s => s == ".git" || s == ".local") || path == "FORK_SOURCE.json") throw new InvalidDataException("Unexpected source metadata in archive.");
                    if (!source && !MediaPath(path) && !path.StartsWith("source/Assets/", StringComparison.Ordinal) && !path.StartsWith("source/Packages/org.openz.datachannel/", StringComparison.Ordinal)) throw new InvalidDataException("Unexpected resource archive entry.");
                    total += entry.Length;
                    if (entry.Length > 4L * 1024 * 1024 * 1024 || total > (source ? 2L : 16L) * 1024 * 1024 * 1024 || result.Count > 100000 || result.ContainsKey(path)) throw new InvalidDataException("Invalid archive size or duplicate path.");
                    result.Add(path, entry.FullName);
                }
            return result;
        }
        public async Task Resources(string workspace, string existingProject, Action<string> log, CancellationToken cancellation, string localIndex = null, Action<long,long> progress = null)
        {
            ValidateWorkspace(workspace);
            if (!File.Exists(Path.Combine(workspace, "FORK_SOURCE.json"))) throw new IOException("Retrieve a source revision first.");
            string marker = Path.Combine(workspace, ".local", "resources-ready.txt");
            string pointerPath = Path.Combine(workspace, "SOURCE_RESOURCES.json");
            var pointerData=File.Exists(pointerPath)?Format.Json().Deserialize<Dictionary<string, object>>(File.ReadAllText(pointerPath)):null;
            string wantedVersion = pointerData!=null&&Convert.ToInt32(pointerData["schema"])>=2 ? (string)pointerData["version"] : null;
            string statePath = Path.Combine(workspace, ".local", "resources-state.json");
            if (File.Exists(statePath))
            {
                var state = Format.Json().Deserialize<ResourceState>(File.ReadAllText(statePath));
                if ((wantedVersion==null||state.version == wantedVersion) && state.files.Count > 0 && HasMedia(wantedVersion, state.files) && state.files.All(f => Matches(workspace,f)))
                {
                    if (!File.Exists(marker)) File.WriteAllText(marker, "Resources retained across source revisions.");
                    log("The required Unity resource package is already installed. No download needed.");
                    return;
                }
            }
            if (!String.IsNullOrWhiteSpace(existingProject))
            {
                var reused=new ResourceState{version=wantedVersion};
                string project = Directory.Exists(Path.Combine(existingProject, "Assets")) ? existingProject : Path.Combine(existingProject, "source");
                if (!File.Exists(Path.Combine(project, "Assets/OpenZ/Scenes/MainMenu.unity"))) throw new IOException("Select a complete Unity project with the OpenZ scenes.");
                string package = Path.Combine(project, "Assets/OpenZ/Resources/OpenZ/resource_package.json");
                if (wantedVersion != null && (!File.Exists(package) || (string)Format.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(package))["version"] != wantedVersion))
                    throw new IOException("This local Unity project has a different resource package. Choose the package required by the selected source version: " + wantedVersion);
                var media = MediaPaths.Select(p => Path.Combine(project, p)).Where(File.Exists).ToArray();
                if (wantedVersion == "openz-1.7-vk-1" && media.Length != MediaPaths.Length)
                    throw new IOException("The selected 1.7 project is missing startup movies or recording tools. Use the published bundle.");
                foreach (string file in Directory.GetFiles(Path.Combine(project, "Assets"), "*", SearchOption.AllDirectories).Concat(media))
                {
                    cancellation.ThrowIfCancellationRequested(); string relative = "source/" + file.Substring(project.Length + 1).Replace('\\', '/');
                    if (relative.StartsWith("source/Assets/OpenZ/Scripts/", StringComparison.Ordinal) || relative.StartsWith("source/Assets/OpenZ/Shaders/", StringComparison.Ordinal)) continue;
                    if (Regex.IsMatch(relative, @"^source/Assets/OpenZ/(PrivateOnline|VKPrivateBench)(/|\.meta$)|/DuelOnline\.json(\.meta)?$", RegexOptions.IgnoreCase)) continue;
                    if (relative.Contains("/fork_build_resources.json") || relative.Contains("/Menu/build_info.json")) continue;
                    reused.files.Add(new ResourceFile{path=relative,length=new FileInfo(file).Length,sha256=Format.FileHash(file)});
                    string output = Format.SafePath(workspace, relative); if (File.Exists(output) && Format.FileHash(output) == Format.FileHash(file)) continue;
                    BackupResource(workspace, relative); Directory.CreateDirectory(Path.GetDirectoryName(output)); File.Copy(file, output, true);
                }
                string plugin = Path.Combine(project, "Packages/org.openz.datachannel/Plugins/x86_64/datachannel.dll");
                if (File.Exists(plugin)) { string output = Format.SafePath(workspace, "source/Packages/org.openz.datachannel/Plugins/x86_64/datachannel.dll"); Directory.CreateDirectory(Path.GetDirectoryName(output)); File.Copy(plugin, output, true); }
                if(File.Exists(plugin))reused.files.Add(new ResourceFile{path="source/Packages/org.openz.datachannel/Plugins/x86_64/datachannel.dll",length=new FileInfo(plugin).Length,sha256=Format.FileHash(plugin)});
                if(File.Exists(statePath))
                {
                    var prior=Format.Json().Deserialize<ResourceState>(File.ReadAllText(statePath));var paths=new HashSet<string>(reused.files.Select(f=>f.path),StringComparer.OrdinalIgnoreCase);
                    foreach(var old in prior.files.Where(f=>!paths.Contains(f.path))){string path=Format.SafePath(workspace,old.path);if(File.Exists(path)){if(!Matches(workspace,old))BackupResource(workspace,old.path);File.Delete(path);}}
                }
                Directory.CreateDirectory(Path.GetDirectoryName(statePath));File.WriteAllText(statePath,Format.Json().Serialize(reused));
                log("Reused local Unity resources without downloading them.");
            }
            else
            {
                Release release = null; ResourceIndex index;
                if (localIndex != null) index = Format.Json().Deserialize<ResourceIndex>(File.ReadAllText(localIndex));
                else
                {
                    var releases = await github.Api<List<Release>>("releases?per_page=100", cancellation).ConfigureAwait(false);
                    string wantedTag = null; string pointer = Path.Combine(workspace, "SOURCE_RESOURCES.json");
                    if (File.Exists(pointer)) wantedTag = (string)Format.Json().Deserialize<Dictionary<string, object>>(File.ReadAllText(pointer))["releaseTag"];
                    release = releases.FirstOrDefault(r => !r.draft && (wantedTag == null || r.tag_name == wantedTag) && r.assets.Any(a => a.name == "OpenZ-VK-source-resources.json"));
                    if (release == null) throw new IOException("The source resource bundle is not published yet. Select an existing full Unity project or the local review bundle.");
                    index = Format.Json().Deserialize<ResourceIndex>(await github.Text(GitHub.AssetUrl(release.tag_name, "OpenZ-VK-source-resources.json"), 16 * 1024 * 1024, cancellation).ConfigureAwait(false));
                }
                if (index.schema != 2 || (wantedVersion!=null&&index.version != wantedVersion) || (release != null && index.releaseTag != release.tag_name) || index.archives == null || index.archives.Count > 20 || index.files == null || index.files.Count == 0) throw new InvalidDataException("The resource bundle does not match the selected source version.");
                if(wantedVersion==null)log("This historical revision predates resource package pinning. Using the available base resources; older revisions may require their original assets.");
                log("Checking the required resource package. Unchanged files will be reused.");
                ValidateResources(workspace,index);
                var archives = new Dictionary<string,string>(StringComparer.Ordinal);
                foreach (var asset in index.archives)
                {
                    if (!Regex.IsMatch(asset.name ?? "", "^OpenZ-VK-UnityResources-part[0-9]{2}\\.zip$") || !Format.IsHash(asset.sha256) || asset.length <= 0 || asset.length >= 2000000000 || (release != null && !release.assets.Any(a => a.name == asset.name && a.size == asset.length))) throw new InvalidDataException("Invalid source resource asset.");
                    if (index.files.Where(f=>f.archive==asset.name).All(f=>Matches(workspace,f))) continue;
                    string archive = localIndex != null ? Path.Combine(Path.GetDirectoryName(localIndex), asset.name) : Path.Combine(workspace, ".local", "downloads", index.version, asset.name);
                    log("Preparing required Unity resources: " + asset.name);
                    if (localIndex != null) { if (!File.Exists(archive) || new FileInfo(archive).Length != asset.length || Format.FileHash(archive) != asset.sha256) throw new InvalidDataException("Local resource bundle checksum mismatch."); }
                    else await github.DownloadFile(GitHub.AssetUrl(release.tag_name, asset.name), archive, asset.sha256, (n, total) =>
                    {
                        if (n == asset.length)
                        {
                            if (progress != null) progress(0, 0);
                            log("Download complete. Verifying " + asset.name + "…");
                        }
                        else
                        {
                            if (progress != null) progress(n, asset.length);
                            log(asset.name + ": " + Format.Size(n) + " / " + Format.Size(asset.length));
                        }
                    }, cancellation, asset.length).ConfigureAwait(false);
                    archives.Add(asset.name,archive);
                }
                ApplyResources(workspace,index,archives,cancellation,log,progress);
            }
            if (!File.Exists(Path.Combine(workspace, "source/Packages/org.openz.datachannel/Plugins/x86_64/datachannel.dll"))) throw new IOException("The native datachannel dependency is missing. Use the published resource bundle or a complete fork Unity project.");
            Directory.CreateDirectory(Path.GetDirectoryName(marker)); File.WriteAllText(marker, "Resources retained across source revisions.");
            log("Game resources are ready. Next: set up Unity and build.");
        }
        // These files live beside Assets in the upstream 1.7 Unity project.
        static readonly string[] MediaPaths = {
            "StartupMovies/Chase_1080.mp4", "StartupMovies/Chase_vp8.webm",
            "StartupMovies/GoodHoliday_1080.mp4", "StartupMovies/GoodHoliday_4k.mp4", "StartupMovies/GoodHoliday_vp8.webm",
            "RecorderKit/COPYING.txt", "RecorderKit/IMAGEIO.txt", "RecorderKit/NOTICE.txt", "RecorderKit/SHA256.json",
            "RecorderKit/linux-x64/ffmpeg", "RecorderKit/mac-arm64/ffmpeg", "RecorderKit/mac-universal/ffmpeg",
            "RecorderKit/mac-x64/ffmpeg", "RecorderKit/windows-x64/ffmpeg.exe"
        };
        static bool MediaPath(string path)
        {
            return path.StartsWith("source/", StringComparison.Ordinal) && MediaPaths.Contains(path.Substring(7), StringComparer.Ordinal);
        }
        static bool HasMedia(string version, IEnumerable<ResourceFile> files)
        {
            if (version != "openz-1.7-vk-1") return true;
            var paths = new HashSet<string>(files.Where(f => f.length > 0).Select(f => f.path), StringComparer.Ordinal);
            return MediaPaths.All(m => paths.Contains("source/" + m));
        }
        static bool Matches(string workspace, ResourceFile file)
        {
            string path=Format.SafePath(workspace,file.path);
            return File.Exists(path)&&new FileInfo(path).Length==file.length&&Format.FileHash(path)==file.sha256;
        }
        static void ValidateResources(string workspace,ResourceIndex index)
        {
            if(!Regex.IsMatch(index.version??"","^[a-zA-Z0-9._-]{1,80}$"))throw new InvalidDataException("Invalid resource package ID.");
            if(!HasMedia(index.version,index.files))throw new InvalidDataException("Incomplete 1.7 media package.");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var file in index.files)
            {
                Format.SafePath(workspace,file.path);
                if(!seen.Add(file.path)||!Format.IsHash(file.sha256)||file.length<0||!index.archives.Any(a=>a.name==file.archive)||
                    !(MediaPath(file.path)||file.path.StartsWith("source/Assets/",StringComparison.Ordinal)||file.path=="source/Packages/org.openz.datachannel/Plugins/x86_64/datachannel.dll")||
                    file.path.StartsWith("source/Assets/OpenZ/Scripts/",StringComparison.Ordinal)||file.path.StartsWith("source/Assets/OpenZ/Shaders/",StringComparison.Ordinal))
                    throw new InvalidDataException("Invalid managed resource path.");
            }
        }
        static void BackupResource(string workspace,string relative)
        {
            string path=Format.SafePath(workspace,relative);if(!File.Exists(path))return;
            string backup=Format.SafePath(workspace,".local/resource-backups/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff")+"/"+relative);
            Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(path,backup);
        }
        public static void ApplyResources(string workspace,ResourceIndex index,Dictionary<string,string> archives,CancellationToken cancellation,Action<string> log=null,Action<long,long> progress=null)
        {
            ValidateResources(workspace,index);
            string statePath=Path.Combine(workspace,".local/resources-state.json");
            var previous=File.Exists(statePath)?Format.Json().Deserialize<ResourceState>(File.ReadAllText(statePath)):new ResourceState();
            var stage=Path.Combine(workspace,".local/resource-stage");Directory.CreateDirectory(stage);
            if(progress!=null)progress(0,0);
            if(log!=null)log("Checking which files need to be extracted…");
            var changed=new List<ResourceFile>();
            foreach(var file in index.files)
            {
                cancellation.ThrowIfCancellationRequested();
                if(!Matches(workspace,file))changed.Add(file);
            }
            long total=changed.Sum(file=>file.length),done=0;
            var updates=Stopwatch.StartNew();
            // Verify every changed file before changing the working resource set.
            foreach(var group in changed.GroupBy(f=>f.archive))
            {
                if(log!=null)log("Extracting and verifying "+group.Key+"…");
                using(var zip=ZipFile.OpenRead(archives[group.Key]))foreach(var file in group)
                {
                    cancellation.ThrowIfCancellationRequested();var entry=zip.GetEntry(file.path);
                    if(entry==null||entry.Length!=file.length)throw new InvalidDataException("Resource archive is incomplete.");
                    string path=Format.SafePath(stage,file.path);Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using(var input=entry.Open())using(var output=File.Create(path))input.CopyTo(output);
                    if(Format.FileHash(path)!=file.sha256)throw new InvalidDataException("Resource file checksum mismatch.");
                    done+=file.length;
                    if(progress!=null&&updates.ElapsedMilliseconds>=200){progress(done,total);updates.Restart();}
                }
            }
            cancellation.ThrowIfCancellationRequested();
            if(log!=null)log("Applying the verified game resources…");
            if(progress!=null)progress(0,total);
            done=0;
            // Finish applying the resource set before honoring another cancellation.
            foreach(var file in changed)
            {
                string path=Format.SafePath(workspace,file.path);var old=previous.files.FirstOrDefault(f=>f.path==file.path);
                if(File.Exists(path)&&(old==null||!Matches(workspace,old)))BackupResource(workspace,file.path);
                Directory.CreateDirectory(Path.GetDirectoryName(path));File.Copy(Format.SafePath(stage,file.path),path,true);
                done+=file.length;
                if(progress!=null&&updates.ElapsedMilliseconds>=200){progress(done,total);updates.Restart();}
            }
            var nextPaths=new HashSet<string>(index.files.Select(f=>f.path),StringComparer.OrdinalIgnoreCase);
            foreach(var old in previous.files.Where(f=>!nextPaths.Contains(f.path)))
            {
                string path=Format.SafePath(workspace,old.path);if(!File.Exists(path))continue;
                if(!Matches(workspace,old))BackupResource(workspace,old.path);File.Delete(path);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(statePath));File.WriteAllText(statePath,Format.Json().Serialize(new ResourceState{version=index.version,files=index.files}));
            Directory.Delete(stage,true);
            if(progress!=null)progress(total,total);
        }
        public static string RequiredUnity(string workspace)
        {
            string path = Path.Combine(workspace, "source/ProjectSettings/ProjectVersion.txt");
            if (!File.Exists(path)) return "Retrieve sources first";
            var match = Regex.Match(File.ReadAllText(path), @"m_EditorVersion:\s*([^\r\n]+)"); return match.Success ? match.Groups[1].Value.Trim() : "Unknown Unity version";
        }
        public static string FindUnity(string version)
        {
            return UnityEditors(version).FirstOrDefault(path=>UnityVersion(path)==version);
        }
        internal static string UnityVersion(string path)
        {
            if (!File.Exists(path) || !String.Equals(Path.GetFileName(path),"Unity.exe",StringComparison.OrdinalIgnoreCase)) return null;
            var info=FileVersionInfo.GetVersionInfo(path);
            if (!String.Equals(info.ProductName,"Unity",StringComparison.OrdinalIgnoreCase)) return null;
            var match=Regex.Match(info.ProductVersion??"", @"^\d+\.\d+\.\d+[abfp]\d+(?=$|[_+ ])");
            return match.Success?match.Value:null;
        }
        internal static IEnumerable<string> UnityEditors(string preferredVersion)
        {
            string configured=Environment.GetEnvironmentVariable("UNITY_EDITOR_PATH");
            if(File.Exists(configured))yield return configured;
            string hubData=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"UnityHub");
            string customRoot=UnityHubInstallRoot(hubData);
            string defaultRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Unity","Hub","Editor");
            var roots=new[]{customRoot,defaultRoot}.Where(root=>!String.IsNullOrWhiteSpace(root)).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach(string root in roots)
            {
                string path=Path.Combine(root,preferredVersion,"Editor","Unity.exe");
                if(File.Exists(path))yield return path;
            }
            foreach(string path in RegisteredUnityEditors())yield return path;
            foreach(string root in roots)
            {
                foreach(string folder in EditorFolders(root))
                {
                    string path=Path.Combine(folder,"Editor","Unity.exe");
                    if(File.Exists(path))yield return path;
                }
            }
            foreach(var drive in DriveInfo.GetDrives().Where(d=>d.IsReady&&d.DriveType==DriveType.Fixed))
            {
                string path=Path.Combine(drive.RootDirectory.FullName,"Unity",preferredVersion,"Editor","Unity.exe");
                if(File.Exists(path))yield return path;
            }
        }
        internal static string UnityHubInstallRoot(string hubData)
        {
            try
            {
                string file=Path.Combine(hubData,"secondaryInstallPath.json");
                if(!File.Exists(file))return null;
                string path=Format.Json().Deserialize<string>(File.ReadAllText(file));
                return !String.IsNullOrWhiteSpace(path)&&Path.IsPathRooted(path)?Path.GetFullPath(path):null;
            }
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}
            catch(ArgumentException){return null;}
            catch(InvalidOperationException){return null;}
        }
        static string[] EditorFolders(string root)
        {
            try{return Directory.Exists(root)?Directory.GetDirectories(root):new string[0];}
            catch(IOException){return new string[0];}
            catch(UnauthorizedAccessException){return new string[0];}
        }
        static List<string> RegisteredUnityEditors()
        {
            var paths=new List<string>();
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
            {
                try
                {
                    using(var uninstall=hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                    {
                        if(uninstall==null)continue;
                        foreach(string key in uninstall.GetSubKeyNames())
                        {
                            using(var entry=uninstall.OpenSubKey(key))
                            {
                                if(entry==null||!Regex.IsMatch(entry.GetValue("DisplayName") as string??"",@"^Unity \d+\."))continue;
                                string icon=entry.GetValue("DisplayIcon") as string;
                                if(String.IsNullOrWhiteSpace(icon))continue;
                                string path=Regex.Replace(icon,@",-?\d+$","").Trim().Trim('"');
                                if(File.Exists(path))paths.Add(path);
                            }
                        }
                    }
                }
                catch(System.Security.SecurityException){}
                catch(UnauthorizedAccessException){}
                catch(IOException){}
            }
            return paths;
        }
        public static string BuildLog(string workspace)
        {
            return Path.Combine(workspace, ".local", "Unity-build.log");
        }

        public static string BuildRecord(string workspace)
        {
            return Path.Combine(workspace, ".local", "installer-build.json");
        }

        public sealed class BuildSession
        {
            public int processId;
            public long started;
            public string commit;
        }

        public static Process ActiveBuild(BuildSession session)
        {
            if (session == null || session.processId <= 0) return null;
            try
            {
                var process = Process.GetProcessById(session.processId);
                if (process.ProcessName.Equals("Unity", StringComparison.OrdinalIgnoreCase) &&
                    process.StartTime.ToUniversalTime().Ticks == session.started)
                {
                    // Retain a handle so ExitCode remains available after an attached process exits.
                    if (process.Handle != IntPtr.Zero) return process;
                }
                process.Dispose();
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return null;
        }

        public static BuildSession LastBuild(string workspace)
        {
            string path = BuildRecord(workspace);
            if (!File.Exists(path)) return null;
            try { return Format.Json().Deserialize<BuildSession>(File.ReadAllText(path)); }
            catch (ArgumentException) { return null; }
        }

        public static string BuildPhase(string line)
        {
            if (line.Contains("Build completed with a result of 'Succeeded'") || line.Contains("[OpenZ Duel] Built")) return "Checking the Windows build";
            if (line.Contains("Incremental Player Build") || line.Contains("CopyFiles") || line.Contains("Writing data files")) return "Packaging the Windows game";
            if (line.Contains("Opening scene '")) return "Processing maps and scenes";
            if (line.Contains("Compiling shader")) return "Compiling shaders";
            if (line.Contains("Compiling Scripts") || line.Contains(" Csc ") || line.Contains("ScriptAssembliesAndTypeDB")) return "Compiling C# scripts";
            if (line.Contains("Importing asset") || line.Contains("Start importing ") || line.Contains("Asset Pipeline Refresh")) return "Importing game assets";
            if (line.Contains("Licensing::")) return "Checking the Unity license";
            return null;
        }

        static readonly Regex BuildStep = new Regex(@"^\[\s*([0-9]{1,9})/([0-9]{1,9})\s");
        public static async Task WatchBuild(Process process, string path, Action<string> log, Action<string> status, Action<long,long> progress = null)
        {
            DateTime started = process.StartTime.ToUniversalTime(), lastChange = started;
            string phase = "Starting Unity", lastError = null;
            long position = 0;
            long done = 0, total = 0;
            string remainder = "";
            do
            {
                bool ended = process.HasExited;
                try
                {
                    if (File.Exists(path))
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (stream.Length < position) { position = 0; remainder = ""; }
                        if (stream.Length > position)
                        {
                            stream.Position = position;
                            using (var reader = new StreamReader(stream))
                            {
                                string[] lines = (remainder + reader.ReadToEnd()).Split('\n');
                                position = stream.Position;
                                remainder = lines[lines.Length-1];
                                lastChange = DateTime.UtcNow;
                                for (int i = 0; i < lines.Length - (ended ? 0 : 1); i++)
                                {
                                    string line = lines[i].Trim();
                                    string next = BuildPhase(line);
                                    if (next != null && next != phase) { phase = next; log(phase); done = total = 0; }
                                    var step = BuildStep.Match(line);
                                    if (step.Success)
                                    {
                                        done = Int32.Parse(step.Groups[1].Value);
                                        total = Int32.Parse(step.Groups[2].Value);
                                        if (done > total) total = 0;
                                    }
                                    if (line.Contains("error CS") || line.Contains("Aborting batchmode") ||
                                        line.Contains("No valid Unity Editor license") || line.Contains("BuildFailedException"))
                                    {
                                        lastError = line;
                                        log(line);
                                    }
                                }
                            }
                        }
                    }
                }
                catch (IOException) { /* Unity can reopen its log during startup. */ }
                if (ended) break;
                DateTime now = DateTime.UtcNow;
                if (progress != null) progress(done,total);
                if (status != null) status(phase + (total > 0 ? "  ·  Unity tasks " + done + "/" + total : "") + "  ·  " + (now-started).ToString(@"hh\:mm\:ss") +
                    " elapsed  ·  " + (position == 0 ? "Waiting for the first log entry" :
                    "Last log activity " + (int)(now-lastChange).TotalSeconds + " s ago") +
                    ((now-lastChange).TotalMinutes >= 2 ? "  ·  No recent output. Check the Unity log." : ""));
                await Task.Delay(1000).ConfigureAwait(false);
            } while (true);
            if (process.ExitCode != 0) throw new IOException(lastError ?? "Unity exited with code " + process.ExitCode + ". Open the build log for details.");
        }

        public async Task Build(string workspace, string unity, Action<string> log, CancellationToken cancellation, Action<string> status = null, Action<long,long> progress = null)
        {
            ValidateWorkspace(workspace);
            if (!File.Exists(unity) || !File.Exists(Path.Combine(workspace, "FORK_SOURCE.json"))) throw new IOException("Choose the required Unity editor and retrieve a source version first.");
            string requiredEditor=RequiredUnity(workspace);
            string selectedEditor=UnityVersion(unity);
            if(selectedEditor!=null&&Regex.IsMatch(requiredEditor,@"^\d+\.\d+\.\d+[abfp]\d+$")&&selectedEditor!=requiredEditor)
                throw new IOException("This revision requires Unity "+requiredEditor+". The selected editor is Unity "+selectedEditor+".");
            if (!File.Exists(Path.Combine(workspace, ".local", "resources-ready.txt"))) throw new IOException("Prepare the Unity resources before building.");
            string resourcePointer=Path.Combine(workspace,"SOURCE_RESOURCES.json");
            if(File.Exists(resourcePointer))
            {
                var pin=Format.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(resourcePointer));
                string required=Convert.ToInt32(pin["schema"])>=2?(string)pin["version"]:null;
                string actual=Path.Combine(workspace,"source/Assets/OpenZ/Resources/OpenZ/resource_package.json");
                if(required!=null&&(!File.Exists(actual)||(string)Format.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(actual))["version"]!=required))
                    throw new IOException("This source revision needs a different Unity resource package. Return to Resources and prepare the required update before building.");
                string completed=Path.Combine(workspace,".local/resources-state.json");
                if(required!=null&&(!File.Exists(completed)||Format.Json().Deserialize<ResourceState>(File.ReadAllText(completed)).version!=required))
                    throw new IOException("Resource preparation did not finish. Return to Resources and complete it before building.");
            }
            string project = Path.Combine(workspace, "source"), output = Path.Combine(workspace, "builds", "OpenZ-VK-Local"), buildLog = BuildLog(workspace);
            string method = "OpenZ.Multiplayer.Editor.DuelBuild.Windows";
            if (!File.Exists(Path.Combine(project, "Assets/OpenZ/Scripts/Multiplayer/Unity/Editor/DuelBuild.cs")))
            {
                string bridge = Path.Combine(project, "Assets/Editor/OpenZVKInstallerBuild.cs"); Directory.CreateDirectory(Path.GetDirectoryName(bridge));
                using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("OpenZVK.LegacyBuild")) using (var input = new StreamReader(resource)) File.WriteAllText(bridge, input.ReadToEnd(), new UTF8Encoding(false));
                method = "OpenZVKInstallerBuild.Windows";
            }
            Directory.CreateDirectory(output);
            cancellation.ThrowIfCancellationRequested();
            string result = Path.Combine(output, "BUILD_RESULT.txt");
            var identity = Format.Json().Deserialize<SourceIdentity>(File.ReadAllText(Path.Combine(workspace, "FORK_SOURCE.json")));
            var args = new[] { "-batchmode", "-nographics", "-noaudio", "-quit", "-projectPath", project,
                "-executeMethod", method, "-oz-duel-output", output, "-logFile", buildLog };
            var info = new ProcessStartInfo(unity, String.Join(" ", args.Select(Quote))) {
                WorkingDirectory = workspace, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
            log("Starting Unity " + requiredEditor + ". Log: " + buildLog);
            File.WriteAllText(buildLog, "");
            if (File.Exists(result)) File.Delete(result);
            using (var process = Process.Start(info))
            {
                var session = new BuildSession { processId = process.Id, started = process.StartTime.ToUniversalTime().Ticks, commit = identity.commit };
                File.WriteAllText(BuildRecord(workspace), Format.Json().Serialize(session));
                await WatchBuild(process, buildLog, log, status, progress).ConfigureAwait(false);
            }
            if (!File.Exists(result) || !File.ReadAllText(result).StartsWith("Succeeded") || !File.Exists(Path.Combine(output, "openz-vk.exe"))) throw new IOException("Unity did not report a successful build. Read " + buildLog);
            if (!File.Exists(Path.Combine(output, "FORK_BUILD.json")) || method == "OpenZVKInstallerBuild.Windows")
            {
                var source = Format.Json().Deserialize<SourceIdentity>(File.ReadAllText(Path.Combine(workspace, "FORK_SOURCE.json")));
                File.WriteAllText(Path.Combine(output, "FORK_BUILD.json"), Format.Json().Serialize(new { version = "source-" + source.commit.Substring(0, 10), commit = source.commit, dirty = true, builtUtc = DateTime.UtcNow.ToString("o") }));
            }
            var built = Format.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(output,"FORK_BUILD.json")));
            if ((string)built["commit"] != identity.commit) throw new IOException("Build identity does not match the selected source. Check the build log.");
            log("SUCCESS: " + Path.Combine(output, "openz-vk.exe") + ". The game was not launched.");
        }
    }
}

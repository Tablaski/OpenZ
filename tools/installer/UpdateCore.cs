using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace OpenZVK.Update
{
    public sealed class Chunk { public string hash, asset; public long offset; public int length, packedLength; }
    public sealed class PlayerFile { public string path, sha256; public long length; public List<Chunk> chunks = new List<Chunk>(); }
    public sealed class Pack { public string name, sha256; public long length; }
    public sealed class Manifest
    {
        public int schema = 1;
        public string version, channel, sourceBranch, commit, releaseTag, createdUtc, notes;
        public string entrypoint = "openz-vk.exe";
        public List<PlayerFile> files = new List<PlayerFile>();
        public List<Pack> packs = new List<Pack>();
    }
    public sealed class ReleaseAsset { public string name, browser_download_url, digest; public long size; }
    public sealed class Release
    {
        public string tag_name, name, body, published_at;
        public bool draft, prerelease;
        public List<ReleaseAsset> assets = new List<ReleaseAsset>();
        public ReleaseAsset[] WindowsArchives()
        {
            var parts = (assets ?? new List<ReleaseAsset>())
                .Select(asset => new { asset, match = Regex.Match(asset.name ?? "", @"^OpenZ-VK-(?<version>\d+(?:\.\d+){2})-Windows-x64-part(?<part>[1-9]\d{0,3})\.zip$") })
                .Where(item => item.match.Success)
                .OrderBy(item => Int32.Parse(item.match.Groups["part"].Value)).ToArray();
            if (parts.Length == 0 || parts.Where((item, index) =>
                item.match.Groups["part"].Value != (index + 1).ToString() ||
                item.match.Groups["version"].Value != parts[0].match.Groups["version"].Value || item.asset.size <= 0).Any())
                return new ReleaseAsset[0];
            return parts.Select(item => item.asset).ToArray();
        }
        public override string ToString()
        {
            // Release names are display text only. Keep the actual tag unchanged.
            return Regex.Replace(name ?? tag_name ?? "", @"_repair\b", " (repair)", RegexOptions.IgnoreCase);
        }
    }
    public sealed class Progress
    {
        public string message; public long done, total, downloaded, reused;
    }
    public static class Format
    {
        public const string Repository = "Tablaski/OpenZ";
        public const string ManifestName = "OpenZ-VK-update.json";
        public const string InstalledName = ".openz-vk-install.json";
        const string ArchiveInstalledName = ".openz-vk-archive-install.json";
        internal static string[] FindManagedInstallations(IEnumerable<string> candidates)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string candidate in candidates)
            {
                try
                {
                    if (String.IsNullOrWhiteSpace(candidate)) continue;
                    string path = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar);
                    if (ReadInstalled(path) != null && File.Exists(Path.Combine(path, "openz-vk.exe"))) found.Add(path);
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (NotSupportedException) { } catch (InvalidOperationException) { } catch (InvalidDataException) { }
            }
            return found.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        internal static Manifest ReadInstalled(string folder)
        {
            string path = SafePath(folder, InstalledName);
            if (File.Exists(path)) return Read(File.ReadAllText(path));
            path = SafePath(folder, ArchiveInstalledName);
            if (!File.Exists(path))
            {
                // A manually extracted Windows build has no installer record.
                string stamp = SafePath(folder, "FORK_BUILD.json");
                if (!File.Exists(stamp) || !File.Exists(SafePath(folder, "openz-vk.exe")) ||
                    !File.Exists(SafePath(folder, "UnityPlayer.dll")) ||
                    !File.Exists(SafePath(folder, "openz-vk_Data/globalgamemanagers"))) return null;
                var build = Json().Deserialize<Manifest>(File.ReadAllText(stamp));
                if (build == null || !Regex.IsMatch(build.commit ?? "", "^[a-f0-9]{40}$") ||
                    !Regex.IsMatch(build.version ?? "", @"^\d+\.\d+\.\d+$")) return null;
                return new Manifest { version = build.version, commit = build.commit };
            }
            var identity = Json().Deserialize<Manifest>(File.ReadAllText(path));
            if (identity == null || !Regex.IsMatch(identity.commit ?? "", "^[a-f0-9]{40}$") ||
                !Regex.IsMatch(identity.version ?? "", @"^\d+(?:\.\d+){2}$") ||
                (identity.channel != "stable" && identity.channel != "dev"))
                throw new InvalidDataException("Invalid installed archive identity.");
            return identity;
        }
        internal static void RecordArchiveInstall(string folder, Manifest identity)
        {
            File.WriteAllText(SafePath(folder, ArchiveInstalledName), Json().Serialize(identity), new UTF8Encoding(false));
        }
        internal static bool IsInstallRecord(string path)
        {
            return String.Equals(path, InstalledName, StringComparison.OrdinalIgnoreCase) ||
                String.Equals(path, ArchiveInstalledName, StringComparison.OrdinalIgnoreCase);
        }
        public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024, RecursionLimit = 100 }; }
        public static Manifest Read(string json) { var m = Json().Deserialize<Manifest>(json); Validate(m); return m; }
        public static string Hash(byte[] data) { using (var h = SHA256.Create()) return Hex(h.ComputeHash(data)); }
        public static string FileHash(string path) { using (var stream = File.OpenRead(path)) using (var h = SHA256.Create()) return Hex(h.ComputeHash(stream)); }
        static string Hex(byte[] hash) { return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant(); }
        public static bool IsHash(string text) { return text != null && text.Length == 64 && text.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f'); }
        public static string SafePath(string root, string relative)
        {
            if (String.IsNullOrWhiteSpace(relative) || relative.Length > 220 || relative.Contains("\\") || relative.Contains(":") || relative.StartsWith("/") || relative.Any(c => c < 32)) throw new InvalidDataException("Invalid update path.");
            foreach (string part in relative.Split('/'))
            {
                string stem = part.Split('.')[0].ToUpperInvariant();
                if (part == "." || part == ".." || part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" || System.Text.RegularExpressions.Regex.IsMatch(stem, "^(COM|LPT)[1-9]$"))
                    throw new InvalidDataException("Unsafe update filename.");
            }
            string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string target = Path.GetFullPath(Path.Combine(prefix, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Update escapes the game directory.");
            string current = Path.GetPathRoot(target);
            foreach (string part in target.Substring(current.Length).Split(Path.DirectorySeparatorChar))
            {
                current = Path.Combine(current, part);
                if ((Directory.Exists(current) || File.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Update paths cannot contain directory links: " + current);
            }
            return target;
        }
        public static void Validate(Manifest m)
        {
            if (m == null || m.schema != 1 || m.files == null || m.packs == null || m.files.Count == 0 || m.files.Count > 100000 ||
                (m.channel != "stable" && m.channel != "dev") || m.sourceBranch != (m.channel == "stable" ? "main" : "dev") ||
                String.IsNullOrWhiteSpace(m.version) || String.IsNullOrWhiteSpace(m.releaseTag) || m.commit == null || !System.Text.RegularExpressions.Regex.IsMatch(m.commit, "^[a-f0-9]{40}$") || m.entrypoint != "openz-vk.exe")
                throw new InvalidDataException("Unsupported player manifest.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var packs = new Dictionary<string, Pack>(StringComparer.Ordinal);
            foreach (var pack in m.packs)
            {
                if (String.IsNullOrEmpty(pack.name) || !System.Text.RegularExpressions.Regex.IsMatch(pack.name, "^OpenZ-VK-payload-[0-9]{3}\\.pack$") || pack.length <= 0 || pack.length >= 2000000000 || !IsHash(pack.sha256) || packs.ContainsKey(pack.name)) throw new InvalidDataException("Invalid payload asset.");
                packs.Add(pack.name, pack);
            }
            long total = 0;
            foreach (var file in m.files)
            {
                SafePath(Path.Combine(Path.GetPathRoot(Environment.CurrentDirectory), "OpenZ-VK-path-check"), file.path);
                if (!names.Add(file.path) || IsInstallRecord(file.path) || file.length < 0 || !IsHash(file.sha256) || file.chunks == null) throw new InvalidDataException("Invalid player file.");
                long sum = 0;
                foreach (var chunk in file.chunks)
                {
                    Pack pack;
                    if (chunk == null || !IsHash(chunk.hash) || chunk.length <= 0 || chunk.length > Blocks.Maximum || chunk.packedLength <= 0 || chunk.packedLength > Blocks.Maximum + 65536 || !packs.TryGetValue(chunk.asset ?? "", out pack) || chunk.offset < 0 || chunk.offset > pack.length - chunk.packedLength) throw new InvalidDataException("Invalid resource block.");
                    sum += chunk.length;
                }
                total += file.length;
                if (sum != file.length || total > 32L * 1024 * 1024 * 1024) throw new InvalidDataException("Invalid installed size.");
            }
            if (!names.Contains(m.entrypoint) || !names.Contains("FORK_BUILD.json")) throw new InvalidDataException("Incomplete player manifest.");
            foreach (var name in names)
                for (int slash = name.IndexOf('/'); slash >= 0; slash = name.IndexOf('/', slash + 1))
                    if (names.Contains(name.Substring(0, slash))) throw new InvalidDataException("Conflicting player paths.");
        }
        public static string Size(long bytes) { return bytes >= 1024 * 1024 * 1024 ? (bytes / (1024.0 * 1024 * 1024)).ToString("0.00") + " GB" : (bytes / (1024.0 * 1024)).ToString("0.0") + " MB"; }
    }
    public static class Blocks
    {
        public const int Minimum = 1024 * 1024, Maximum = 8 * 1024 * 1024;
        static readonly ulong[] Gear = MakeGear();
        static ulong[] MakeGear()
        {
            var result = new ulong[256]; ulong seed = 0x4f70656e5a564b01UL;
            unchecked { for (int i = 0; i < result.Length; i++) { seed += 0x9e3779b97f4a7c15UL; ulong z = seed; z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL; z = (z ^ (z >> 27)) * 0x94d049bb133111ebUL; result[i] = z ^ (z >> 31); } }
            return result;
        }
        // Content-defined boundaries recover unchanged resources after insertions shift file offsets.
        public static void Scan(Stream input, Action<byte[]> consume, CancellationToken cancellation)
        {
            byte[] buffer = new byte[65536], block = new byte[Maximum]; int count = 0, read; ulong state = 0;
            while ((read = input.Read(buffer, 0, buffer.Length)) != 0)
            {
                cancellation.ThrowIfCancellationRequested();
                for (int i = 0; i < read; i++)
                {
                    byte value = buffer[i]; block[count++] = value;
                    unchecked { state = (state << 1) + Gear[value]; }
                    if (count >= Minimum && ((state & 0x3fffffUL) == 0 || count == Maximum))
                    { var data = new byte[count]; Buffer.BlockCopy(block, 0, data, 0, count); consume(data); count = 0; state = 0; }
                }
            }
            if (count > 0) { var data = new byte[count]; Buffer.BlockCopy(block, 0, data, 0, count); consume(data); }
        }
        public static byte[] Inflate(byte[] packed, Chunk chunk)
        {
            var result = new byte[chunk.length];
            using (var stream = new GZipStream(new MemoryStream(packed, false), CompressionMode.Decompress))
            {
                int offset = 0, count;
                while (offset < result.Length && (count = stream.Read(result, offset, result.Length - offset)) > 0) offset += count;
                if (offset != result.Length || stream.ReadByte() != -1) throw new InvalidDataException("Unexpected expanded resource size.");
            }
            if (Format.Hash(result) != chunk.hash) throw new InvalidDataException("Resource block checksum mismatch.");
            return result;
        }
    }
    public sealed class GitHub : IDisposable
    {
        readonly HttpClient http;
        public GitHub() : this(new HttpClientHandler { AllowAutoRedirect = true }) { }
        public GitHub(HttpMessageHandler handler)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            http = new HttpClient(handler); http.Timeout = TimeSpan.FromMinutes(10);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("OpenZ-VK-Installer/1.0");
        }
        public async Task<string> Text(string url, int maximum, CancellationToken cancellation)
        {
            using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var output = new MemoryStream())
                {
                    var buffer = new byte[65536]; int count;
                    while ((count = await input.ReadAsync(buffer, 0, buffer.Length, cancellation).ConfigureAwait(false)) > 0)
                    { if (output.Length + count > maximum) throw new InvalidDataException("Update metadata is too large."); output.Write(buffer, 0, count); }
                    return Encoding.UTF8.GetString(output.ToArray());
                }
            }
        }
        public async Task<List<Release>> PublicReleases(CancellationToken cancellation)
        {
            var all = new List<Release>();
            for (int page = 1; ; page++)
            {
                var releases = await Api<List<Release>>("releases?per_page=100&page=" + page, cancellation).ConfigureAwait(false);
                all.AddRange(releases.Where(r => !r.draft));
                if (releases.Count < 100) return all;
            }
        }
        public async Task<List<Release>> Releases(string channel, CancellationToken cancellation)
        {
            return GameReleases(await PublicReleases(cancellation).ConfigureAwait(false), channel);
        }
        public static List<Release> GameReleases(List<Release> all, string channel)
        {
            return all.Where(r => !r.draft && r.prerelease == (channel == "dev") &&
                ((r.assets != null && r.assets.Any(a => a.name == Format.ManifestName)) || r.WindowsArchives().Length > 0)).ToList();
        }
        public async Task<T> Api<T>(string path, CancellationToken cancellation)
        { return Format.Json().Deserialize<T>(await Text("https://api.github.com/repos/" + Format.Repository + "/" + path, 16 * 1024 * 1024, cancellation).ConfigureAwait(false)); }
        public async Task DownloadFile(string url, string path, string sha256, Action<long, long> progress, CancellationToken cancellation, long expectedLength = 0)
        {
            if (File.Exists(path) && (expectedLength == 0 || new FileInfo(path).Length == expectedLength) &&
                (sha256 == null || Format.FileHash(path) == sha256)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string partial = path + ".partial"; long offset = File.Exists(partial) ? new FileInfo(partial).Length : 0;
            if (expectedLength > 0 && offset >= expectedLength) { File.Delete(partial); offset = 0; }
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
                using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    if (response.StatusCode != HttpStatusCode.PartialContent) offset = 0;
                    else if (response.Content.Headers.ContentRange == null || response.Content.Headers.ContentRange.From != offset) throw new InvalidDataException("Invalid resumed download range.");
                    long total = offset + (response.Content.Headers.ContentLength ?? 0);
                    using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var output = new FileStream(partial, offset > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[65536]; int read; long done = offset; DateTime nextReport = DateTime.MinValue;
                        while ((read = await input.ReadAsync(buffer, 0, buffer.Length, cancellation).ConfigureAwait(false)) > 0)
                        {
                            if (expectedLength > 0 && done + read > expectedLength) throw new InvalidDataException("Archive exceeds the published size.");
                            output.Write(buffer, 0, read); done += read;
                            if (DateTime.UtcNow >= nextReport) { progress(done, total); nextReport = DateTime.UtcNow.AddMilliseconds(250); }
                        }
                        progress(done, total);
                    }
                }
            }
            if (expectedLength > 0 && new FileInfo(partial).Length != expectedLength) throw new InvalidDataException("Incomplete archive download.");
            if (sha256 != null && Format.FileHash(partial) != sha256) { File.Delete(partial); throw new InvalidDataException("Downloaded archive checksum mismatch."); }
            if (File.Exists(path)) File.Delete(path); File.Move(partial, path);
        }
        public async Task<Manifest> Manifest(Release release, string channel, CancellationToken cancellation)
        {
            var asset = release.assets.Single(a => a.name == Format.ManifestName);
            string url = AssetUrl(release.tag_name, asset.name);
            var manifest = Format.Read(await Text(url, 32 * 1024 * 1024, cancellation).ConfigureAwait(false));
            if (manifest.channel != channel || manifest.releaseTag != release.tag_name) throw new InvalidDataException("Channel or release identity mismatch.");
            foreach (var pack in manifest.packs)
                if (!release.assets.Any(a => a.name == pack.name && a.size == pack.length)) throw new InvalidDataException("Missing update payload: " + pack.name);
            return manifest;
        }
        public static string AssetUrl(string tag, string name) { return "https://github.com/" + Format.Repository + "/releases/download/" + Uri.EscapeDataString(tag) + "/" + Uri.EscapeDataString(name); }
        public async Task<byte[]> Download(Manifest manifest, Chunk chunk, CancellationToken cancellation)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, AssetUrl(manifest.releaseTag, chunk.asset)))
            {
                request.Headers.Range = new RangeHeaderValue(chunk.offset, chunk.offset + chunk.packedLength - 1);
                using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    var range = response.Content.Headers.ContentRange;
                    if (response.StatusCode != HttpStatusCode.PartialContent || range == null || range.From != chunk.offset || range.To != chunk.offset + chunk.packedLength - 1)
                        throw new IOException("The download server did not honor a partial download. Retry later; the complete ZIPs remain available.");
                    if (response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength != chunk.packedLength) throw new InvalidDataException("Unexpected resource download length.");
                    var bytes = new byte[chunk.packedLength]; int offset = 0, count;
                    using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        while (offset < bytes.Length && (count = await input.ReadAsync(bytes, offset, bytes.Length - offset, cancellation).ConfigureAwait(false)) > 0) offset += count;
                        if (offset != bytes.Length || input.ReadByte() != -1) throw new InvalidDataException("Truncated or oversized resource download.");
                    }
                    return Blocks.Inflate(bytes, chunk);
                }
            }
        }
        public void Dispose() { http.Dispose(); }
    }
    public sealed class Installer
    {
        readonly Func<Manifest, Chunk, CancellationToken, Task<byte[]>> fetch;
        public Installer(Func<Manifest, Chunk, CancellationToken, Task<byte[]>> fetch) { this.fetch = fetch; }
        public async Task Install(Manifest manifest, string target, string seed, IProgress<Progress> report, CancellationToken cancellation)
        {
            Format.Validate(manifest);
            var preserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await ReplacePlayer(target, async (stage, work, destination) =>
            {
                await StageManifest(manifest, destination, seed, stage, work, preserved, report, cancellation).ConfigureAwait(false);
            }, cancellation, preserved).ConfigureAwait(false);
            report.Report(new Progress { message = "Installation verified.", done = 1, total = 1 });
        }

        public static bool NeedsRepair(Manifest current, string folder, CancellationToken token, Action<int> progress)
        {
            if (current.files == null || current.files.Count == 0)
                return !File.Exists(Format.SafePath(folder, "openz-vk.exe")) ||
                    !File.Exists(Format.SafePath(folder, "UnityPlayer.dll")) ||
                    !File.Exists(Format.SafePath(folder, "FORK_BUILD.json"));
            long total = current.files.Sum(file => file.length), verified = 0;
            int last = -1;
            foreach (var file in current.files)
            {
                token.ThrowIfCancellationRequested();
                string path = Format.SafePath(folder, file.path);
                if (!File.Exists(path) || new FileInfo(path).Length != file.length || Format.FileHash(path) != file.sha256)
                    return true;
                verified += file.length;
                int percent = (int)(verified * 100 / Math.Max(1L, total));
                if (percent != last && progress != null) progress(percent);
                last = percent;
            }
            return false;
        }

        public static async Task InstallArchives(GitHub github, Release release, string target, IProgress<Progress> report, CancellationToken cancellation, string expectedCommit = null)
        {
            var archives = release.WindowsArchives();
            if (archives.Length == 0) throw new InvalidDataException("This release has no Windows ZIP set.");
            await ReplacePlayer(target, async (stage, work, destination) =>
            {
                string downloadFolder = Format.SafePath(work, "archives/" + Uri.EscapeDataString(release.tag_name));
                long total = archives.Sum(asset => asset.size), downloaded = 0;
                if (new DriveInfo(Path.GetPathRoot(stage)).AvailableFreeSpace < total)
                    throw new IOException("Not enough free space for the Windows ZIPs.");
                var paths = new List<string>();
                foreach (var asset in archives)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string path = Format.SafePath(downloadFolder, asset.name);
                    string hash = asset.digest != null && asset.digest.StartsWith("sha256:", StringComparison.Ordinal)
                        ? asset.digest.Substring(7) : null;
                    if (hash != null && !Format.IsHash(hash)) throw new InvalidDataException("Invalid published ZIP checksum.");
                    string message = "Downloading ZIP " + (paths.Count + 1) + " of " + archives.Length;
                    report.Report(new Progress { message = message, done = downloaded, total = total, downloaded = downloaded });
                    if(hash == null && File.Exists(path)) File.Delete(path);
                    await github.DownloadFile(GitHub.AssetUrl(release.tag_name, asset.name), path, hash,
                        (done, length) => report.Report(new Progress { message = message, done = downloaded + done, total = total, downloaded = downloaded + done }),
                        cancellation, asset.size).ConfigureAwait(false);
                    paths.Add(path);
                    downloaded += asset.size;
                    report.Report(new Progress { message = message, done = downloaded, total = total, downloaded = downloaded });
                }

                var verifiedFiles = new List<PlayerFile>();
                var entries = new List<ZipArchiveEntry>();
                var packages = new List<ZipArchive>();
                try
                {
                    foreach (string path in paths)
                    {
                        var package = ZipFile.OpenRead(path);
                        packages.Add(package);
                        entries.AddRange(package.Entries.Where(entry => entry.Name.Length > 0));
                    }
                    long expanded = entries.Sum(entry => entry.Length), extracted = 0;
                    if (expanded > 32L * 1024 * 1024 * 1024 || new DriveInfo(Path.GetPathRoot(stage)).AvailableFreeSpace < expanded)
                        throw new IOException("Not enough space to extract the Windows game.");
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var buffer = new byte[128 * 1024];
                    var nextProgress = Stopwatch.StartNew();
                    foreach (var entry in entries)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (!names.Add(entry.FullName) || Format.IsInstallRecord(entry.FullName))
                            throw new InvalidDataException("Unexpected file in the Windows ZIP set: " + entry.FullName);
                        if (entry.FullName.Equals("OpenZ-VK-Installer.exe", StringComparison.OrdinalIgnoreCase)) continue;
                        string output = Format.SafePath(stage, entry.FullName);
                        Directory.CreateDirectory(Path.GetDirectoryName(output));
                        using (var input = entry.Open())
                        using (var file = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
                        {
                            int count;
                            while ((count = await input.ReadAsync(buffer, 0, buffer.Length, cancellation).ConfigureAwait(false)) > 0)
                            {
                                if (file.Position + count > entry.Length) throw new InvalidDataException("Invalid ZIP entry length.");
                                file.Write(buffer, 0, count);
                                if (nextProgress.ElapsedMilliseconds >= 200)
                                {
                                    report.Report(new Progress { message = "Extracting the Windows game…", done = extracted + file.Position, total = expanded, downloaded = downloaded });
                                    nextProgress.Restart();
                                }
                            }
                            if (file.Length != entry.Length) throw new InvalidDataException("Incomplete ZIP entry.");
                        }
                        verifiedFiles.Add(new PlayerFile { path = entry.FullName, length = entry.Length, sha256 = Format.FileHash(output) });
                        extracted += entry.Length;
                    }
                    if (!names.Contains("openz-vk.exe") || !names.Contains("UnityPlayer.dll") ||
                        !names.Contains("openz-vk_Data/globalgamemanagers") || !names.Contains("FORK_BUILD.json"))
                        throw new InvalidDataException("The Windows ZIP set is missing player files.");
                    var identity = Format.Json().Deserialize<Manifest>(File.ReadAllText(Format.SafePath(stage, "FORK_BUILD.json")));
                    if (identity == null || !Regex.IsMatch(identity.commit ?? "", "^[a-f0-9]{40}$") ||
                        !Regex.IsMatch(identity.version ?? "", @"^\d+(?:\.\d+){2}$") ||
                        !archives[0].name.StartsWith("OpenZ-VK-" + identity.version + "-", StringComparison.Ordinal))
                        throw new InvalidDataException("The ZIPs do not match the published game version.");
                    if (expectedCommit != null && identity.commit != expectedCommit)
                        throw new InvalidDataException("This ZIP set does not match the installed revision. Choose an update instead.");
                    identity.files = verifiedFiles;
                    identity.channel = release.prerelease ? "dev" : "stable";
                    identity.releaseTag = release.tag_name;
                    Format.RecordArchiveInstall(stage, identity);
                }
                finally { foreach (var package in packages) package.Dispose(); }
            }, cancellation).ConfigureAwait(false);
            report.Report(new Progress { message = "Installation complete.", done = 1, total = 1 });
        }

        static async Task ReplacePlayer(string target, Func<string, string, string, Task> stagePlayer, CancellationToken cancellation,
            HashSet<string> preserved = null)
        {
            target = Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar);
            if (target.Length < 3 || String.IsNullOrEmpty(Path.GetDirectoryName(target))) throw new IOException("Choose a dedicated game folder.");
            Format.SafePath(Path.GetDirectoryName(target), Path.GetFileName(target));
            foreach (var process in Process.GetProcessesByName("openz-vk"))
            {
                using (process)
                {
                    try { if (process.MainModule.FileName.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("Close OpenZ-VK and the Unit Editor before updating."); }
                    catch (System.ComponentModel.Win32Exception) { throw new IOException("Close all OpenZ-VK processes before updating."); }
                }
            }
            if (!Directory.Exists(target))
            {
                // Older installers could stop between two sibling renames.
                string legacy = Format.SafePath(Path.GetDirectoryName(target), "." + Path.GetFileName(target) + "-previous");
                if (Directory.Exists(legacy) && (File.Exists(Format.SafePath(legacy, Format.InstalledName)) || File.Exists(Format.SafePath(legacy, ".openz-vk-archive-install.json"))) && Format.ReadInstalled(legacy) != null)
                    Directory.Move(legacy, target);
            }
            Directory.CreateDirectory(target);
            string work = Format.SafePath(target, ".openz-vk-update");
            string stage = Format.SafePath(work, "staging"), backup = Format.SafePath(work, "previous");
            string journal = Format.SafePath(work, "pending.json");
            string lockPath = Format.SafePath(target, ".openz-vk-update.lock");
            using (var updateLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
                string owner = Format.SafePath(work, "OWNER.txt");
                if (Directory.Exists(work) && (!File.Exists(owner) || !String.Equals(File.ReadAllText(owner), target, StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("An unrelated update work directory already exists.");
                if (File.Exists(journal)) RollBack(target, stage, backup, journal);
                var previous = Format.ReadInstalled(target);
                if (previous == null && Directory.EnumerateFileSystemEntries(target).Any(path =>
                    path != lockPath && path != work && !IsBootstrap(Path.GetFileName(path))))
                    throw new IOException("Choose an empty folder or a complete OpenZ-VK installation.");
                Directory.CreateDirectory(work);
                File.WriteAllText(owner, target);
                if (Directory.Exists(backup)) SafeDelete(backup, work);
                if (Directory.Exists(stage)) SafeDelete(stage, work);
                Directory.CreateDirectory(stage);
                await stagePlayer(stage, work, target).ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();

                // Swap only managed files. The running installer and personal files stay in place.
                var incoming = Directory.GetFiles(stage, "*", SearchOption.AllDirectories)
                    .Select(path => path.Substring(stage.Length + 1).Replace('\\', '/')).ToArray();
                var outgoing = previous == null ? Enumerable.Empty<string>() : previous.files.Select(file => file.path);
                var paths = incoming.Concat(outgoing).Concat(new[] { Format.InstalledName, ".openz-vk-archive-install.json" })
                    .Distinct(StringComparer.OrdinalIgnoreCase).Where(path => !IsBootstrap(path) && (preserved == null || !preserved.Contains(path)))
                    .OrderBy(path => Format.IsInstallRecord(path)).ToArray();
                foreach (string path in paths) PlayerPath(target, path);
                var plan = paths.ToDictionary(path => path, path => File.Exists(Format.SafePath(stage, path)));
                string pending = Format.SafePath(work, "plan.tmp");
                File.WriteAllText(pending, Format.Json().Serialize(plan));
                File.Move(pending, journal);
                try
                {
                    foreach (var item in plan)
                    {
                        string live = PlayerPath(target, item.Key);
                        if (File.Exists(live)) MoveFile(live, Format.SafePath(backup, item.Key));
                        if (item.Value) MoveFile(Format.SafePath(stage, item.Key), live);
                    }
                    File.Delete(journal);
                }
                catch { RollBack(target, stage, backup, journal); throw; }
                SafeDelete(work, target);
            }
        }

        static bool IsBootstrap(string path)
        {
            return path.Equals("OpenZ-VK-Installer.exe", StringComparison.OrdinalIgnoreCase);
        }
        static string PlayerPath(string target, string path)
        {
            if (path.StartsWith(".openz-vk-update", StringComparison.OrdinalIgnoreCase) || IsBootstrap(path))
                throw new InvalidDataException("Reserved update path.");
            return Format.SafePath(target, path);
        }
        static void MoveFile(string source, string destination)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Move(source, destination);
        }
        static void RollBack(string target, string stage, string backup, string journal)
        {
            var plan = Format.Json().Deserialize<Dictionary<string, bool>>(File.ReadAllText(journal));
            foreach (var item in plan.Reverse())
            {
                string live = PlayerPath(target, item.Key);
                string staged = Format.SafePath(stage, item.Key), old = Format.SafePath(backup, item.Key);
                if (item.Value && !File.Exists(staged) && File.Exists(live)) MoveFile(live, staged);
                if (File.Exists(old)) MoveFile(old, live);
            }
            File.Delete(journal);
        }

        async Task StageManifest(Manifest manifest, string target, string seed, string stage, string work,
            HashSet<string> preserved, IProgress<Progress> report, CancellationToken cancellation)
        {
                string cache = Format.SafePath(work, "blocks");
                Directory.CreateDirectory(cache);
                long total = manifest.files.Sum(f => f.length), done = 0, reused = 0, downloaded = 0;
                var intact = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                long changed = total;
                foreach (var file in manifest.files)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string path = Format.SafePath(target, file.path);
                    if (!File.Exists(path) || new FileInfo(path).Length != file.length) continue;
                    report.Report(new Progress { message = "Checking installed files…", total = total });
                    if (Format.FileHash(path) == file.sha256)
                    {
                        intact.Add(file.path, path);
                        changed -= file.length;
                    }
                }
                var wanted = manifest.files.Where(f => !intact.ContainsKey(f.path)).SelectMany(f => f.chunks).GroupBy(c => c.hash).ToDictionary(g => g.Key, g => g.First());
                // Only changed files are staged. Cached blocks are counted once and existing
                // verified blocks already occupy disk space, so do not reserve their size again.
                long uncached = 0;
                foreach (var chunk in wanted.Values)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string cached = Path.Combine(cache, chunk.hash);
                    if (!File.Exists(cached) || new FileInfo(cached).Length != chunk.length || Format.FileHash(cached) != chunk.hash)
                        uncached += chunk.length;
                }
                string volume = Path.GetPathRoot(target);
                long available = new DriveInfo(volume).AvailableFreeSpace;
                long required = RequiredRepairSpace(changed, uncached);
                if (available < required)
                    throw new IOException("Not enough free space on " + volume + ". Need " + Format.Size(required) +
                        " (" + Format.Size(changed) + " to replace, " + Format.Size(uncached) +
                        " for temporary data); " + Format.Size(available) + " available. Choose a folder with enough free space.");
                var reusedHashes = new HashSet<string>();
                foreach (string source in new[] { target, seed }.Where(s => !String.IsNullOrWhiteSpace(s) && Directory.Exists(s)).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    foreach (var file in manifest.files)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (intact.ContainsKey(file.path)) continue;
                        string oldFile = Format.SafePath(source, file.path);
                        if (!File.Exists(oldFile)) continue;
                        report.Report(new Progress { message = "Checking reusable files: " + file.path, done = done, total = total, reused = reused, downloaded = downloaded });
                        using (var input = File.OpenRead(oldFile)) Blocks.Scan(input, data =>
                        {
                            string hash = Format.Hash(data); Chunk chunk;
                            if (wanted.TryGetValue(hash, out chunk) && chunk.length == data.Length)
                            {
                                string cached = Path.Combine(cache, hash);
                                if (!File.Exists(cached) || new FileInfo(cached).Length != data.Length || Format.FileHash(cached) != hash) File.WriteAllBytes(cached, data);
                                reusedHashes.Add(hash);
                            }
                        }, cancellation);
                    }
                }
                foreach (var file in manifest.files)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string verified;
                    if (intact.TryGetValue(file.path, out verified))
                    {
                        // Leave verified files in place. The transaction must neither copy
                        // nor delete them, including when removing obsolete manifest entries.
                        if (Format.FileHash(verified) != file.sha256) throw new IOException("A game file changed during verification. Close the game and retry.");
                        preserved.Add(file.path);
                        done += file.length;
                        reused += file.length;
                        report.Report(new Progress { message = "Keeping verified game files…", done = done, total = total, downloaded = downloaded, reused = reused });
                        continue;
                    }
                    string output = Format.SafePath(stage, file.path); Directory.CreateDirectory(Path.GetDirectoryName(output));
                    using (var stream = File.Create(output))
                    {
                        foreach (var chunk in file.chunks)
                        {
                            cancellation.ThrowIfCancellationRequested();
                            string cached = Path.Combine(cache, chunk.hash); byte[] data = null;
                            if (File.Exists(cached))
                            {
                                var info = new FileInfo(cached);
                                if (info.Length == chunk.length) { var bytes = File.ReadAllBytes(cached); if (Format.Hash(bytes) == chunk.hash) data = bytes; }
                            }
                            if (data == null)
                            {
                                Exception failure = null;
                                for (int attempt = 0; attempt < 3 && data == null; attempt++)
                                {
                                    try { data = await fetch(manifest, chunk, cancellation).ConfigureAwait(false); if (data.Length != chunk.length || Format.Hash(data) != chunk.hash) throw new InvalidDataException("Downloaded block verification failed."); }
                                    catch (OperationCanceledException) { throw; }
                                    catch (Exception error) { failure = error; data = null; }
                                    if (data == null && attempt < 2) await Task.Delay(500 * (attempt + 1), cancellation).ConfigureAwait(false);
                                }
                                if (data == null) throw new IOException("Could not download a verified resource block.", failure);
                                File.WriteAllBytes(cached, data); downloaded += chunk.packedLength;
                            }
                            else if (reusedHashes.Contains(chunk.hash)) reused += chunk.length;
                            stream.Write(data, 0, data.Length); done += data.Length;
                            report.Report(new Progress { message = "Installing " + file.path, done = done, total = total, downloaded = downloaded, reused = reused });
                        }
                    }
                    if (Format.FileHash(output) != file.sha256) throw new InvalidDataException("Installed file checksum mismatch: " + file.path);
                }
                File.WriteAllText(Path.Combine(stage, Format.InstalledName), Format.Json().Serialize(manifest), new UTF8Encoding(false));
        }
        internal static long RequiredRepairSpace(long changed, long uncached)
        {
            return checked(changed + uncached + Blocks.Maximum * 3L);
        }

        static void SafeDelete(string path, string parent)
        {
            string resolved = Path.GetFullPath(path), prefix = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!resolved.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || resolved == prefix.TrimEnd(Path.DirectorySeparatorChar)) throw new IOException("Invalid temporary directory.");
            foreach (var entry in Directory.EnumerateFileSystemEntries(resolved))
                if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0) throw new IOException("Cannot clean an update directory containing links.");
                else if (Directory.Exists(entry)) SafeDelete(entry, resolved); else File.Delete(entry);
            Directory.Delete(resolved);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using OpenZ.Experimental;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Replay
{
    [Serializable]
    internal sealed class ReplayNote
    {
        public long tick;
        public string text;
        public bool comment;
    }

    [Serializable]
    internal sealed class ReplayDetails
    {
        public string title;
        public bool resultsAdded;
        public List<ReplayNote> notes = new List<ReplayNote>();
        public ReplayImportKind importKind;
        public string importFile;
        public string session;
        public bool viewed;
    }

    internal enum ReplayImportKind { Recording, ReplayPackage, DebugZip }

    internal sealed class ReplayEntry
    {
        internal string Path;
        internal string BrotliDirectory;
        internal ReplayHeader Header;
        internal ReplayDetails Details;
        internal ReplayOutcome Outcome;
        internal long End, First;
        internal int Segments;
        internal bool Complete, HasPerspective;
        internal string Title => string.IsNullOrWhiteSpace(Details.title) ? Header.MapName + " - " + Mode : Details.title;
        internal string Mode => Header.Mode == ReplayMode.Solo ? "Solo Play" : Header.Mode.ToString();
        internal long Duration => Math.Max(0, End - First);
        internal string SourceLabel => Details.importKind switch
        {
            ReplayImportKind.DebugZip => "Debug ZIP",
            ReplayImportKind.ReplayPackage => "Replay package",
            _ => "OZReplay"
        };
    }

    internal static class ReplayLibrary
    {
        const int MaxDetails = 1024 * 1024;
        const int MaxIncidentImage = 16 * 1024 * 1024;

        internal sealed class PendingReport
        {
            internal string Path;
            internal DebugReport Report;
            internal bool HasReplay, HasImage, HasDashcam;

            internal bool Matches(ReplayEntry entry) => entry.Details.importKind == ReplayImportKind.DebugZip &&
                (string.Equals(Report.id, entry.Header.MatchId.ToString("N"), StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(Report.id, ReportKey(entry.Details.importFile ?? ""), StringComparison.OrdinalIgnoreCase));
        }

        internal static PendingReport[] PendingReports()
        {
            string root = DebugSession.DebugDirectory;
            if (!File.Exists(Path.Combine(root, ".review-inbox"))) return Array.Empty<PendingReport>();
            var reports = new Dictionary<Guid, PendingReport>();
            foreach (string folder in Directory.EnumerateDirectories(root).OrderByDescending(path => path, StringComparer.Ordinal))
            {
                if (!DateTime.TryParseExact(Path.GetFileName(folder), "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _)) continue;
                foreach (string path in Directory.EnumerateFiles(folder, "*.zip").OrderBy(path => path, StringComparer.Ordinal))
                {
                    try
                    {
                        using var zip = ZipFile.OpenRead(path);
                        var metadata = UniqueEntry(zip, "report.json");
                        if (metadata == null || metadata.Length > MaxDetails) continue;
                        using var buffer = new MemoryStream();
                        using (var stream = metadata.Open()) CopyBounded(stream, buffer, MaxDetails);
                        var report = JsonUtility.FromJson<DebugReport>(Encoding.UTF8.GetString(buffer.ToArray()));
                        if (report == null || !Guid.TryParseExact(report.id, "N", out var id)) continue;
                        var dashcam = UniqueEntry(zip, "dashcam.ozreplay");
                        var replay = dashcam ?? UniqueEntry(zip, "incident.ozreplay");
                        var image = UniqueEntry(zip, "incident.jpg");
                        bool hasReplay = replay != null && replay.Length > 0 && replay.Length <= ReplayArchive.MaxArchiveSize;
                        bool hasImage = image != null && image.Length > 0 && image.Length <= MaxIncidentImage;
                        if (hasReplay || hasImage)
                            reports.TryAdd(id, new PendingReport { Path = path, Report = report, HasReplay = hasReplay,
                                HasImage = hasImage, HasDashcam = dashcam != null && hasReplay });
                    }
                    catch (Exception ex) when (IsFileError(ex)) { }
                }
            }
            return reports.Values.OrderByDescending(item => item.Report.utc, StringComparer.Ordinal).ToArray();
        }

        internal static byte[] ReadIncidentImage(string path)
        {
            using var zip = ZipFile.OpenRead(path);
            var image = UniqueEntry(zip, "incident.jpg") ?? throw new InvalidDataException("This report has no incident image.");
            using var stream = image.Open();
            using var buffer = new MemoryStream();
            CopyBounded(stream, buffer, MaxIncidentImage);
            return buffer.ToArray();
        }

        internal static (string Scene, OzPortfolioMap Map, string Error) Resolve(ReplayHeader header)
        {
            if (!string.Equals(header.StateSchema, DuelReplica.SchemaHash, StringComparison.Ordinal) &&
                !string.Equals(header.StateSchema, DuelReplica.ReplaySchema(header.MapId), StringComparison.Ordinal))
                return (null, null, "This recording uses an incompatible game state format.");
            string id = header.MapId;
            if (id.Length > 80 || id.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_' && ch != '-'))
                return (null, null, "Invalid map ID.");
            var portfolio = OzPortfolioLibrary.Find(id);
            if (portfolio != null)
            {
                var biome = OzPortfolioKit.Instance ? OzPortfolioKit.Instance.For(portfolio.grid.planet) : null;
                string path = biome == null ? null : OzPortfolioKit.ScenePath(biome.template);
                if (path == null || !Application.CanStreamedLevelBeLoaded(path))
                    return (null, null, "The map template is unavailable.");
                if (header.MapHash.Length == 0 || !MatchesMap(header.MapHash, Encoding.UTF8.GetBytes(portfolio.RecordingFingerprintInput())))
                    return (null, null, "The installed custom map cannot be verified against this recording.");
                return (path, portfolio, null);
            }

            string scene = OzAiMapGallery.Definition(id)?.Scene;
            if (scene == null || !Application.CanStreamedLevelBeLoaded(scene))
                return (null, null, "The recorded map is unavailable.");
            var grid = Resources.Load<TextAsset>($"OpenZ/Maps/{id}_grid");
            if (!grid || !MatchesMap(header.MapHash, grid.bytes))
                return (null, null, "The installed map differs from the recorded map.");
            return (scene, null, null);
        }

        static bool MatchesMap(string expected, byte[] grid)
        {
            using var sha = SHA256.Create();
            return string.Equals(expected, BitConverter.ToString(sha.ComputeHash(grid)).Replace("-", ""), StringComparison.OrdinalIgnoreCase);
        }

        internal static IEnumerable<ReplayEntry> Entries()
        {
            string root = ReplayRecorder.DirectoryPath;
            if (!Directory.Exists(root)) yield break;
            var search = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                MatchCasing = MatchCasing.CaseInsensitive
            };
            string debugRoot = DebugSession.DebugDirectory;
            var archivedReports = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (Directory.Exists(debugRoot))
                    foreach (string zip in Directory.EnumerateFiles(debugRoot, "*.zip", search))
                        if (InArchivedFolder(debugRoot, zip)) archivedReports.Add(ReportKey(Path.GetFileName(zip)));
            }
            catch (Exception ex) when (IsFileError(ex)) { }

            foreach (string path in Directory.EnumerateFiles(root, "*", search).Where(path =>
                path.EndsWith(".ozreplay", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ozreplay.partial", StringComparison.OrdinalIgnoreCase)))
            {
                if (InArchivedFolder(root, path)) continue;
                ReplayEntry entry;
                try { entry = ReadEntry(path); }
                catch (Exception ex) when (IsFileError(ex)) { continue; }
                if (entry.Details.importKind == ReplayImportKind.DebugZip && !string.IsNullOrEmpty(entry.Details.importFile) &&
                    archivedReports.Contains(ReportKey(entry.Details.importFile))) continue;
                yield return entry;
            }
        }

        static bool InArchivedFolder(string root, string path)
        {
            string directory = Path.GetDirectoryName(Path.GetRelativePath(root, path));
            while (!string.IsNullOrEmpty(directory))
            {
                string name = Path.GetFileName(directory);
                if (name.Equals("fixed", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("denied", StringComparison.OrdinalIgnoreCase)) return true;
                directory = Path.GetDirectoryName(directory);
            }
            return false;
        }

        static string ReportKey(string file)
        {
            // The local filename includes a timestamp. Google Drive stores the same report under its ID alone.
            string stem = Path.GetFileNameWithoutExtension(file);
            if (stem.StartsWith("debug-", StringComparison.OrdinalIgnoreCase) &&
                Guid.TryParseExact(stem.Substring(stem.LastIndexOf('-') + 1), "N", out var id)) return id.ToString("N");
            return file;
        }

        static ReplayEntry ReadEntry(string path)
        {
            string brotliDirectory = ReplayRecorder.BrotliDirectory;
            using var timeline = new ReplayTimeline(path, path.EndsWith(".partial", StringComparison.OrdinalIgnoreCase),
                brotliDirectory);
            var opening = timeline.Read(0);
            string details = path + ".json";
            using var metadata = File.Exists(details) ? File.OpenRead(details) : null;
            return new ReplayEntry
            {
                Path = path, BrotliDirectory = brotliDirectory,
                Header = timeline.Archive.Header, Outcome = timeline.Archive.Outcome,
                Complete = timeline.Archive.Complete, End = timeline.EndTick, First = timeline.FirstTick,
                HasPerspective = (opening.Perspective != null || opening.Presentation.Count > 0) &&
                    timeline.Archive.Header.Seat > 0,
                Segments = timeline.Segments.Count, Details = metadata == null ? new ReplayDetails() : ReadDetails(metadata)
            };
        }

        internal static void Save(ReplayEntry entry)
        {
            string destination = entry.Path + ".json";
            string temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonUtility.ToJson(entry.Details), Encoding.UTF8);
                if (new FileInfo(temp).Length > MaxDetails) throw new InvalidDataException("Replay notes are too large.");
                if (File.Exists(destination)) File.Replace(temp, destination, null);
                else File.Move(temp, destination);
            }
            finally { File.Delete(temp); }
        }

        static ReplayDetails ReadDetails(Stream source)
        {
            using var memory = new MemoryStream();
            CopyBounded(source, memory, MaxDetails);
            ReplayDetails details = JsonUtility.FromJson<ReplayDetails>(Encoding.UTF8.GetString(memory.ToArray()).TrimStart('\uFEFF'));
            if (details == null || details.title?.Length > 80 || details.notes == null || details.notes.Count > 1000 ||
                details.notes.Any(note => note == null || note.tick < 0 || note.tick > 100000000000L || string.IsNullOrWhiteSpace(note.text) || note.text.Length > 400))
                throw new InvalidDataException("Invalid replay notes.");
            return details;
        }

        internal static void Export(ReplayEntry entry, string destination)
        {
            if (!entry.Complete) throw new InvalidDataException("Only complete recordings can be exported.");
            if (!destination.EndsWith(".ozreplay", StringComparison.OrdinalIgnoreCase)) destination += ".ozreplay";
            string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew))
                using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
                {
                    using var archive = ReplayArchive.OpenRead(entry.Path);
                    using (var output = zip.CreateEntry("recording.ozreplay", System.IO.Compression.CompressionLevel.NoCompression).Open())
                        archive.CopyTo(output);
                    using var writer = new StreamWriter(zip.CreateEntry("details.json").Open(), new UTF8Encoding(false));
                    writer.Write(JsonUtility.ToJson(new ReplayDetails { title = entry.Details.title, session = entry.Details.session,
                        resultsAdded = entry.Details.resultsAdded, notes = entry.Details.notes }));
                }
                File.Move(temporary, destination);
            }
            finally { File.Delete(temporary); }
        }

        internal static Guid Import(string source, string brotliDirectory)
        {
            Directory.CreateDirectory(ReplayRecorder.DirectoryPath);
            string staging = Path.Combine(ReplayRecorder.DirectoryPath, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using var input = ReplayArchive.OpenRead(source);
                using var signature = new BinaryReader(input, Encoding.UTF8, true);
                bool package = signature.ReadInt32() == 0x04034b50;
                input.Position = 0;
                var details = new ReplayDetails();
                using (var output = new FileStream(staging, FileMode.CreateNew))
                {
                    if (package)
                    {
                        using var zip = new ZipArchive(input, ZipArchiveMode.Read, true);
                        var report = UniqueEntry(zip, "report.json");
                        if (report != null)
                        {
                            var replay = UniqueEntry(zip, "dashcam.ozreplay") ?? UniqueEntry(zip, "incident.ozreplay");
                            if (replay == null) throw new InvalidDataException("This debug ZIP has no embedded replay. Use the host's report.");
                            CopyReplay(replay, output);
                            details.importKind = ReplayImportKind.DebugZip;
                        }
                        else
                        {
                            var recording = UniqueEntry(zip, "recording.ozreplay");
                            var metadata = UniqueEntry(zip, "details.json");
                            if (recording == null || metadata == null || zip.Entries.Count != 2)
                                throw new InvalidDataException("Invalid replay package.");
                            CopyReplay(recording, output);
                            using Stream notes = metadata.Open();
                            details = ReadDetails(notes);
                            details.importKind = ReplayImportKind.ReplayPackage;
                        }
                    }
                    else CopyBounded(input, output, ReplayArchive.MaxArchiveSize);
                }
                details.importFile = Path.GetFileName(source);
                details.viewed = false;
                Guid id;
                using (var timeline = new ReplayTimeline(staging, false, brotliDirectory))
                {
                    timeline.Validate();
                    id = timeline.Archive.Header.MatchId;
                }
                string destination = Path.Combine(ReplayRecorder.DirectoryPath, id.ToString("N") + ".ozreplay");
                if (File.Exists(destination)) throw new InvalidDataException("This recording is already in your library.");
                File.Move(staging, destination);
                try { Save(new ReplayEntry { Path = destination, Details = details }); }
                catch { File.Delete(destination); throw; }
                return id;
            }
            finally { File.Delete(staging); }
        }

        static ZipArchiveEntry UniqueEntry(ZipArchive zip, string name)
        {
            ZipArchiveEntry found = null;
            foreach (var entry in zip.Entries)
                if (string.Equals(entry.FullName, name, StringComparison.Ordinal))
                {
                    if (found != null) throw new InvalidDataException("Duplicate entry in replay ZIP.");
                    found = entry;
                }
            return found;
        }

        static void CopyReplay(ZipArchiveEntry entry, Stream destination)
        {
            if (entry.Length <= 0 || entry.Length > ReplayArchive.MaxArchiveSize)
                throw new InvalidDataException("Invalid embedded replay size.");
            using var recording = entry.Open();
            CopyBounded(recording, destination, ReplayArchive.MaxArchiveSize);
        }

        static void CopyBounded(Stream source, Stream destination, long limit)
        {
            var buffer = new byte[65536];
            int count;
            long total = 0;
            while ((count = source.Read(buffer, 0, buffer.Length)) != 0)
            {
                if ((total += count) > limit) throw new InvalidDataException("Replay file exceeds the size limit.");
                destination.Write(buffer, 0, count);
            }
        }

        internal static bool IsFileError(Exception ex) =>
            ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException ||
            ex is InvalidOperationException || ex is NotSupportedException || ex is FormatException || ex is OverflowException;
    }
}

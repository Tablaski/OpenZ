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

    internal enum ReplayImportKind { Recording, ReplayPackage, LegacyDebugZip = 2 }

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
    }

    internal static class ReplayLibrary
    {
        const int MaxDetails = 1024 * 1024;

        internal static (string Scene, OzPortfolioMap Map, string Error) Resolve(ReplayHeader header)
        {
            if (!string.Equals(header.StateSchema, DuelReplica.SchemaHash, StringComparison.Ordinal) &&
                !string.Equals(header.StateSchema, DuelReplica.ReplaySchema(header.MapId), StringComparison.Ordinal) &&
                !DuelReplica.LegacyReplay.Matches(header.StateSchema, header.MapId))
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
                if (!MatchesMap(header.MapHash, Encoding.UTF8.GetBytes(portfolio.RecordingFingerprintInput())))
                {
                    portfolio = portfolio.OriginalRecordingLayout();
                    if (!MatchesMap(header.MapHash, Encoding.UTF8.GetBytes(portfolio.RecordingFingerprintInput())))
                        return (null, null, "The installed custom map cannot be verified against this recording.");
                }
                return (path, portfolio, null);
            }

            string scene = OzAiMapGallery.Definition(id)?.Scene;
            // Retired conversions have no lobby entry but keep their scene and grid.
            if (scene == null && (id is "SM18F" or "SM19F" or "SM20F" ||
                id.Length == 4 && id.StartsWith("SM", StringComparison.Ordinal) &&
                char.IsDigit(id[2]) && char.IsDigit(id[3])))
                scene = id + "_Converted";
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
            foreach (string path in Directory.EnumerateFiles(root, "*", search).Where(path =>
                path.EndsWith(".ozreplay", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ozreplay.partial", StringComparison.OrdinalIgnoreCase)))
            {
                if (InArchivedFolder(root, path)) continue;
                ReplayEntry entry;
                try { entry = ReadEntry(path); }
                catch (Exception ex) when (IsFileError(ex)) { continue; }
                if (entry.Details.importKind == ReplayImportKind.LegacyDebugZip) continue;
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
                        var recording = UniqueEntry(zip, "recording.ozreplay");
                        var metadata = UniqueEntry(zip, "details.json");
                        if (recording == null || metadata == null || zip.Entries.Count != 2)
                            throw new InvalidDataException("Invalid replay package.");
                        CopyReplay(recording, output);
                        using Stream notes = metadata.Open();
                        details = ReadDetails(notes);
                        details.importKind = ReplayImportKind.ReplayPackage;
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

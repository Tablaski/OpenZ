using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OpenZ.Replay
{
    [Serializable]
    internal sealed class AnalysisNotes
    {
        [Serializable] internal sealed class Area
        {
            public int x, y, w, h;
            internal bool Within(int width, int height) =>
                x >= 0 && y >= 0 && w > 0 && h > 0 && x <= width - w && y <= height - h;
        }

        [Serializable] internal sealed class Comment
        {
            public double seconds;
            public string text;
            public int[] unitIds;
            public Area[] areas;
            internal bool Marked => unitIds?.Length > 0 || areas?.Length > 0;

            internal bool ValidHighlights(AnalysisRecording match)
            {
                if (areas != null && Array.Exists(areas, a => a == null || !a.Within(match.Map.width * 16, match.Map.height * 16)))
                    return false;
                if (unitIds == null || unitIds.Length == 0) return true;
                int lo = 0, hi = match.Frames.Length - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (match.Frames[mid].gameTime < seconds) lo = mid + 1;
                    else hi = mid;
                }
                var objects = match.Frames[lo].objects;
                return Array.TrueForAll(unitIds, id => id >= 0 && Array.Exists(objects, u => u.id == id && !u.destroyed));
            }
        }
        public int schema;
        public string replayId, provider, model, summary;
        public Comment[] comments;
        internal string Identity => provider + " / " + model;

        internal static string FileFor(string folder, string id)
        {
            if (!Guid.TryParseExact(id, "N", out var guid)) throw new InvalidDataException("Invalid match ID.");
            return Path.Combine(folder, guid.ToString("N") + ".comments.json");
        }

        internal static AnalysisNotes Parse(string json)
        {
            if (json.Length > 2097152) throw new InvalidDataException("Commentary exceeds 2 MiB.");
            var notes = JsonUtility.FromJson<AnalysisNotes>(json);
            if (notes == null || notes.schema is not (1 or 2) || !Guid.TryParseExact(notes.replayId, "N", out var id) ||
                !Valid(notes.provider, 64) || !Valid(notes.model, 100) || !Valid(notes.summary, 8000) ||
                notes.comments == null || notes.comments.Length == 0 || notes.comments.Length > 2000 ||
                notes.comments.Any(n => n == null || !Valid(n.text, 160) || double.IsNaN(n.seconds) ||
                    double.IsInfinity(n.seconds) || n.seconds < 0))
                throw new InvalidDataException("Invalid commentary. Check schema, match ID, model and comments.");
            if (notes.schema == 2 && notes.comments.Any(n => !n.Marked))
                throw new InvalidDataException("Each review comment needs a unit or area highlight.");
            notes.replayId = id.ToString("N");
            notes.comments = notes.comments.OrderBy(n => n.seconds).ToArray();
            return notes;
        }

        static bool Valid(string value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max &&
            !value.Contains("<") && !value.Contains(">");

        internal void Validate(AnalysisRecording match)
        {
            if (!string.Equals(replayId, match.Info.id, StringComparison.OrdinalIgnoreCase) ||
                comments.Last().seconds > match.Frames.Last().gameTime + .005 ||
                comments.First().seconds < match.Frames.First().gameTime - .005)
                throw new InvalidDataException("Commentary does not match this recording or its time range.");
            if (comments.Any(n => !n.ValidHighlights(match)))
                throw new InvalidDataException("Check the highlighted unit IDs at each timestamp and the area boundaries.");
        }

        internal static AnalysisNotes Read(string path)
        {
            if (new FileInfo(path).Length > 2097152) throw new InvalidDataException("Commentary exceeds 2 MiB.");
            return Parse(File.ReadAllText(path));
        }

        internal void Save(string folder)
        {
            Directory.CreateDirectory(folder);
            string path = FileFor(folder, replayId);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".partial";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(this));
                if (File.Exists(path)) File.Replace(temporary, path, path + ".previous");
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}

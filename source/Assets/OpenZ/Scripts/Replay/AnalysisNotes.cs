using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OpenZ.Replay
{
    [Serializable]
    internal sealed class AnalysisNotes
    {
        [Serializable] internal sealed class Comment { public double seconds; public string text; }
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
            if (notes == null || notes.schema != 1 || !Guid.TryParseExact(notes.replayId, "N", out var id) ||
                !Valid(notes.provider, 64) || !Valid(notes.model, 100) || !Valid(notes.summary, 8000) ||
                notes.comments == null || notes.comments.Length == 0 || notes.comments.Length > 2000 ||
                notes.comments.Any(n => n == null || !Valid(n.text, 160) || double.IsNaN(n.seconds) ||
                    double.IsInfinity(n.seconds) || n.seconds < 0))
                throw new InvalidDataException("Invalid commentary. Check schema, match ID, model and comments.");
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

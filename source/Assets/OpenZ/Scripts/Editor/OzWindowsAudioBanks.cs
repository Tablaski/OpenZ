using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
#endif

namespace OpenZ.Multiplayer.Editor
{
#if UNITY_EDITOR
    public sealed class OzWindowsAudioBankBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 9000;
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64 || Environment.GetEnvironmentVariable("OPENZ_LEGACY_RESOURCE_BANKS") == "1") return;
            string player = report.summary.outputPath;
            string data = Path.Combine(Path.GetDirectoryName(player), Path.GetFileNameWithoutExtension(player) + "_Data");
            UnityEngine.Debug.Log("[OpenZ Audio] Repacked streamed clips: " + OzWindowsAudioBanks.Prepare(data));
        }
    }
#endif

    public static class OzWindowsAudioBanks
    {
        const long BankLimit = 1L << 30;
        const string Original = "resources.resource";
        sealed class Clip
        {
            public long PathPosition, Offset, Size, BankOffset;
        }

        static string Digest(Stream stream)
        {
            stream.Position = 0;
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        static void WriteBank(string directory, FileStream source, List<Clip> clips, BinaryWriter index)
        {
            string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                string hash;
                using (var bank = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite))
                {
                    var buffer = new byte[65536];
                    foreach (var clip in clips)
                    {
                        source.Position = clip.Offset;
                        clip.BankOffset = bank.Position;
                        long remaining = clip.Size;
                        while (remaining > 0)
                        {
                            int n = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                            if (n == 0) throw new EndOfStreamException();
                            if (remaining == clip.Size && (n < 4 || Encoding.ASCII.GetString(buffer, 0, 4) != "FSB5"))
                                throw new InvalidDataException("Missing FSB5 audio data.");
                            bank.Write(buffer, 0, n);
                            remaining -= n;
                        }
                    }
                    bank.Flush(true);
                    hash = Digest(bank);
                }
                // Same byte length as resources.resource keeps all serialized object offsets intact.
                string name = hash.Substring(0, 9) + ".resource";
                string dest = Path.Combine(directory, name);
                if (File.Exists(dest))
                {
                    using (var existing = File.OpenRead(dest))
                        if (Digest(existing) != hash) throw new InvalidDataException("Audio bank name collision.");
                }
                else File.Move(temp, dest);
                foreach (var clip in clips)
                {
                    index.BaseStream.Position = clip.PathPosition;
                    index.Write(Encoding.ASCII.GetBytes(name));
                    index.BaseStream.Position = (index.BaseStream.Position + 3) & ~3L;
                    index.Write(clip.BankOffset);
                }
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static int Prepare(string directory)
        {
            string stream = Path.Combine(directory, Original);
            if (!File.Exists(stream) || new FileInfo(stream).Length <= BankLimit) return 0;
            string index = Path.Combine(directory, "resources.assets");
            string temp = index + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                List<Clip> clips;
                clips = WindowsResourceBanks.AudioSlices(index, new FileInfo(stream).Length).Select(s => new Clip
                { PathPosition = s.Name, Offset = s.Offset, Size = s.Size }).ToList();
                if (clips.Count == 0) return 0;
                File.Copy(index, temp);
                using (var source = File.OpenRead(stream))
                using (var writer = new BinaryWriter(File.OpenWrite(temp)))
                {
                    var group = new List<Clip>();
                    long bytes = 0;
                    foreach (var clip in clips.OrderBy(c => c.Offset))
                    {
                        if (bytes + clip.Size > BankLimit)
                        {
                            WriteBank(directory, source, group, writer);
                            group.Clear();
                            bytes = 0;
                        }
                        group.Add(clip);
                        bytes += clip.Size;
                    }
                    WriteBank(directory, source, group, writer);
                    writer.Flush();
                }
                File.Replace(temp, index, null);
                return clips.Count;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}

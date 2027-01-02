// Keep each streamed Unity object in one file so Windows ZIP extraction is sufficient.
// Only the Windows player output is changed. Unity's incremental staging can use hard links.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OpenZ.Multiplayer.Editor
{
    internal static class WindowsResourceBanks
    {
        const string Graphics = "resources.assets.resS";
        const string Media = "resources.resource";
        const long Target = 128L << 20;
        const long ZipLimit = 2113929216;
        internal struct Slice
        {
            public int Name, Position;
            public long Offset, Size;
        }

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException("Windows resource banks: " + detail);
        }

        static long Big(BinaryReader input, int bytes)
        {
            long value = 0;
            while (bytes-- > 0) value = checked(value * 256 + input.ReadByte());
            return value;
        }

        // Unity 6, serialized format 22, Windows, stripped type trees. Validate the
        // owning class, field alignment and full stream extent before changing any path.
        internal static List<Slice> AudioSlices(string index, long length) => ReadSlices(File.ReadAllBytes(index), Media, length, audioOnly: true);

        static List<Slice> ReadSlices(byte[] table, string name, long length, bool audioOnly = false)
        {
            bool media = name == Media;
            var slices = new List<Slice>();
            using var stream = new MemoryStream(table, false);
            using var r = new BinaryReader(stream);
            stream.Position = 8;
            Require(Big(r, 4) == 22 && BitConverter.IsLittleEndian, "unexpected format");
            stream.Position = 16;
            Require(r.ReadByte() == 0, "unexpected byte order");
            stream.Position = 20;
            long metadata = Big(r, 4), total = Big(r, 8), data = Big(r, 8);
            Require(total == table.Length && metadata > 0 && data >= metadata + 48 && data < total, "header");
            stream.Position = 48;
            while (r.ReadByte() != 0) Require(stream.Position < 140, "engine version");
            Require(r.ReadInt32() == 19 && !r.ReadBoolean(), "unexpected platform or type trees");
            int count = r.ReadInt32();
            Require(count > 0 && count <= 2048, "type count");
            var classes = new int[count];
            for (int i = 0; i < count; ++i)
            {
                classes[i] = r.ReadInt32();
                stream.Position += 19 + (classes[i] == 114 ? 16 : 0);
            }
            int objects = r.ReadInt32();
            long entry = (stream.Position + 3) & ~3L;
            Require(objects > 0 && entry + 24L * objects <= data, "object count");
            byte[] pattern = Encoding.ASCII.GetBytes(name);
            for (int n = 0; n < objects; ++n, entry += 24)
            {
                stream.Position = entry + 8;
                long start = checked(data + r.ReadInt64());
                long end = checked(start + r.ReadUInt32());
                int type = r.ReadInt32();
                Require(start >= data && end <= total && type >= 0 && type < classes.Length, "object bounds");
                int kind = classes[type];
                if (audioOnly && kind != 83) continue;
                if (media ? kind != 83 && kind != 329 : kind != 28 && kind != 43 && kind != 89 && kind != 187)
                    continue;
                // The path is near the end of AudioClip, VideoClip, Texture2D,
                // Mesh, Cubemap and Texture2DArray objects. Ignore embedded payloads.
                for (int p = (int)start + 4; p <= end - pattern.Length; p += 4)
                {
                    if (table[p] != pattern[0] || BitConverter.ToInt32(table, p - 4) != pattern.Length ||
                        !new ReadOnlySpan<byte>(table, p, pattern.Length).SequenceEqual(pattern)) continue;
                    int after = (p + pattern.Length + 3) & ~3;
                    int position = media ? after : p - 16;
                    int tail = (int)end - after;
                    Require(position >= start && (media ? tail == (kind == 83 ? 20 : 18) :
                        kind == 43 ? tail >= 16 && (tail - 16) % 12 == 0 : tail == (kind == 89 ? 76 : 0)),
                        "unrecognized stream layout, class " + kind);
                    long offset = BitConverter.ToInt64(table, position);
                    long bytes = media ? BitConverter.ToInt64(table, position + 8) : BitConverter.ToUInt32(table, position + 8);
                    Require(bytes > 0 && bytes < ZipLimit && offset >= 0 && offset <= length - bytes, "stream bounds");
                    slices.Add(new Slice { Name = p, Position = position, Offset = offset, Size = bytes });
                }
            }
            slices.Sort((a, b) => a.Offset.CompareTo(b.Offset));
            if (audioOnly) return slices;
            long cursor = 0;
            foreach (var slice in slices)
            {
                Require(slice.Offset >= cursor && slice.Offset - cursor < 16, "overlap or unaccounted data in " + name);
                cursor = slice.Offset + slice.Size;
            }
            Require(cursor == length && slices.Count > 0, "incomplete stream " + name);
            return slices;
        }

        static void Split(string folder, string name, byte[] table, List<string> created)
        {
            using var source = File.OpenRead(Path.Combine(folder, name));
            var slices = ReadSlices(table, name, source.Length);
            var buffer = new byte[1 << 20];
            int index = 0, bank = 0;
            while (index < slices.Count)
            {
                long first = slices[index].Offset;
                Require(first == source.Position && first % 16 == 0 && ++bank <= 999, "bank boundary");
                string leaf = "ozbank" + bank.ToString("D3", System.Globalization.CultureInfo.InvariantCulture) + name.Substring(9);
                Require(leaf.Length == name.Length, "bank name");
                string path = Path.Combine(folder, leaf);
                using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                created.Add(path);
                do
                {
                    var slice = slices[index++];
                    Encoding.ASCII.GetBytes(leaf).CopyTo(table, slice.Name);
                    BitConverter.GetBytes(slice.Offset - first).CopyTo(table, slice.Position);
                } while (index < slices.Count && slices[index].Offset + slices[index].Size - first <= Target);
                long end = index == slices.Count ? source.Length : slices[index].Offset;
                Require(end - first < ZipLimit, "bank too large");
                while (source.Position < end)
                {
                    int n = source.Read(buffer, 0, (int)Math.Min(end - source.Position, buffer.Length));
                    if (n == 0) throw new EndOfStreamException(name);
                    output.Write(buffer, 0, n);
                }
                output.Flush(true);
            }
        }

        public static void Pack(string folder)
        {
            string path = Path.Combine(folder, "resources.assets");
            string next = path + ".ozbanktmp";
            var created = new List<string>();
            var originals = new List<string>();
            byte[] table = null;
            try
            {
                foreach (string name in new[] { Graphics, Media })
                {
                    var file = new FileInfo(Path.Combine(folder, name));
                    if (!file.Exists || file.Length < ZipLimit) continue;
                    if (table == null) table = File.ReadAllBytes(path);
                    Split(folder, name, table, created);
                    originals.Add(file.FullName);
                }
                if (table == null) return;
                using (var output = new FileStream(next, FileMode.CreateNew, FileAccess.Write))
                {
                    created.Add(next);
                    output.Write(table, 0, table.Length);
                    output.Flush(true);
                }
                File.Replace(next, path, null);
            }
            catch
            {
                foreach (var bank in created) File.Delete(bank);
                throw;
            }
            foreach (var file in originals) File.Delete(file);
        }
    }
}

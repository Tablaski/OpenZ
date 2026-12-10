using System;
using System.IO;

namespace OpenZ.Replay
{
    // Repack the replay's existing state delta. The playback schema and multiplayer codec stay independent of storage.
    internal static class ReplayCompactPayload
    {
        const int MinPayload = sizeof(int) + 25 + sizeof(ushort);

        internal static void Encode(byte[] payload, BinaryWriter output)
        {
            using var input = new BinaryReader(new MemoryStream(payload, false));
            int stateLength = input.ReadInt32();
            if (stateLength < 25 || stateLength > payload.Length - sizeof(int) - sizeof(ushort))
                throw new InvalidDataException("Invalid replay state length.");
            long sequence = input.ReadInt64(), baseline = input.ReadInt64();
            if (sequence <= 0 || baseline < 0 || baseline >= sequence)
                throw new InvalidDataException("Invalid replay state sequence.");
            WriteUnsigned(output, (ulong)sequence);
            WriteUnsigned(output, (ulong)(sequence - baseline));
            output.Write(input.ReadByte());
            EncodeRecords(input, output, payload, true);
            EncodeRecords(input, output, payload, false);
            int position = (int)input.BaseStream.Position;
            if (position != sizeof(int) + stateLength)
                throw new InvalidDataException("Invalid replay state length.");
            output.Write(payload, position, payload.Length - position);
        }

        static void EncodeRecords(BinaryReader input, BinaryWriter output, byte[] payload, bool includeValues)
        {
            int count = input.ReadInt32();
            if (count < 0 || count > (payload.Length - input.BaseStream.Position) / (includeValues ? 8 : 4))
                throw new InvalidDataException("Invalid replay record count.");
            WriteUnsigned(output, (uint)count);
            int previous = 0;
            for (int i = 0; i < count; i++)
            {
                int id = input.ReadInt32();
                long difference = (long)id - previous;
                WriteUnsigned(output, (ulong)((difference << 1) ^ (difference >> 63)));
                previous = id;
                if (!includeValues) continue;
                int length = input.ReadInt32();
                int position = (int)input.BaseStream.Position;
                if (length < 0 || length > payload.Length - position)
                    throw new InvalidDataException("Invalid replay record length.");
                WriteUnsigned(output, (uint)length);
                output.Write(payload, position, length);
                input.BaseStream.Position += length;
            }
        }

        internal static byte[] Decode(byte[] chunk, int offset, int length, int rawLength)
        {
            if (rawLength < MinPayload || rawLength > ReplayArchive.MaxPayload || rawLength > 4L * length + MinPayload)
                throw new InvalidDataException("Invalid replay frame length.");
            using var input = new BinaryReader(new MemoryStream(chunk, offset, length, false));
            var payload = new byte[rawLength];
            using var output = new BinaryWriter(new MemoryStream(payload, true));
            long sequence = (long)ReadUnsigned(input, long.MaxValue);
            long difference = (long)ReadUnsigned(input, (ulong)sequence);
            if (difference == 0) throw new InvalidDataException("Invalid replay state sequence.");
            output.Write(0); // Patched once the state records have been decoded.
            output.Write(sequence);
            output.Write(sequence - difference);
            output.Write(input.ReadByte());
            DecodeRecords(input, output, chunk, offset, true);
            DecodeRecords(input, output, chunk, offset, false);
            int stateEnd = (int)output.BaseStream.Position;
            int inputPosition = (int)input.BaseStream.Position;
            int trailing = length - inputPosition;
            if (trailing < sizeof(ushort) || rawLength - stateEnd != trailing)
                throw new InvalidDataException("Invalid replay frame length.");
            output.Write(chunk, offset + inputPosition, trailing);
            output.BaseStream.Position = 0;
            output.Write(stateEnd - sizeof(int));
            return payload;
        }

        static void DecodeRecords(BinaryReader input, BinaryWriter output, byte[] chunk, int offset, bool includeValues)
        {
            var source = input.BaseStream;
            var target = output.BaseStream;
            if (target.Length - target.Position < sizeof(int))
                throw new InvalidDataException("Invalid replay record count.");
            long limit = Math.Min((target.Length - target.Position - sizeof(int)) / (includeValues ? 8 : 4),
                (source.Length - source.Position) / (includeValues ? 2 : 1));
            int count = (int)ReadUnsigned(input, (ulong)limit);
            output.Write(count);
            long id = 0;
            for (int i = 0; i < count; i++)
            {
                ulong encoded = ReadUnsigned(input, 2UL * uint.MaxValue);
                id += (long)(encoded >> 1) ^ -((long)encoded & 1);
                if (id < 0 || id > int.MaxValue || target.Length - target.Position < (includeValues ? 8 : 4))
                    throw new InvalidDataException("Invalid replay record.");
                output.Write((int)id);
                if (!includeValues) continue;
                int length = (int)ReadUnsigned(input, (ulong)Math.Min(source.Length - source.Position,
                    target.Length - target.Position - sizeof(int)));
                if (length > source.Length - source.Position)
                    throw new InvalidDataException("Invalid replay record length.");
                output.Write(length);
                output.Write(chunk, offset + (int)source.Position, length);
                source.Position += length;
            }
        }

        internal static void WriteUnsigned(BinaryWriter output, ulong value)
        {
            while (value >= 128)
            {
                output.Write((byte)(value | 128));
                value >>= 7;
            }
            output.Write((byte)value);
        }

        internal static ulong ReadUnsigned(BinaryReader input, ulong limit)
        {
            ulong result = 0;
            for (int shift = 0; shift < 63; shift += 7)
            {
                byte next = input.ReadByte();
                result |= (ulong)(next & 127) << shift;
                if (next >= 128) continue;
                if (result <= limit) return result;
                break;
            }
            throw new InvalidDataException("Invalid replay integer.");
        }
    }
}

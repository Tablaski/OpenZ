using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Replay
{
    internal sealed class AnalysisRecording
    {
        internal string Rules;
        internal const string Instructions = @"Decompress using Python brotli.decompress. Binary little endian. Expect ASCII OZDM then byte 1. Read blocks: u8 kind, i32 byte length, exactly that many bytes. 4 map JSON, 5 rules, 6 dynamics, 7 metadata, 3 tactical groups. 8 final i32 frame count. Concatenate all type 1 payloads in order. Type 9 is an event block.

U = unsigned base-128 varint, low groups first, continuation bit 7. S = (U >> 1) XOR -(U & 1) using one U. Boolean is a byte. String is U length in bytes then UTF-8. Persistent tables texts=[None] and routes=[None,[]]. Text reference: U index, if equal to table size read and append one string. Route reference likewise, new route = U count then S coordinates, each added to the coordinate two places earlier (initial zero).

Timeline: start tick=0. Per frame add U to tick, read gameTime f64, U removal count followed by S IDs, U change count. Start id=0 per frame. Each change adds S to id then reads U mask. Inherit absent fields. Bits 0..17 in order: x delta S, y delta S, owner S, hp S, maxHp S, target S, goalX delta S, goalY delta S, heldBy S, replans S, heading f32, type text reference, order text reference, wait text reference, reason text reference, mobile bool, destroyed bool, route reference. Delta base zero for new objects. Finally bool, if true replace territory owners with U count then S values. Check exact end. Team 0 neutral, 1 red, 2 blue, 3 green, 4 yellow, 5 purple, 6 teal, 7 white, 8 black. Tiles are 16 pixels.

Each type 9 block starts with i32 entry count, tick initially 0. Per entry add S to tick, read unit S, category string, bool and if true message string, S event count (-1 absent). Each event: six S (type, object, other, x, y, radius), value f32, end f64, flags byte. Types 12,13,19,20,21 = flag captured, unit built, fort entered, team eliminated, game over. Capture value=new team, radius=old team. Game over value=winner or -1. Map ticks to frame times.";

        const uint AllFields = (1u << 18) - 1;
        BinaryReader reader;
        readonly List<string> texts = new() { null };
        readonly List<int[]> routes = new() { null, Array.Empty<int>() };
        [Serializable] sealed class GroupBatch { public GroupSnapshot[] frames; }
        [Serializable] sealed class GroupSnapshot { public long tick; public AiDecisionGroup[] groups; }
        readonly List<GroupSnapshot> groupChanges = new();
        internal readonly List<(long tick, int source, int x, int y, bool impact)> Shots = new();
        internal DebugFrame[] Frames;
        internal ZMapData Map;
        internal DebugReport Info;
        internal readonly List<(long tick, string text, int unit)> Events = new();

        internal static void SaveLabel(string path, string map, string mode, string utc)
        {
            try
            {
                string label = $"{map}  /  {mode}  /  {utc} UTC";
                File.WriteAllText(path + ".label", label.Replace("<", "").Replace(">", "").Replace("\n", " ").Replace("\r", " "));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Older recordings and read-only folders use the filename instead.
            }
        }

        internal static AnalysisRecording Load(string path, string directory)
        {
            if (new FileInfo(path).Length > 64 << 20) throw new InvalidDataException("Recording exceeds 64 MiB.");
            using var stream = DebugBrotli.OpenAnalysis(directory, File.ReadAllBytes(path));
            using var input = new BinaryReader(stream);
            if (input.ReadUInt32() != 0x4D445A4F || input.ReadByte() != 1)
                throw new InvalidDataException("Expected an OpenZ match recording.");
            using var body = new MemoryStream();
            var result = new AnalysisRecording();
            long bytes = 5;
            while (true)
            {
                int type = input.ReadByte(), length = input.ReadInt32();
                bytes += 5L + length;
                if (length < 0 || bytes > 128 << 20) throw new InvalidDataException("Invalid block length.");
                var block = input.ReadBytes(length);
                if (block.Length != length) throw new EndOfStreamException();
                switch (type)
                {
                    case 1: body.Write(block, 0, length); break;
                    case 3:
                        var snapshots = JsonUtility.FromJson<GroupBatch>(Encoding.UTF8.GetString(block))?.frames;
                        if (snapshots != null)
                            foreach (var snapshot in snapshots)
                                if (snapshot != null)
                                {
                                    result.groupChanges.Add(snapshot);
                                    if (snapshot.groups == null) continue;
                                    foreach (var group in snapshot.groups)
                                        if (group?.members?.Length > 0)
                                            result.Events.Add((snapshot.tick, $"Group {group.id} {group.kind} ({group.members.Length})", group.members[0]));
                                }
                        break;
                    case 4: result.Map = JsonUtility.FromJson<ZMapData>(Encoding.UTF8.GetString(block)); break;
                    case 5: result.Rules = Encoding.UTF8.GetString(block); break;
                    case 7: result.Info = JsonUtility.FromJson<DebugReport>(Encoding.UTF8.GetString(block)); break;
                    case 9: result.ReadEvents(block); break;
                    case 8:
                        var map = result.Map;
                        if (length != 4 || result.Info == null || map == null || map.width < 1 || map.height < 1 ||
                            map.width > 2048 || map.height > 2048 || map.width * map.height > 1048576 || map.classes?.Length != map.width * map.height)
                            throw new InvalidDataException("Missing or invalid map data.");
                        body.Position = 0;
                        using (result.reader = new BinaryReader(body))
                            result.Frames = result.ReadFrames(BitConverter.ToInt32(block, 0));
                        result.reader = null;
                        result.Shots.Sort((a, b) => a.tick.CompareTo(b.tick));
                        int change = 0;
                        foreach (var frame in result.Frames)
                        {
                            while (change < result.groupChanges.Count && result.groupChanges[change].tick <= frame.tick) change++;
                            if (change > 0) frame.aiGroups = result.groupChanges[change - 1].groups;
                        }
                        result.groupChanges.Clear();
                        result.Events.Sort((a, b) => a.tick.CompareTo(b.tick));
                        return result;
                }
            }
        }

        string ReadText()
        {
            int length = Count(1 << 20);
            var bytes = reader.ReadBytes(length);
            if (bytes.Length != length) throw new EndOfStreamException();
            return Encoding.UTF8.GetString(bytes);
        }

        void ReadEvents(byte[] block)
        {
            using var input = new BinaryReader(new MemoryStream(block));
            reader = input;
            int entries = input.ReadInt32();
            long tick = 0;
            for (int i = 0; i < entries; i++)
            {
                tick = checked(tick + Signed());
                int unit = Integer();
                string category = ReadText();
                string message = input.ReadBoolean() ? ReadText() : null;
                if (message != null && (category.Contains("Order") || category is "Warning" or "Error" or "Exception"))
                    Events.Add((tick, category + " #" + unit + " " + message, unit));
                int count = Integer();
                for (int j = 0; j < count; j++)
                {
                    var kind = (ZEventType)Integer();
                    int id = Integer(), other = Integer();
                    int x = Integer(), y = Integer();
                    Integer();
                    if (kind is ZEventType.Hitscan or ZEventType.MissileFired or ZEventType.MissileExploded or
                        ZEventType.ElectroBolt or ZEventType.DriverShot or ZEventType.MechHandGun)
                        Shots.Add((tick, id, x, y, kind == ZEventType.MissileExploded));
                    float value = input.ReadSingle();
                    input.ReadDouble();
                    input.ReadByte();
                    if (kind is ZEventType.FlagCaptured or ZEventType.GameOver or ZEventType.TeamEliminated or
                        ZEventType.Entered or ZEventType.UnitBuilt or ZEventType.Death or ZEventType.FortEntered or ZEventType.CannonPlaced)
                    {
                        string detail = kind is ZEventType.FlagCaptured or ZEventType.GameOver or ZEventType.TeamEliminated
                            ? $"team {value} (#{id})" : $"#{id} / #{other}";
                        Events.Add((tick, $"{kind} {detail}", id));
                    }
                }
            }
            if (input.BaseStream.Position != block.Length) throw new InvalidDataException("Invalid event block.");
        }

        DebugFrame[] ReadFrames(int count)
        {
            if (count < 1 || count > 500000) throw new InvalidDataException("Invalid frame count.");
            var frames = new DebugFrame[count];
            long references = 0, changes = 0;
            var units = new Dictionary<int, DebugUnit>();
            int[] territories = null;
            long tick = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                tick = checked(tick + (long)Unsigned());
                double gameTime = reader.ReadDouble();
                int removed = Count(100000);
                for (int j = 0; j < removed; j++) if (!units.Remove(Integer())) throw new InvalidDataException("Unknown removed unit.");
                int changed = Count(100000);
                changes += changed;
                if (changes > 3000000) throw new InvalidDataException("Too many object changes.");
                int id = 0;
                for (int j = 0; j < changed; j++)
                {
                    id = checked((int)(id + Signed()));
                    uint mask = checked((uint)Unsigned());
                    units.TryGetValue(id, out var previous);
                    if (mask == 0 || (mask & ~AllFields) != 0 || (previous == null && mask != AllFields))
                        throw new InvalidDataException("Invalid unit delta.");
                    units[id] = ReadUnit(id, previous, mask);
                }
                if (reader.ReadBoolean())
                {
                    territories = new int[Count(100000)];
                    for (int zone = 0; zone < territories.Length; zone++) territories[zone] = Integer();
                }
                if (territories == null) throw new InvalidDataException("Missing initial territory state.");
                references += units.Count;
                if (references > 24000000 || double.IsNaN(gameTime) || double.IsInfinity(gameTime) ||
                    (i > 0 && gameTime < frames[i - 1].gameTime)) throw new InvalidDataException("Invalid or oversized timeline.");
                frames[i] = new DebugFrame { tick = tick, gameTime = gameTime, objects = units.Values.ToArray(), territoryOwners = territories };
            }
            if (reader.BaseStream.ReadByte() != -1) throw new InvalidDataException("Trailing timeline data.");
            return frames;
        }

        DebugUnit ReadUnit(int id, DebugUnit previous, uint mask) => new()
        {
            id = id,
            x = Has(mask, 0) ? checked((int)((previous?.x ?? 0L) + Signed())) : previous.x,
            y = Has(mask, 1) ? checked((int)((previous?.y ?? 0L) + Signed())) : previous.y,
            owner = Has(mask, 2) ? Integer() : previous.owner,
            hp = Has(mask, 3) ? Integer() : previous.hp,
            maxHp = Has(mask, 4) ? Integer() : previous.maxHp,
            target = Has(mask, 5) ? Integer() : previous.target,
            goalX = Has(mask, 6) ? checked((int)((previous?.goalX ?? 0L) + Signed())) : previous.goalX,
            goalY = Has(mask, 7) ? checked((int)((previous?.goalY ?? 0L) + Signed())) : previous.goalY,
            heldBy = Has(mask, 8) ? Integer() : previous.heldBy,
            replans = Has(mask, 9) ? Integer() : previous.replans,
            heading = Has(mask, 10) ? reader.ReadSingle() : previous.heading,
            type = Has(mask, 11) ? Text() : previous.type,
            order = Has(mask, 12) ? Text() : previous.order,
            wait = Has(mask, 13) ? Text() : previous.wait,
            reason = Has(mask, 14) ? Text() : previous.reason,
            mobile = Has(mask, 15) ? reader.ReadBoolean() : previous.mobile,
            destroyed = Has(mask, 16) ? reader.ReadBoolean() : previous.destroyed,
            route = Has(mask, 17) ? Route() : previous.route
        };

        static bool Has(uint mask, int bit) => (mask & 1u << bit) != 0;

        string Text()
        {
            int id = Count(texts.Count);
            if (id == texts.Count) texts.Add(ReadText());
            return texts[id];
        }

        int[] Route()
        {
            int id = Count(routes.Count);
            if (id < routes.Count) return routes[id];
            var route = new int[Count(100000)];
            for (int i = 0; i < route.Length; i++) route[i] = checked((int)((i < 2 ? 0L : route[i - 2]) + Signed()));
            routes.Add(route);
            return route;
        }

        int Count(int maximum)
        {
            ulong value = Unsigned();
            return value <= (ulong)maximum ? (int)value : throw new InvalidDataException("Invalid timeline count.");
        }

        int Integer() => checked((int)Signed());
        long Signed()
        {
            ulong value = Unsigned();
            return (long)(value >> 1) ^ -(long)(value & 1);
        }

        ulong Unsigned()
        {
            ulong value = 0;
            for (int shift = 0; shift <= 63; shift += 7)
            {
                byte part = reader.ReadByte();
                if (shift == 63 && part > 1) throw new InvalidDataException("Invalid timeline integer.");
                value |= (ulong)(part & 127) << shift;
                if ((part & 128) == 0) return value;
            }
            throw new InvalidDataException("Invalid timeline integer.");
        }
    }
}

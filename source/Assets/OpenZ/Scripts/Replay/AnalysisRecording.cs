using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Replay
{
    // Store consecutive no-order spans so seeks and reverse playback use the same clock.
    internal sealed class AnalysisIdleHistory
    {
        readonly Dictionary<int, List<(double start, int last, int owner, string type)>> spans = new();

        internal void Record(DebugUnit unit, int index, double time)
        {
            if (!spans.TryGetValue(unit.id, out var list)) spans[unit.id] = list = new();
            if (list.Count > 0)
            {
                var previous = list[list.Count - 1];
                if (previous.last == index - 1 && previous.owner == unit.owner && previous.type == unit.type)
                {
                    list[list.Count - 1] = (previous.start, index, unit.owner, unit.type);
                    return;
                }
            }
            list.Add((time, index, unit.owner, unit.type));
        }

        internal double Since(int id, double time)
        {
            var list = spans[id];
            int lo = 0, hi = list.Count;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) / 2;
                if (list[mid].start <= time) lo = mid;
                else hi = mid;
            }
            return list[lo].start;
        }
    }

    // Playback coordinates stay separate from the recorded frames used for inspection and export.
    internal sealed class AnalysisMotion
    {
        readonly Dictionary<int, DebugUnit> destinations = new();
        DebugFrame source;
        internal double Time { get; private set; }
        internal float Fraction { get; private set; }

        internal void Sample(DebugFrame frame, DebugFrame next, double time)
        {
            Time = time;
            if (frame != source)
            {
                source = frame;
                destinations.Clear();
                if (next != null && next.gameTime > frame.gameTime)
                {
                    foreach (var unit in next.objects)
                        if (unit.mobile && !unit.destroyed) destinations[unit.id] = unit;
                    foreach (var unit in frame.objects)
                        if (destinations.TryGetValue(unit.id, out var end) &&
                            (!unit.mobile || unit.destroyed || unit.type != end.type ||
                             unit.x == end.x && unit.y == end.y))
                            destinations.Remove(unit.id);
                }
            }
            Fraction = destinations.Count == 0 ? 0 :
                Math.Clamp((float)((time - frame.gameTime) / (next.gameTime - frame.gameTime)), 0f, 1f);
        }

        internal (float x, float y) Position(DebugUnit unit)
        {
            if (Fraction <= 0 || !unit.mobile || !destinations.TryGetValue(unit.id, out var end))
                return (unit.x, unit.y);
            return (unit.x + (end.x - unit.x) * Fraction, unit.y + (end.y - unit.y) * Fraction);
        }

        internal bool Moves(DebugUnit unit) => unit.mobile && destinations.ContainsKey(unit.id);
    }

    internal sealed class AnalysisRecording
    {
        internal string Rules;
        internal const string Instructions = @"Decompress using Python brotli.decompress. Binary little endian. Expect ASCII OZDM then byte 1. Read blocks: u8 kind, i32 byte length, exactly that many bytes. 4 map JSON, 5 rules, 6 dynamics, 7 metadata, 3 tactical groups. 8 final i32 frame count. Concatenate all type 1 payloads in order. Type 9 is an event block. Optional type 10 JSON replaces production at tick with items (building id, unit type, finish in game seconds). Optional type 14 stores HTML viewer data (status, groups, obstacles, ranges, shots and highlights). Optional type 13 contains event rows [seconds, text, unit ID, optional tick] from an HTML import as JSON. Optional type 12 stores a range change (tick i64, unit ID i32, radius in pixels i32). Optional type 11 JSON stores military scores, cancelledBuilds and cancelledBuildSeconds by team at tick and the IDs of blocking detail props in the first sample.

U = unsigned base-128 varint, low groups first, continuation bit 7. S = (U >> 1) XOR -(U & 1) using one U. Boolean is a byte. String is U length in bytes then UTF-8. Persistent tables texts=[None] and routes=[None,[]]. Text reference: U index, if equal to table size read and append one string. Route reference likewise, new route = U count then S coordinates, each added to the coordinate two places earlier (initial zero).

Timeline: start tick=0. Per frame add U to tick, read gameTime f64, U removal count followed by S IDs, U change count. Start id=0 per frame. Each change adds S to id then reads U mask. Inherit absent fields. Bits 0..17 in order: x delta S, y delta S, owner S, hp S, maxHp S, target S, goalX delta S, goalY delta S, heldBy S, replans S, heading f32, type text reference, order text reference, wait text reference, reason text reference, mobile bool, destroyed bool, route reference. Delta base zero for new objects. Finally bool, if true replace territory owners with U count then S values. Check exact end. Team 0 neutral, 1 red, 2 blue, 3 green, 4 yellow, 5 purple, 6 teal, 7 white, 8 black. Tiles are 16 pixels.

Each type 9 block starts with i32 entry count, tick initially 0. Per entry add S to tick, read unit S, category string, bool and if true message string, S event count (-1 absent). Each event: six S (type, object, other, x, y, radius), value f32, end f64, flags byte. Types 12,13,19,20,21 = flag captured, unit built, fort entered, team eliminated, game over. Capture value=new team, radius=old team. Game over value=winner or -1. Map ticks to frame times.";

        const uint AllFields = (1u << 18) - 1;
        BinaryReader reader;
        readonly List<string> texts = new() { null };
        readonly List<int[]> routes = new() { null, Array.Empty<int>() };
        [Serializable] sealed class GroupBatch { public GroupSnapshot[] frames; }
        [Serializable] sealed class GroupSnapshot { public long tick; public AiDecisionGroup[] groups; }
        readonly List<ProductionSnapshot> productionChanges = new();
        readonly List<GroupSnapshot> groupChanges = new();
        internal readonly List<(long tick, int source, int x, int y, bool impact)> Shots = new();
        internal readonly AnalysisIdleHistory IdleHistory = new();
        internal DebugFrame[] Frames;
        internal ZMapData Map;
        internal DebugReport Info;
        internal readonly List<(long tick, string text, int unit)> Events = new();
        internal readonly List<(long tick, string text, int unit)> Highlights = new();
        internal readonly HashSet<int> Obstacles = new();
        internal ZSettings Settings;
        readonly Dictionary<int, List<(long tick, int radius)>> ranges = new();

        internal int RangeAt(DebugUnit unit, long tick)
        {
            if (!ranges.TryGetValue(unit.id, out var changes))
                return Settings?.Unit(unit.type)?.attack_radius ?? 0;
            int lo = 0, hi = changes.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (changes[mid].tick <= tick) lo = mid + 1;
                else hi = mid;
            }
            return lo == 0 ? 0 : changes[lo - 1].radius;
        }
        internal int Winner = -1;
        internal readonly HashSet<int> Participants = new();
        internal int[] Opening;

        internal static string Side(int owner) => owner is >= 1 and <= 8 ? ((Team)owner).ToString() : "Neutral";

        internal int ZoneAt(int x, int y)
        {
            if (Map.zones == null) return -1;
            for (int i = 0; i < Map.zones.Count; i++)
            {
                var z = Map.zones[i];
                if (z != null && x >= z.x * 16L && y >= z.y * 16L &&
                    x <= (z.x + (long)z.w) * 16 && y <= (z.y + (long)z.h) * 16) return i;
            }
            return -1;
        }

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

        internal static (DebugReport info,double duration,int winner) LibrarySummary(string path,string directory)
        {
            // Read the final metadata directly. Older files need their timeline and game-over event.
            if (new FileInfo(path).Length > 64 << 20) throw new InvalidDataException("Recording exceeds 64 MiB.");
            using (var stream = DebugBrotli.OpenAnalysis(directory,File.ReadAllBytes(path)))
            using (var input = new BinaryReader(stream))
            {
                if (input.ReadUInt32() != 0x4D445A4F || input.ReadByte() != 1) throw new InvalidDataException();
                while (stream.CanSeek && stream.Position < stream.Length)
                {
                    int type = input.ReadByte(), length = input.ReadInt32();
                    if (length < 0 || length > stream.Length-stream.Position) throw new InvalidDataException();
                    if (type == 7)
                    {
                        var info = JsonUtility.FromJson<DebugReport>(Encoding.UTF8.GetString(input.ReadBytes(length)));
                        if (info?.hasAnalysisResult == true)
                            return (info,info.durationSeconds,info.finished ? info.winner : -1);
                        break;
                    }
                    stream.Position += length;
                }
            }
            var old = Load(path,directory);
            return (old.Info,old.Frames.Last().gameTime,old.Winner);
        }

        // Only data used by the replay viewer. Never export the debug report or machine identity.
        [Serializable] sealed class Shot { public long tick; public int source, x, y; public bool impact; }
        [Serializable] sealed class Highlight { public long tick; public int unit; public string text; }
        [Serializable] sealed class RadiusChange { public long tick; public int id, radius; }
        [Serializable] sealed class ViewerData
        {
            public int version, winner;
            public string utc;
            public DebugBattleSettings battle;
            public AnalysisStatus[] statuses;
            public int[] obstacles;
            public GroupSnapshot[] groups;
            public RadiusChange[] ranges;
            public Shot[] shots;
            public Highlight[] highlights;
        }

        internal string ViewerJson()
        {
            var groups = new List<GroupSnapshot>();
            AiDecisionGroup[] previous = null;
            foreach (var frame in Frames)
            {
                if (frame.aiGroups == previous) continue;
                previous = frame.aiGroups;
                groups.Add(new GroupSnapshot { tick = frame.tick, groups = previous ?? Array.Empty<AiDecisionGroup>() });
            }
            return JsonUtility.ToJson(new ViewerData {
                version = 1, utc = Info.utc, winner = Info.hasAnalysisResult && Info.finished ? Info.winner : Winner,
                battle = Info.battle, obstacles = Obstacles.ToArray(), groups = groups.ToArray(),
                statuses = Frames.Select(f => f.status).Where(s => s != null).Distinct().ToArray(),
                ranges = ranges.SelectMany(pair => pair.Value.Select(r => new RadiusChange {
                    id = pair.Key, tick = r.tick, radius = r.radius })).ToArray(),
                shots = Shots.Select(s => new Shot { tick = s.tick, source = s.source, x = s.x, y = s.y, impact = s.impact }).ToArray(),
                highlights = Highlights.Select(h => new Highlight { tick = h.tick, text = h.text, unit = h.unit }).ToArray()
            });
        }

        void RestoreViewerData(ViewerData view, List<AnalysisStatus> statuses)
        {
            if (view?.version != 1) throw new InvalidDataException("Unsupported viewer data.");
            Winner = view.winner;
            Obstacles.UnionWith(view.obstacles ?? Array.Empty<int>());
            foreach (var status in view.statuses ?? Array.Empty<AnalysisStatus>())
                if (status?.scores?.Length == 9 && status.scores.All(s => s >= 0 && s <= 100)) statuses.Add(status);
            foreach (var snapshot in view.groups ?? Array.Empty<GroupSnapshot>())
                if (snapshot != null) groupChanges.Add(snapshot);
            foreach (var item in view.ranges ?? Array.Empty<RadiusChange>())
            {
                if (!ranges.TryGetValue(item.id, out var list)) ranges.Add(item.id, list = new());
                list.Add((item.tick, item.radius));
            }
            foreach (var shot in view.shots ?? Array.Empty<Shot>())
                Shots.Add((shot.tick, shot.source, shot.x, shot.y, shot.impact));
            Highlights.Clear();
            foreach (var h in view.highlights ?? Array.Empty<Highlight>())
                Highlights.Add((h.tick, h.text, h.unit));
        }

        [Serializable]
        sealed class HtmlHeader
        {
            public ViewerData view;
            public string replayId, name, mode, model, summary;
            public int seat;
            public ZMapData map;
            public string[] fields;
            public AnalysisNotes.Comment[] comments;
        }

        internal byte[] ImportedRecording;
        internal AnalysisNotes ImportedNotes;

        // Read only the inert JSON emitted by AnalysisExport. Never load a browser or run page scripts.
        internal static AnalysisRecording ImportHtml(string path, string directory)
        {
            if (new FileInfo(path).Length > 128 << 20) throw new InvalidDataException("HTML exceeds 128 MiB.");
            string page = File.ReadAllText(path);
            const string marker = "<script id=\"data\" type=\"application/json\">";
            const string frames = ",\"frames\":", events = ",\"events\":";
            int start = page.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0) throw new InvalidDataException("Expected an OpenZ analysis HTML export.");
            start += marker.Length;
            int end = page.IndexOf("</script>", start, StringComparison.Ordinal);
            int first = page.IndexOf(frames, start, StringComparison.Ordinal);
            int last = page.IndexOf(events, start, StringComparison.Ordinal);
            if (first <= start || last <= first || end <= last || page[end-1] != '}')
                throw new InvalidDataException("Incomplete OpenZ replay data.");
            var header = JsonUtility.FromJson<HtmlHeader>(page.Substring(start, first-start) + "}");
            if (header?.map == null || !Guid.TryParseExact(header.replayId, "N", out var id) ||
                header.fields == null || (header.fields.Length != 17 && (header.fields.Length != 18 || header.fields[17] != "heading")) ||
                string.Join(",", header.fields.Take(17)) !=
                "id,x,y,owner,type,hp,maxHp,mobile,destroyed,order,target,goalX,goalY,wait,reason,heldBy,route")
                throw new InvalidDataException("Unsupported OpenZ replay format.");

            using var raw = new MemoryStream();
            using var output = new BinaryWriter(raw, Encoding.UTF8, true);
            void Block(byte kind, string json)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                output.Write(kind);
                output.Write(bytes.Length);
                output.Write(bytes);
            }
            output.Write(0x4D445A4F);
            output.Write((byte)1);
            Block(4, JsonUtility.ToJson(header.map));
            var timeline = new DebugTimelineCodec();
            var units = new Dictionary<int, DebugUnit>();
            var frame = new DebugFrame();
            long references = 0, changes = 0;
            first += frames.Length;
            OzUeJson.VisitArray(page.Substring(first, last-first), value =>
            {
                if (value is not List<object> row || row.Count is < 5 or > 6 ||
                    row[0] is not double tick || tick < frame.tick || tick != Math.Truncate(tick) ||
                    row[1] is not double time || time < frame.gameTime || timeline.Count >= 500000)
                    throw new InvalidDataException("Invalid HTML replay frame.");
                frame.tick = checked((long)tick);
                frame.gameTime = time;
                foreach (object removed in (List<object>)row[2])
                    if (!units.Remove(Int(removed))) throw new InvalidDataException("Invalid removal.");
                foreach (List<object> u in (List<object>)row[3])
                {
                    if (++changes > 3000000 || u.Count != header.fields.Length) throw new InvalidDataException("Invalid object changes.");
                    var unit = new DebugUnit {
                        id = Int(u[0]), x = Int(u[1]), y = Int(u[2]), owner = Int(u[3]), type = (string)u[4],
                        hp = Int(u[5]), maxHp = Int(u[6]), mobile = (bool)u[7], destroyed = (bool)u[8],
                        order = (string)u[9], target = Int(u[10]), goalX = Int(u[11]), goalY = Int(u[12]),
                        wait = (string)u[13], reason = (string)u[14], heldBy = Int(u[15]),
                        route = ((List<object>)u[16]).Select(Int).ToArray(), heading = u.Count > 17 && u[17] is double angle ? (float)angle : float.NaN
                    };
                    if (unit.owner is < 0 or > 8 || string.IsNullOrEmpty(unit.type) || unit.route.Length % 2 != 0)
                        throw new InvalidDataException("Invalid unit in HTML replay.");
                    units[unit.id] = unit;
                }
                references += units.Count;
                if (references > 24000000 || units.Count > 100000) throw new InvalidDataException("Oversized HTML replay.");
                frame.objects = units.Values.ToArray();
                if (row[4] is List<object> zones) frame.territoryOwners = zones.Select(Int).ToArray();
                if (frame.territoryOwners == null) throw new InvalidDataException("Missing territory data.");
                if (row.Count == 6 && row[5] is List<object> items)
                {
                    var production = items.Cast<List<object>>().Select(p => new ProductionSnapshot.Item {
                        id = Int(p[0]), type = (string)p[1], finish = (double)p[2]
                    }).ToArray();
                    Block(10, JsonUtility.ToJson(new ProductionSnapshot { tick = frame.tick, items = production }));
                }
                timeline.Append(frame);
            });
            timeline.Drain(output);
            last += events.Length;
            Block(13, page.Substring(last, end-1-last));
            var view = header.view;
            if (view?.version == 1) Block(14, JsonUtility.ToJson(view));
            Block(7, JsonUtility.ToJson(new DebugReport {
                battle = view?.battle, winner = view?.winner ?? -1, hasAnalysisResult = view?.version == 1,
                finished = view?.winner >= 0,
                id = id.ToString("N"), map = header.name, seat = header.seat, mode = header.mode?.StartsWith("HTML / ", StringComparison.Ordinal) == true ? header.mode : "HTML / " + header.mode,
                utc = string.IsNullOrEmpty(view?.utc) ? File.GetLastWriteTimeUtc(path).ToString("yyyyMMdd-HHmmss") : view.utc, durationSeconds = frame.gameTime
            }));
            output.Write((byte)8);
            output.Write(4);
            output.Write(timeline.Count);
            if (raw.Length > 128 << 20) throw new InvalidDataException("Oversized HTML replay.");
            byte[] bytes;
            if (DebugBrotli.TryCompress(directory, raw.GetBuffer(), (int)raw.Length, out var packed))
                bytes = packed.ToArray();
            else
            {
                using var compressed = new MemoryStream();
                using (var encoder = new System.IO.Compression.BrotliStream(compressed, System.IO.Compression.CompressionLevel.Optimal, true))
                    raw.WriteTo(encoder);
                bytes = compressed.ToArray();
            }
            if (bytes.Length > 64 << 20) throw new InvalidDataException("Compressed replay exceeds 64 MiB.");
            var result = Decode(bytes, directory);
            result.ImportedRecording = bytes;
            if (header.comments?.Length > 0 && header.model != null)
            {
                int separator = header.model.IndexOf(" / ", StringComparison.Ordinal);
                if (separator > 0)
                {
                    var notes = new AnalysisNotes { schema = 1, replayId = result.Info.id, summary = header.summary,
                        provider = header.model.Substring(0, separator), model = header.model.Substring(separator + 3),
                        comments = header.comments };
                    result.ImportedNotes = AnalysisNotes.Parse(JsonUtility.ToJson(notes));
                    result.ImportedNotes.Validate(result);
                }
            }
            return result;
        }

        static int Int(object value) => value is double n && n == Math.Truncate(n)
            ? checked((int)n) : throw new InvalidDataException("Expected an integer in replay data.");

        void ReadHtmlEvents(string json)
        {
            int index = 0;
            OzUeJson.VisitArray(json, value =>
            {
                if (value is not List<object> row || row.Count is < 3 or > 4 || row[0] is not double seconds ||
                    row[1] is not string text || Events.Count >= 1000000) throw new InvalidDataException("Invalid HTML event.");
                while (index + 1 < Frames.Length && Frames[index].gameTime < seconds) index++;
                var item = (row.Count == 4 ? checked((long)(double)row[3]) : Frames[index].tick, text, Int(row[2]));
                Events.Add(item);
                if (text.StartsWith("FlagCaptured ") || text.StartsWith("GameOver ") ||
                    text.StartsWith("TeamEliminated ") || text.StartsWith("FortEntered ")) Highlights.Add(item);
            });
        }

        internal static AnalysisRecording Load(string path, string directory)
        {
            if (new FileInfo(path).Length > 64 << 20) throw new InvalidDataException("Recording exceeds 64 MiB.");
            return Decode(File.ReadAllBytes(path), directory);
        }

        static AnalysisRecording Decode(byte[] bytesIn, string directory)
        {
            string htmlEvents = null;
            ViewerData viewer = null;
            using var stream = DebugBrotli.OpenAnalysis(directory, bytesIn);
            using var input = new BinaryReader(stream);
            if (input.ReadUInt32() != 0x4D445A4F || input.ReadByte() != 1)
                throw new InvalidDataException("Expected an OpenZ match recording.");
            using var body = new MemoryStream();
            var result = new AnalysisRecording();
            var statuses = new List<AnalysisStatus>();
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
                                }
                        break;
                    case 4: result.Map = JsonUtility.FromJson<ZMapData>(Encoding.UTF8.GetString(block)); break;
                    case 5: result.Rules = Encoding.UTF8.GetString(block); break;
                    case 7: result.Info = JsonUtility.FromJson<DebugReport>(Encoding.UTF8.GetString(block)); break;
                    case 14: viewer = JsonUtility.FromJson<ViewerData>(Encoding.UTF8.GetString(block)); break;
                    case 13: htmlEvents = Encoding.UTF8.GetString(block); break;
                    case 12:
                    {
                        if (length != 16) throw new InvalidDataException("Invalid range change.");
                        int unitId = BitConverter.ToInt32(block, 8);
                        if (!result.ranges.TryGetValue(unitId, out var changes))
                            result.ranges.Add(unitId, changes = new());
                        changes.Add((BitConverter.ToInt64(block, 0), BitConverter.ToInt32(block, 12)));
                        break;
                    }
                    case 11:
                        var status = JsonUtility.FromJson<AnalysisStatus>(Encoding.UTF8.GetString(block));
                        if (status?.obstacles != null) result.Obstacles.UnionWith(status.obstacles);
                        if (status?.scores?.Length == 9 && status.scores.All(s => s >= 0 && s <= 100))
                            statuses.Add(status);
                        break;
                    case 10:
                        var production = JsonUtility.FromJson<ProductionSnapshot>(Encoding.UTF8.GetString(block));
                        if (production?.items != null) result.productionChanges.Add(production);
                        break;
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
                        if (htmlEvents != null) result.ReadHtmlEvents(htmlEvents);
                        if (viewer != null) result.RestoreViewerData(viewer, statuses);
                        result.Shots.Sort((a, b) => a.tick.CompareTo(b.tick));
                        int change = 0, build = 0, score = 0;
                        foreach (var frame in result.Frames)
                        {
                            while (score < statuses.Count && statuses[score].tick <= frame.tick) score++;
                            if (score > 0) frame.status = statuses[score-1];
                            while (build < result.productionChanges.Count && result.productionChanges[build].tick <= frame.tick) build++;
                            if (build > 0) frame.production = result.productionChanges[build - 1].items;
                            while (change < result.groupChanges.Count && result.groupChanges[change].tick <= frame.tick) change++;
                            if (change > 0) frame.aiGroups = result.groupChanges[change - 1].groups;
                        }
                        result.productionChanges.Clear();
                        result.groupChanges.Clear();
                        result.Events.Sort((a, b) => a.tick.CompareTo(b.tick));
                        result.Highlights.Sort((a, b) => a.tick.CompareTo(b.tick));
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
                    int radius = Integer();
                    if (kind is ZEventType.Hitscan or ZEventType.MissileFired or ZEventType.MissileExploded or
                        ZEventType.ElectroBolt or ZEventType.DriverShot or ZEventType.MechHandGun)
                        Shots.Add((tick, id, x, y, kind == ZEventType.MissileExploded));
                    float value = input.ReadSingle();
                    input.ReadDouble();
                    input.ReadByte();
                    // Keep the full diagnostic stream for export. The player jumps between match milestones.
                    switch (kind)
                    {
                        case ZEventType.FlagCaptured:
                            string team = Side((int)value);
                            int zone = Map == null ? -1 : ZoneAt(x,y);
                            string flag = zone < 0 ? "a flag" : $"flag {zone+1}";
                            Highlights.Add((tick, radius > 0 ? $"{team} took {flag} from {Side(radius)}" :
                                $"{team} claimed {flag}", id));
                            break;
                        case ZEventType.FortEntered: Highlights.Add((tick, "Fort breached", other)); break;
                        case ZEventType.TeamEliminated: Highlights.Add((tick, Side((int)value) + " eliminated", -1)); break;
                        case ZEventType.GameOver: Winner = value is >= 1 and <= 8 ? (int)value : 0; Highlights.Add((tick, value > 0 ? Side((int)value) + " won" : "Match ended", -1)); break;
                    }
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

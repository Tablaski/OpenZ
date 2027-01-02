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
        readonly Dictionary<int, DebugUnit> before = new(), after = new(), following = new();
        readonly Dictionary<int, (Vector2 end, Vector2 startSlope, Vector2 endSlope)> paths = new();
        DebugFrame source;
        internal double Time { get; private set; }
        internal float Fraction { get; private set; }

        static void Index(Dictionary<int, DebugUnit> index, DebugFrame frame)
        {
            index.Clear();
            if (frame == null) return;
            foreach (var u in frame.objects)
                if (u.mobile && !u.destroyed) index[u.id] = u;
        }

        // Monotone cubic interpolation keeps each coordinate within its recorded endpoints.
        // Adjacent segments share a velocity, including zero at stops and reversals.
        static float Slope(float a, float b) => a * b <= 0 ? 0 : 2 * a * b / (a + b);

        static Vector2 Tangent(Dictionary<int, DebugUnit> neighbors, DebugUnit unit, Vector2 delta, double interval, double adjacent)
        {
            if (adjacent == 0 || !neighbors.TryGetValue(unit.id, out var other) || other.type != unit.type)
                return delta;
            var step = new Vector2(other.x - unit.x, other.y - unit.y) * (float)(interval / adjacent);
            return new Vector2(Slope(delta.x, step.x), Slope(delta.y, step.y));
        }

        internal void Sample(DebugFrame[] frames, int index, double time)
        {
            var frame = frames[index];
            var next = index + 1 < frames.Length ? frames[index + 1] : null;
            Time = time;
            if (frame != source)
            {
                source = frame;
                paths.Clear();
                if (next != null && next.gameTime > frame.gameTime)
                {
                    var previous = index > 0 ? frames[index - 1] : null;
                    var later = index + 2 < frames.Length ? frames[index + 2] : null;
                    Index(before, previous);
                    Index(after, next);
                    Index(following, later);
                    double dt = next.gameTime - frame.gameTime;
                    foreach (var unit in frame.objects)
                    {
                        if (!unit.mobile || unit.destroyed || !after.TryGetValue(unit.id, out var end) ||
                            unit.type != end.type || unit.x == end.x && unit.y == end.y) continue;
                        var delta = new Vector2(end.x - unit.x, end.y - unit.y);
                        paths[unit.id] = (new Vector2(end.x, end.y),
                            Tangent(before, unit, delta, dt, previous == null ? 0 : previous.gameTime - frame.gameTime),
                            Tangent(following, end, delta, dt, later == null ? 0 : later.gameTime - next.gameTime));
                    }
                }
            }
            Fraction = paths.Count == 0 ? 0 :
                Math.Clamp((float)((time - frame.gameTime) / (next.gameTime - frame.gameTime)), 0f, 1f);
        }

        internal (float x, float y) Position(DebugUnit unit)
        {
            if (Fraction <= 0 || !unit.mobile || !paths.TryGetValue(unit.id, out var path))
                return (unit.x, unit.y);
            float t = Fraction, s = 1 - t;
            var start = new Vector2(unit.x, unit.y);
            var p = start + (path.end - start) * (t * t * (3 - 2 * t)) +
                (path.startSlope * s - path.endSlope * t) * (s * t);
            return (p.x, p.y);
        }

        internal bool Moves(DebugUnit unit) => unit.mobile && paths.ContainsKey(unit.id);
    }

    internal sealed class AnalysisRecording
    {
        // AnalysisClock truncates to whole seconds. Negative durations mean unknown.
        internal static bool DisplaysZeroTime(double seconds) => seconds >= 0 && seconds < 1;

        internal string Rules;
        internal const string Instructions = @"Decompress using Python brotli.decompress. Binary little endian. Expect ASCII OZDM then byte 1. Read blocks: u8 kind, i32 byte length, exactly that many bytes. 4 map JSON, 5 rules, 6 dynamics, 7 metadata, 3 tactical groups. 8 final i32 frame count. Concatenate all type 1 payloads in order. Type 9 is an event block. Optional type 10 JSON replaces production at tick with items (building id, unit type, finish in game seconds). Optional type 14 stores legacy viewer data (status, groups, obstacles, ranges, shots and highlights). Optional type 13 contains event rows [seconds, text, unit ID, optional tick] from legacy imports as JSON. Optional type 12 stores a range change (tick i64, unit ID i32, radius in pixels i32). Optional type 11 JSON stores military scores, cancelledBuilds and cancelledBuildSeconds by team at tick and the IDs of blocking detail props in the first sample.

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
        internal readonly List<Shot> Shots = new();
        internal double ShotWindow = .42;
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
                return Settings?.Unit(unit.StatsType)?.attack_radius ?? 0;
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

        internal static string DefaultLabel(string map, string mode, string utc) =>
            $"{map}  /  {mode}  /  {utc} UTC".Replace("<", "").Replace(">", "").Replace("\n", " ").Replace("\r", " ");

        internal static void Rename(string path, string title)
        {
            string label = path + ".label";
            string temp = label + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, title);
                if (File.Exists(label)) File.Replace(temp, label, null);
                else File.Move(temp, label);
            }
            finally { File.Delete(temp); }
        }

        internal static void SaveLabel(string path, string map, string mode, string utc)
        {
            try
            {
                if (!File.Exists(path + ".label")) Rename(path, DefaultLabel(map, mode, utc));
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
        [Serializable] internal struct Shot
        {
            public long tick;
            public int source, x, y, radius;
            public bool impact, grenade;
            public float flight;
            [NonSerialized] internal double time;
            [NonSerialized] internal float fromX, fromY;
        }

        // Resolve launch positions once, so seeking and reverse playback use the same trajectory.
        void IndexShots()
        {
            Shots.Sort((a, b) => a.tick.CompareTo(b.tick));
            int frame = 0;
            for (int i = 0; i < Shots.Count; i++)
            {
                var shot = Shots[i];
                while (frame + 1 < Frames.Length && Frames[frame + 1].tick <= shot.tick) frame++;
                var a = Frames[frame];
                var b = frame + 1 < Frames.Length ? Frames[frame + 1] : a;
                double t = b.tick > a.tick ? Math.Clamp((shot.tick - a.tick) / (double)(b.tick - a.tick), 0, 1) : 0;
                shot.time = a.gameTime + t * (b.gameTime - a.gameTime);
                if (shot.grenade && !shot.impact)
                {
                    var start = Array.Find(a.objects, u => u.id == shot.source);
                    var end = Array.Find(b.objects, u => u.id == shot.source);
                    start ??= end;
                    end ??= start;
                    if (start != null && shot.flight > 0 && float.IsFinite(shot.flight))
                    {
                        shot.fromX = (float)(start.x + t * (end.x - start.x));
                        shot.fromY = (float)(start.y + t * (end.y - start.y));
                        ShotWindow = Math.Max(ShotWindow, shot.flight);
                    }
                    else shot.flight = 0;
                }
                Shots[i] = shot;
            }
        }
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
                shots = Shots.ToArray(),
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
                Shots.Add(shot);
            Highlights.Clear();
            foreach (var h in view.highlights ?? Array.Empty<Highlight>())
                Highlights.Add((h.tick, h.text, h.unit));
        }

        // Keep legacy event blocks readable in recordings already stored as Brotli.
        static int Int(object value) => value is double n && n == Math.Truncate(n)
            ? checked((int)n) : throw new InvalidDataException("Expected an integer in replay data.");

        void ReadLegacyEvents(string json)
        {
            int index = 0;
            OzUeJson.VisitArray(json, value =>
            {
                if (value is not List<object> row || row.Count is < 3 or > 4 || row[0] is not double seconds ||
                    row[1] is not string text || Events.Count >= 1000000) throw new InvalidDataException("Invalid legacy event.");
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
            string legacyEvents = null;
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
                    case 13: legacyEvents = Encoding.UTF8.GetString(block); break;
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
                        if (legacyEvents != null) result.ReadLegacyEvents(legacyEvents);
                        if (viewer != null) result.RestoreViewerData(viewer, statuses);
                        result.IndexShots();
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
                    float value = input.ReadSingle();
                    input.ReadDouble();
                    byte flags = input.ReadByte();
                    if (kind is ZEventType.Hitscan or ZEventType.MissileFired or ZEventType.MissileExploded or
                        ZEventType.ElectroBolt or ZEventType.DriverShot or ZEventType.MechHandGun)
                        Shots.Add(new Shot
                        {
                            tick = tick, source = id, x = x, y = y, radius = radius,
                            impact = kind == ZEventType.MissileExploded,
                            grenade = (flags & 1) != 0 && (kind is ZEventType.MissileFired or ZEventType.MissileExploded),
                            flight = kind == ZEventType.MissileFired ? value : 0
                        });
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

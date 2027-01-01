using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    /// <summary>
    /// Replication schema: individual public presentation fields are independent delta records.
    /// Game logic, RNGs, path caches and settings never travel from the client to the host.
    /// Call from the simulation/main thread, not the socket read thread.
    /// </summary>
    public static partial class DuelReplica
    {
        const int Stride = 1024;
        sealed class Slot
        {
            public string Name; public Type Type; public FieldInfo Field; public PropertyInfo Property;
            public Action<BinaryWriter, ZObject> Writer;
            public Func<ZObject, ValueState, bool> Track;
            public object Get(ZObject o) => Field != null ? Field.GetValue(o) : Property.GetValue(o);
            public void Set(ZObject o, object value)
            {
                if (Field != null && typeof(IList).IsAssignableFrom(Type) && !Type.IsArray)
                {
                    var target = (IList)Field.GetValue(o);
                    if (value == null || target == null) { Field.SetValue(o, value); return; }
                    target.Clear();
                    foreach (var item in (IList)value) target.Add(item);
                }
                else if (Field != null) Field.SetValue(o, value);
                else Property.SetValue(o, value);
            }
            public void ReadInto(BinaryReader reader, ZObject o, ZWorld world)
            {
                // Preserve list identity and avoid allocating and copying an intermediate list.
                if (Field != null && Type.IsGenericType && Type.GetGenericTypeDefinition() == typeof(List<>) && Field.GetValue(o) is IList list)
                {
                    int count = reader.ReadInt32();
                    if (count < -1 || count > 16384) throw new InvalidDataException("Invalid list size.");
                    if (count == -1) { Set(o, null); return; }
                    list.Clear(); var element = Type.GetGenericArguments()[0];
                    for (int i = 0; i < count; i++) list.Add(Read(reader, element, world));
                }
                else Set(o, Read(reader, Type, world));
            }
        }
        static readonly FieldInfo[] WaypointFields = typeof(ZWaypoint).GetFields()
            .Where(f => !f.IsStatic && f.Name != nameof(ZWaypoint.directMove) && f.Name != nameof(ZWaypoint.groupMove))
            .OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
        static readonly FieldInfo[] MapObjectFields = typeof(ZMapData.Obj).GetFields()
            .Where(f => !f.IsStatic).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
        static readonly Slot[] Slots = Schema();
        static readonly HashSet<string> MapItemFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "F:Id", "F:Owner", "F:Kind", "F:Type", "F:LocX", "F:LocY", "F:WidthPix", "F:HeightPix",
            "F:CenterX", "F:CenterY", "F:Health", "F:MaxHealth", "F:KillAt", "F:HasProcessedDeath",
            "F:BlockTiles", "F:ZoneIndex", "F:LinkedObjects", "F:CanBeDestroyed", "F:IsDestroyableImpass", "F:Source"
        };
        static readonly int[] AllSlots = Enumerable.Range(0, Slots.Length).ToArray();
        static readonly int[] MapSlots = AllSlots.Where(i => MapItemFields.Contains(Slots[i].Name)).ToArray();
        static readonly Func<ZObject, ValueState[], int> TrackMap = BuildMapTracker();
        public static string SchemaHash
        {
            get
            {
                using (var hash = SHA256.Create())
                    return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n",
                        Slots.Select(s => s.Name + ":" + s.Type.FullName)) + "\nworld-v2-auxiliary-motion"))).Replace("-", "");
            }
        }
        internal static string NetworkSchema => string.Join("\n", new[] { SchemaHash, "waypoint-flags-1", "adaptive-music-changes-1" }
            .Concat(WaypointFields.Select(field => field.Name + ":" + field.FieldType.FullName))
            .Concat(MapObjectFields.Select(field => field.Name + ":" + field.FieldType.FullName))
            .Concat(NetworkValues<ZKind>()).Concat(NetworkValues<ZEventType>(value => value < ZEventType.IceStage)).Concat(NetworkValues<WpMode>())
            .Concat(NetworkValues<Team>()).Concat(NetworkValues<DuelOrderKind>()));

        static IEnumerable<string> NetworkValues<T>(Func<T, bool> onWire = null) where T : Enum => Enum.GetValues(typeof(T)).Cast<T>()
            .Where(value => onWire == null || onWire(value))
            .Select(value => typeof(T).Name + ":" + value.ToString("D") + ":" + value);

        static Slot[] Schema()
        {
            var fields = typeof(ZObject).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => (f.IsPublic || f.Name == "stunEnd") && !f.Name.Contains("<") && Supported(f.FieldType)).Select(f => new Slot { Name = "F:" + f.Name, Type = f.FieldType, Field = f });
            var properties = typeof(ZObject).GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.GetSetMethod(true) != null && Supported(p.PropertyType))
                .Select(p => new Slot { Name = "P:" + p.Name, Type = p.PropertyType, Property = p });
            var result = fields.Concat(properties).OrderBy(s => s.Name, StringComparer.Ordinal).ToArray();
            if (result.Length >= RockRemovedField) throw new InvalidOperationException("Entity schema outgrew record stride.");
            foreach (var slot in result)
            {
                // Mono releases can compile direct typed accessors once at load time. AOT retains the wire-identical fallback.
                slot.Writer = (writer, obj) => Write(writer, slot.Type, slot.Get(obj));
                slot.Track = BuildTracker(slot);
#if !ENABLE_IL2CPP
                var valueType = slot.Type.IsEnum ? typeof(int) : slot.Type;
                var method = typeof(BinaryWriter).GetMethod("Write", new[] { valueType });
                if (method == null || slot.Type == typeof(string)) continue;
                var w = Expression.Parameter(typeof(BinaryWriter), "writer");
                var o = Expression.Parameter(typeof(ZObject), "obj");
                Expression value = slot.Field != null ? (Expression)Expression.Field(o, slot.Field) : Expression.Property(o, slot.Property);
                if (slot.Type.IsEnum) value = Expression.Convert(value, typeof(int));
                slot.Writer = Expression.Lambda<Action<BinaryWriter, ZObject>>(Expression.Call(w, method, value), w, o).Compile();
#endif
            }
            return result;
        }
        static bool Supported(Type t) => t.IsEnum || t == typeof(bool) || t == typeof(int) || t == typeof(long) ||
            t == typeof(float) || t == typeof(double) || t == typeof(string) || t == typeof(ZObject) ||
            t == typeof(ZWaypoint) || t == typeof(ZMapData.Obj) || t == typeof(int[]) || (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>) && Supported(t.GetGenericArguments()[0]));

        public sealed partial class CaptureBuffer
        {
            Dictionary<int, byte[]> previous = new Dictionary<int, byte[]>(), next = new Dictionary<int, byte[]>();
            Dictionary<int, ObjectState> objects = new Dictionary<int, ObjectState>(), nextObjects = new Dictionary<int, ObjectState>();
            readonly MemoryStream stream = new MemoryStream(512);
            readonly BinaryWriter writer;
            readonly bool cacheFields;
            ZWorld authority;
            DuelDelta pendingDelta;
            long deltaSequence;
            public int SerializedFieldsLastCapture { get; private set; }
            public int ReusedFieldsLastCapture { get; private set; }
            public int CachedObjectCount => objects.Count;
            internal IDictionary<int, byte[]> RecordedState => previous;
            public CaptureBuffer(bool cacheFields = true) { this.cacheFields = cacheFields; writer = new BinaryWriter(stream); }
            void Begin() { stream.Position = 0; stream.SetLength(0); }
            void Reuse(int key, byte[] record)
            {
                next.Add(key, record);
                if (pendingDelta?.Full == true) pendingDelta.Changed.Add(key, record);
            }
            byte[] End(int key, byte[] old = null)
            {
                int length = checked((int)stream.Length);
                var buffer = stream.GetBuffer();
                if (old == null) previous.TryGetValue(key, out old);
                var record = old != null && buffer.AsSpan(0, length).SequenceEqual(old) ? old : stream.ToArray();
                next.Add(key, record);
                if (pendingDelta != null && (pendingDelta.Full || !ReferenceEquals(record, old)))
                    pendingDelta.Changed.Add(key, record);
                return record;
            }

            /// <summary>Capture and diff together for the room's ordered stream. Use a fresh buffer for each match.</summary>
            internal DuelDelta CaptureDelta(ZWorld world, bool full) => CaptureDelta(world, full, false, null);

            // A local diagnostic clip can record the visible replica instead of exporting the host's unseen state.
            internal DuelDelta CaptureDashcam(ZWorld world, bool full, Func<ZObject, bool> visible) => CaptureDelta(world, full, true, visible);

            DuelDelta CaptureDelta(ZWorld world, bool full, bool dashcam, Func<ZObject, bool> visible)
            {
                var delta = new DuelDelta { Baseline = deltaSequence, Sequence = deltaSequence + 1,
                    Full = full || !ReferenceEquals(authority, world) || deltaSequence == 0 };
                pendingDelta = delta;
                try
                {
                    Capture(world, visible);
                    if (!dashcam) CompactRockDelta(world, delta);
                    deltaSequence = delta.Sequence;
                    return delta;
                }
                finally { pendingDelta = null; }
            }
            /// <summary>Borrowed dictionary, valid until the next capture. Published arrays must remain immutable.</summary>
            public Dictionary<int, byte[]> Capture(ZWorld world) => Capture(world, null);

            Dictionary<int, byte[]> Capture(ZWorld world, Func<ZObject, bool> visible)
            {
                try { return CaptureCore(world, visible); }
                catch
                {
                    // A rejected capture must not publish partially updated value histories.
                    authority = null; previous.Clear(); next.Clear(); objects.Clear(); nextObjects.Clear(); throw;
                }
            }
            Dictionary<int, byte[]> CaptureCore(ZWorld world, Func<ZObject, bool> visible)
            {
                if (world.DuelIsReplica && visible == null) throw new InvalidOperationException("A replica is not an authority.");
                // A restarted match can reuse entity IDs. Never reuse another world's field history.
                if (!ReferenceEquals(authority, world))
                {
                    previous.Clear(); next.Clear(); objects.Clear(); nextObjects.Clear(); authority = world;
                }
                SerializedFieldsLastCapture = ReusedFieldsLastCapture = 0;
                nextObjects.Clear();
                next.Clear(); Begin();
                writer.Write(world.Time); writer.Write(world.GameOver); writer.Write((int)world.Winner); writer.Write(world.TickIndex);
                writer.Write(world.Zones.Count); foreach (var zone in world.Zones) writer.Write((int)zone.Owner);
                End(0);
                Begin(); world.AdaptiveMusic.WritePresentation(writer); End(DuelDeltaCodec.AdaptiveMusicRecord);
                if (visible == null) { Begin(); world.DuelWriteAuxiliary(writer); End(1); }
                bool winter = world.ColdWaterMap && visible == null;
                if (winter) CaptureWinter(world);
                foreach (var o in world.DuelPresentationObjects())
                {
                    if (visible != null && !visible(o)) continue;
                    int key = checked(o.Id * Stride);
                    var indices = o.Kind == ZKind.MapItem ? MapSlots : AllSlots;
                    ObjectState state = null;
                    if (cacheFields)
                    {
                        if (!objects.TryGetValue(o.Id, out state) || !ReferenceEquals(state.Object, o) || state.Kind != o.Kind)
                            state = new ObjectState(o, indices.Length);
                        nextObjects.Add(o.Id, state);
                    }
                    bool live = world.Get(o.Id) != null;
                    if (state != null && state.Described && state.Type == o.Type && state.Live == live)
                        Reuse(key, previous[key]);
                    else
                    {
                        Begin(); writer.Write(o.Type); writer.Write((int)o.Kind); writer.Write(live); End(key);
                        if (state != null) { state.Described = true; state.Type = o.Type; state.Live = live; }
                    }
                    bool mapItem = state != null && o.Kind == ZKind.MapItem;
                    int mapChanges = mapItem ? TrackMap(o, state.Values) : 0;
                    if (mapItem && mapChanges == 0)
                    {
                        for (int j = 0; j < indices.Length; j++) Reuse(key + indices[j] + 1, state.Records[j]);
                        ReusedFieldsLastCapture += indices.Length;
                        continue;
                    }
                    for (int j = 0; j < indices.Length; j++)
                    {
                        int i = indices[j];
                        var slot = Slots[i];
                        if (state != null && (mapItem ? (mapChanges & (1 << j)) == 0 : !slot.Track(o, state.Values[j])))
                        {
                            Reuse(key + i + 1, state.Records[j]); ReusedFieldsLastCapture++; continue;
                        }
                        Begin(); slot.Writer(writer, o);
                        var record = End(key + i + 1, state?.Records[j]);
                        if (state != null) state.Records[j] = record;
                        SerializedFieldsLastCapture++;
                    }
                    if (o.IsUnit) { Begin(); o.DuelWriteMotion(writer); End(key + Stride - 1); }
                    if (winter && (o.ColdTicks != 0 || o.ColdFrozen || o.IceSunk))
                    {
                        Begin(); writer.Write(o.ColdTicks); writer.Write(o.ColdFrozen); writer.Write(o.IceSunk);
                        End(key + WinterUnitField);
                    }
                }
                if (pendingDelta != null && !pendingDelta.Full)
                    foreach (var key in previous.Keys)
                        if (!next.ContainsKey(key)) pendingDelta.Removed.Add(key);
                var oldObjects = objects; objects = nextObjects; nextObjects = oldObjects;
                // Release histories for objects no longer live or retained in the graveyard.
                nextObjects.Clear();
                var swap = previous; previous = next; next = swap; return previous;
            }
        }
        static readonly int OwnerSlot = Array.FindIndex(Slots, slot => slot.Name == "F:Owner") + 1;
        static readonly int DefenderSlot = Array.FindIndex(Slots, slot => slot.Name == "P:DefenderFortId") + 1;

        // VK 1.5 and 1.6 use the same ordinal table. In 1.7 the new vehicle
        // properties sort into the middle of that table. Only translate files,
        // never live network packets or the contents of the replay archive.
        internal static class LegacyReplay
        {
            const string UnitySchema = "A4F7989FE75331B422506C46C9F0E07E4FE81DD53B31E56E467CF49775893D9E";
            static readonly int[] Fields;
            static readonly Dictionary<int, byte[]> Defaults = new Dictionary<int, byte[]>();
            static readonly string LocalSchema;

            static LegacyReplay()
            {
                var old = new List<int> { 0 };
                var names = new List<string>();
                for (int i = 0; i < Slots.Length; ++i)
                {
                    var slot = Slots[i];
                    switch (slot.Name)
                    {
                        case "P:BikeDrive": case "P:BikeStepX": case "P:BikeStepY":
                        case "P:BikeYaw": case "P:HoverAcceleration": case "P:HoverDrive":
                        case "P:HoverYaw": case "P:HoverYawStep": case "P:IsGeneralBike": case "P:IsHovercraft":
                            Defaults.Add(i + 1, new byte[slot.Type == typeof(bool) ? 1 :
                                slot.Type == typeof(float) ? 4 : 8]);
                            break;
                        default:
                            old.Add(i + 1);
                            names.Add(slot.Name + ":" + slot.Type.FullName);
                            break;
                    }
                }
                Fields = old.ToArray();
                using var sha = SHA256.Create();
                LocalSchema = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(
                    string.Join("\n", names) + "\nworld-v2-auxiliary-motion"))).Replace("-", "");
            }

            internal static bool Matches(string schema, string map) =>
                Fields.Length == 366 && Defaults.Count == 10 &&
                (schema == UnitySchema || schema == LocalSchema ||
                 schema == ReplaySchema(map, UnitySchema) || schema == ReplaySchema(map, LocalSchema));

            static int TranslateKey(int key)
            {
                if (key < Stride) return key;
                int field = key % Stride;
                if (field == 0 || field >= RockRemovedField) return key;
                if (field >= Fields.Length) throw new InvalidDataException("Unknown legacy replay field.");
                return checked(key - field + Fields[field]);
            }

            internal static DuelDelta Translate(DuelDelta source)
            {
                var translated = new DuelDelta { Sequence = source.Sequence, Baseline = source.Baseline, Full = source.Full };
                foreach (var record in source.Changed)
                {
                    int key = TranslateKey(record.Key);
                    translated.Changed.Add(key, record.Value);
                    if (key < Stride || key % Stride != 0) continue;
                    using var descriptor = Reader(record.Value);
                    descriptor.ReadString();
                    if ((ZKind)descriptor.ReadInt32() == ZKind.MapItem) continue;
                    foreach (var field in Defaults)
                        translated.Changed.Add(checked(key + field.Key), field.Value);
                }
                foreach (int key in source.Removed) translated.Removed.Add(TranslateKey(key));
                return translated;
            }
        }

        internal static void CountReplayForces(Dictionary<int, byte[]> records, int[] counts)
        {
            foreach (var record in records)
            {
                if (record.Key < Stride || record.Key % Stride != 0) continue;
                using var descriptor = Reader(record.Value);
                descriptor.ReadString();
                var kind = (ZKind)descriptor.ReadInt32();
                if (!descriptor.ReadBoolean() || kind is not (ZKind.Robot or ZKind.Vehicle or ZKind.Cannon)) continue;
                if (!records.TryGetValue(record.Key + OwnerSlot, out var ownerRecord) ||
                    !records.TryGetValue(record.Key + DefenderSlot, out var defenderRecord) ||
                    ownerRecord.Length != sizeof(int) || defenderRecord.Length != sizeof(int))
                    throw new InvalidDataException("Incomplete replay unit.");
                int team = BitConverter.ToInt32(ownerRecord, 0);
                if (team > 0 && team < counts.Length && BitConverter.ToInt32(defenderRecord, 0) < 0) counts[team]++;
            }
        }

        public static Dictionary<int, byte[]> Capture(ZWorld world) => new CaptureBuffer(false).Capture(world);

        public static void ApplyDelta(ZWorld world, OpenZ.Multiplayer.DuelDelta delta)
        {
            Apply(world, delta.Changed, !delta.Full);
            foreach (int key in delta.Removed)
            {
                if (key > 0 && key % Stride == 0) world.DuelForgetGhost(key / Stride);
                else if (IsWinterSlabRecord(key)) world.DuelResetIceSlab(key - WinterSlabStart);
                else if (key >= Stride && key % Stride == WinterUnitField && world.GetAny(key / Stride) is ZObject unit)
                    ReadWinterUnit(unit, null);
            }
        }
        public static void Apply(ZWorld world, IDictionary<int, byte[]> records, bool partial = false)
        {
            if (!world.DuelIsReplica) throw new InvalidOperationException("Cannot overwrite the authority.");
            if (!partial && !records.ContainsKey(0)) throw new InvalidDataException("Missing world record.");
            if (!partial && records.TryGetValue(RockBaselineRecord, out var baseline))
                records = ExpandRockCheckpoint(world, records, baseline);
            ApplyWinter(world, records, partial);
            var ids = new HashSet<int>(records.Keys.Where(k => k >= Stride && k % Stride != RockRemovedField &&
                (partial || k % Stride == 0)).Select(k => k / Stride));
            var live = new HashSet<int>();
            var described = new HashSet<int>();
            // Allocate all objects first, so cross-object references resolve regardless of record order.
            foreach (int id in ids)
            {
                if (!records.TryGetValue(id * Stride, out var descriptor))
                {
                    if (world.GetAny(id) == null) throw new InvalidDataException("Unknown entity in delta.");
                    continue;
                }
                described.Add(id);
                using (var r = Reader(descriptor))
                {
                    string type = r.ReadString(); var kind = (ZKind)r.ReadInt32();
                    if (r.ReadBoolean()) live.Add(id);
                    if (type.Length > 64 || !Enum.IsDefined(typeof(ZKind), kind)) throw new InvalidDataException("Invalid entity descriptor.");
                    world.DuelReplicaObject(id, type, kind);
                }
            }
            using (var input = new RecordInput())
            using (var r = new BinaryReader(input))
            {
                if (partial)
                {
                    // A moving object often changes only a handful of fields. Visit those records directly.
                    foreach (var record in records)
                    {
                        if (record.Key < Stride) continue;
                        int field = record.Key % Stride;
                        if (field == 0 || field == Stride - 1 || field == WinterUnitField || field == RockRemovedField) continue;
                        if (field > Slots.Length) throw new InvalidDataException("Unknown entity field.");
                        var obj = world.GetAny(record.Key / Stride);
                        input.Bind(record.Value); Slots[field - 1].ReadInto(r, obj, world);
                        if (input.Position != input.Length) throw new InvalidDataException("Trailing field data.");
                    }
                }
                foreach (int id in ids)
                {
                    var o = world.GetAny(id);
                    if (!partial)
                    foreach (int i in o.Kind == ZKind.MapItem ? MapSlots : AllSlots)
                    {
                        if (!records.TryGetValue(id * Stride + i + 1, out var data))
                            throw new InvalidDataException("Incomplete entity state.");
                        input.Bind(data); Slots[i].ReadInto(r, o, world);
                        if (input.Position != input.Length) throw new InvalidDataException("Trailing field data.");
                    }
                    // HeroMember is on the wire, the shared squad definition is not.
                    if (o.IsRobot)
                    {
                        var squad = ZHeroSquads.Get(ZHeroSquads.AlanBrad);
                        o.Hero = o.Type == squad.BaseType && (uint)o.HeroMember < squad.Members.Length ? squad : null;
                    }
                    if (o.IsUnit && records.TryGetValue(id * Stride + Stride - 1, out var motionData))
                        using (var motion = Reader(motionData)) o.DuelReadMotion(motion);
                    if (records.TryGetValue(id * Stride + WinterUnitField, out var winterUnit)) ReadWinterUnit(o, winterUnit);
                    else if (!partial && world.ColdWaterMap) ReadWinterUnit(o, null);
                }
            }
            if (partial) foreach (int id in described) world.DuelSetReplicaLive(id, live.Contains(id));
            else
            {
                foreach (int id in live) world.DuelSetReplicaLive(id, true);
                world.DuelRemoveReplicaObjects(live);
                foreach (var zone in world.Zones) zone.Flag = world.Flags.FirstOrDefault(f => f.ZoneIndex == zone.Id);
            }
            if (records.TryGetValue(1, out var auxiliary))
                using (var r = Reader(auxiliary)) world.DuelReadAuxiliary(r);
            if (records.TryGetValue(DuelDeltaCodec.AdaptiveMusicRecord, out var music))
                using (var r = Reader(music))
                {
                    world.AdaptiveMusic.ReadPresentation(r);
                    if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Unexpected music data.");
                }
            if (!records.TryGetValue(0, out var clock)) return;
            using (var r = Reader(clock))
            {
                double time = r.ReadDouble(); bool ended = r.ReadBoolean(); var winner = (Team)r.ReadInt32(); long tick = r.ReadInt64();
                if (double.IsNaN(time) || double.IsInfinity(time) || time < 0 || !Enum.IsDefined(typeof(Team), winner))
                    throw new InvalidDataException("Invalid world clock.");
                int count = r.ReadInt32();
                if (count != world.Zones.Count) throw new InvalidDataException("Different maps.");
                foreach (var z in world.Zones) z.Owner = (Team)r.ReadInt32();
                if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Unexpected world clock data.");
                world.DuelReplicaClock(time, ended, winner, tick);
                if (world.IceLive) world.DuelAdvanceIceClock(tick);
            }
        }

        // Rebind one reader per delta instead of allocating streams for each changed field.
        sealed class RecordInput : Stream
        {
            byte[] bytes = Array.Empty<byte>(); int position;
            public void Bind(byte[] value) { bytes = value; position = 0; }
            public override bool CanRead => true;
            public override bool CanSeek => true;
            public override bool CanWrite => false;
            public override long Length => bytes.Length;
            public override long Position { get => position; set { if (value < 0 || value > bytes.Length) throw new IOException("Invalid record position."); position = (int)value; } }
            public override int Read(byte[] buffer, int offset, int count)
            { int n = Math.Min(count, bytes.Length - position); Array.Copy(bytes, position, buffer, offset, n); position += n; return n; }
            public override int Read(Span<byte> buffer)
            { int n = Math.Min(buffer.Length, bytes.Length - position); new ReadOnlySpan<byte>(bytes, position, n).CopyTo(buffer); position += n; return n; }
            public override int ReadByte() => position < bytes.Length ? bytes[position++] : -1;
            public override long Seek(long offset, SeekOrigin origin)
            { Position = offset + (origin == SeekOrigin.Begin ? 0 : origin == SeekOrigin.Current ? position : bytes.Length); return position; }
            public override void Flush() { }
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
        static BinaryReader Reader(byte[] bytes) => new BinaryReader(new MemoryStream(bytes, false));
        static void Write(BinaryWriter w, Type t, object value)
        {
            if (t.IsEnum) w.Write(Convert.ToInt32(value));
            else if (t == typeof(bool)) w.Write((bool)value);
            else if (t == typeof(int)) w.Write((int)value);
            else if (t == typeof(long)) w.Write((long)value);
            else if (t == typeof(float)) w.Write((float)value);
            else if (t == typeof(double)) w.Write((double)value);
            else if (t == typeof(string)) { w.Write(value != null); if (value != null) w.Write((string)value); }
            else if (t == typeof(ZObject)) w.Write(((ZObject)value)?.Id ?? -1);
            else if (t == typeof(ZMapData.Obj))
            {
                w.Write(value != null);
                if (value != null) foreach (var f in MapObjectFields) Write(w, f.FieldType, f.GetValue(value));
            }
            else if (t == typeof(ZWaypoint))
            {
                var waypoint = (ZWaypoint)value;
                foreach (var f in WaypointFields)
                {
                    // Keep the existing boolean byte so older replay records retain their layout.
                    if (f.Name == nameof(ZWaypoint.playerGiven))
                        w.Write((byte)WaypointFlags(waypoint));
                    else Write(w, f.FieldType, f.GetValue(value));
                }
            }
            else
            {
                var list = value as IList; w.Write(list?.Count ?? -1);
                if (list != null) foreach (var item in list) Write(w, t.IsArray ? t.GetElementType() : t.GetGenericArguments()[0], item);
            }
        }
        static int WaypointFlags(ZWaypoint waypoint) => waypoint.playerGiven
            ? 1 | (waypoint.combatMove ? 2 : 0) | (waypoint.directMove ? 4 : 0) | (waypoint.groupMove ? 8 : 0)
            : 0;

        static object Read(BinaryReader r, Type t, ZWorld world)
        {
            if (t.IsEnum) return Enum.ToObject(t, r.ReadInt32());
            if (t == typeof(bool)) return r.ReadBoolean();
            if (t == typeof(int)) return r.ReadInt32();
            if (t == typeof(long)) return r.ReadInt64();
            if (t == typeof(float)) return r.ReadSingle();
            if (t == typeof(double)) return r.ReadDouble();
            if (t == typeof(string)) return r.ReadBoolean() ? r.ReadString() : null;
            if (t == typeof(ZObject)) return world.GetAny(r.ReadInt32());
            if (t == typeof(ZMapData.Obj))
            {
                if (!r.ReadBoolean()) return null;
                var source = new ZMapData.Obj();
                foreach (var f in MapObjectFields) f.SetValue(source, Read(r, f.FieldType, world));
                return source;
            }
            if (t == typeof(ZWaypoint))
            {
                object wp = new ZWaypoint();
                byte flags = 0;
                foreach (var f in WaypointFields)
                {
                    if (f.Name == nameof(ZWaypoint.playerGiven))
                    {
                        flags = r.ReadByte();
                        f.SetValue(wp, (flags & 1) != 0);
                    }
                    else f.SetValue(wp, Read(r, f.FieldType, world));
                }
                var waypoint = (ZWaypoint)wp;
                waypoint.combatMove = (flags & 2) != 0;
                waypoint.directMove = (flags & 4) != 0;
                waypoint.groupMove = (flags & 8) != 0;
                return waypoint;
            }
            int count = r.ReadInt32();
            if (count < -1 || count > 16384) throw new InvalidDataException("Invalid list size.");
            if (count == -1) return null;
            Type element = t.IsArray ? t.GetElementType() : t.GetGenericArguments()[0];
            IList list = t.IsArray ? (IList)Array.CreateInstance(element, count) : (IList)Activator.CreateInstance(t);
            for (int i = 0; i < count; i++) { var item = Read(r, element, world); if (t.IsArray) list[i] = item; else list.Add(item); }
            return list;
        }
    }

    public sealed partial class ZWorld
    {
        internal void ConfigureReplayReplica(bool skirmish)
        {
            Map.skirmish = skirmish;
            DuelIsReplica = true;
            Events.Clear();
            Bots.Clear();
            Flags.Clear();
            objRemoves += Objects.Count;
            Objects.Clear();
            byId.Clear();
            graveyard.Clear();
            graveOrder.Clear();
        }

        internal ZObject DuelReplicaObject(int id, string type, ZKind kind)
        {
            var o = GetAny(id);
            if (o != null)
            {
                if (o.Type != type || o.Kind != kind) throw new InvalidDataException("Reused entity identifier.");
                return o;
            }
            o = new ZObject { Id = id, Type = type, Kind = kind, World = this, U = S.Unit(type) };
            Objects.Add(o); objAdds++; byId.Add(id, o);
            if (type == "flag") Flags.Add(o);
            return o;
        }
        internal void DuelRemoveReplicaObjects(HashSet<int> live)
        {
            foreach (var o in Objects.ToArray())
                if (!live.Contains(o.Id))
                {
                    if (Objects.Remove(o)) objRemoves++;
                    Flags.Remove(o); byId.Remove(o.Id);
                    graveyard[o.Id] = o; graveOrder.Enqueue(o.Id);
                }
            while (graveOrder.Count > 512) graveyard.Remove(graveOrder.Dequeue());
        }
        internal void DuelReplicaClock(double time, bool ended, Team winner, long tick)
        { Time = time; GameOver = ended; Winner = winner; TickIndex = tick; }
        internal IEnumerable<ZObject> DuelPresentationObjects() => Objects.Concat(graveyard.Values);
        internal void DuelForgetGhost(int id) { graveyard.Remove(id); }
        internal void DuelSetReplicaLive(int id, bool live)
        {
            var o = GetAny(id); if (o == null) return;
            if (live)
            {
                if (Get(id) != null) return;
                graveyard.Remove(id); byId[id] = o; Objects.Add(o); objAdds++; if (o.Type == "flag") Flags.Add(o);
            }
            else if (Get(id) != null)
            {
                if (Objects.Remove(o)) objRemoves++;
                Flags.Remove(o); byId.Remove(id); graveyard[id] = o; graveOrder.Enqueue(id);
                while (graveOrder.Count > 512) graveyard.Remove(graveOrder.Dequeue());
            }
        }
    }
    public partial class ZObject
    {
        internal void DuelWriteMotion(BinaryWriter writer)
        {
            writer.Write(cur.x); writer.Write(cur.y); writer.Write((int)cur.stage); writer.Write(cur.gotPfResponse);
            writer.Write(cur.pathFindingId); writer.Write(cur.pfPoints?.Count ?? 0);
            if (cur.pfPoints != null) foreach (var point in cur.pfPoints) { writer.Write(point.x); writer.Write(point.y); }
            // Optional extension keeps the existing replay field indices unchanged.
            if (Type == "sniper" && World.GhillieEnabled)
            {
                writer.Write((byte)Ghillie);
                writer.Write(GhillieReady);
                writer.Write(GhillieMark);
                if (GhillieFlashUntil > World.Time) writer.Write(GhillieFlashUntil);
            }
        }
        internal void DuelReadMotion(BinaryReader reader)
        {
            cur.x = reader.ReadInt32(); cur.y = reader.ReadInt32(); cur.stage = (Stage)reader.ReadInt32();
            cur.gotPfResponse = reader.ReadBoolean(); cur.pathFindingId = reader.ReadInt32(); int count = reader.ReadInt32();
            if (count < 0 || count > 8192) throw new InvalidDataException("Invalid presentation path.");
            if (cur.pfPoints == null) cur.pfPoints = new List<(int x, int y)>(); else cur.pfPoints.Clear();
            for (int i = 0; i < count; i++) cur.pfPoints.Add((reader.ReadInt32(), reader.ReadInt32()));
            GhillieFlashUntil = 0;
            if (Type == "sniper" && reader.BaseStream.Position < reader.BaseStream.Length)
            {
                Ghillie = (GhilliePhase)reader.ReadByte();
                GhillieReady = reader.ReadBoolean();
                GhillieMark = reader.ReadInt32();
                if (reader.BaseStream.Position < reader.BaseStream.Length) GhillieFlashUntil = reader.ReadDouble();
            }
        }
    }
}

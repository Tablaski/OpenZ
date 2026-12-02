using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using OpenZ.Multiplayer;
using OpenZ.Sim;
using UnityEngine;
using CompressionLevel = System.IO.Compression.CompressionLevel;

namespace OpenZ.Replay
{
    [Serializable]
    internal sealed class DebugUnit
    {
        public int id, x, y, owner, hp, maxHp, target, goalX, goalY, heldBy, replans;
        public float heading;
        public string type, order, wait, reason;
        public bool mobile, destroyed;
        public int[] route;

        internal static DebugUnit Read(ZObject unit, bool inspect)
        {
            var waypoint = unit.Waypoints.Count > 0 ? unit.Waypoints[0] : ZWaypoint.Cleared;
            return new DebugUnit
            {
                id = unit.Id, x = unit.CenterX, y = unit.CenterY, owner = (int)unit.Owner,
                hp = unit.Health, maxHp = unit.MaxHealth, type = unit.Type, mobile = unit.IsUnit,
                destroyed = unit.Destroyed, heading = Mathf.Atan2(unit.Dx, -unit.Dy) * Mathf.Rad2Deg,
                order = inspect ? waypoint.mode.ToString() : null, target = inspect ? waypoint.refId : -1,
                goalX = inspect ? waypoint.x : 0, goalY = inspect ? waypoint.y : 0,
                wait = inspect ? unit.PathPending ? "Pending" : unit.PathWait.ToString() : null,
                heldBy = inspect ? unit.PathState.heldBy?.Id ?? -1 : -1,
                reason = inspect ? unit.PathState.LastOrderEnd : null,
                replans = inspect ? unit.PathState.Repaths : 0,
                route = inspect ? unit.DebugRoute() : Array.Empty<int>()
            };
        }

        internal bool SameAs(DebugUnit other) => x == other.x && y == other.y && owner == other.owner && hp == other.hp &&
            maxHp == other.maxHp && target == other.target && goalX == other.goalX && goalY == other.goalY &&
            heldBy == other.heldBy && replans == other.replans && heading == other.heading && type == other.type &&
            order == other.order && wait == other.wait && reason == other.reason && mobile == other.mobile &&
            destroyed == other.destroyed && (route ?? Array.Empty<int>()).SequenceEqual(other.route ?? Array.Empty<int>());
    }

    [Serializable]
    internal sealed class DebugFrame
    {
        public long tick;
        public double gameTime;
        public DebugUnit[] objects;
        public int[] territoryOwners;
        [NonSerialized] internal DuelDelta state;
    }

    [Serializable]
    internal sealed class DebugEntry
    {
        public long tick;
        public int unit = -1;
        public string category, message;
        public ZEvent[] events;
    }

    [Serializable]
    internal sealed class DebugMark
    {
        public int number, unit = -1;
        public long tick;
        public int x, y, endX, endY;
        public string label;
        public bool removed;
    }

    [Serializable]
    internal sealed class DebugReport
    {
        public int schema = 1, seat, droppedEntries;
        public string id, utc, match, version, build, commit, map, mapHash, seed, mode, role, description;
        public int generatorVersion, generatorFactoryLevel, generatorStartingVehicles;
        public int[] generatorFortTurrets;
        public string[] categories, bots;
        public long firstTick, triggerTick, pauseTick, bookmarkTick = -1;
        public Vector3 cameraFocus, cameraPosition, cameraRotation;
        public float cameraHeight, cameraFov;
        public DebugMark[] highlights;
    }

    internal sealed class DebugCapture : IDisposable
    {
        internal const int WindowTicks = 3000;
        const int SampleTicks = 10, CheckpointTicks = 100, EntryLimit = 16000;
        readonly Queue<DebugFrame> frames = new Queue<DebugFrame>();
        readonly Queue<DebugEntry> entries = new Queue<DebugEntry>();
        readonly DuelReplica.CaptureBuffer replica = new DuelReplica.CaptureBuffer();
        readonly ZGame game;
        readonly ZWorld world;
        long checkpoint = -1, lastTick = -1;
        int eventCursor, dropped;
        bool disposed, nativeReplayUnavailable;

        internal DebugCapture(ZGame game)
        {
            this.game = game;
            world = game.World;
            eventCursor = world.Events.Count;
            world.DebugTick += AtTick;
            world.DebugDecision += Decision;
            Application.logMessageReceived += SystemMessage;
            Sample(true);
        }

        internal long Length => frames.Count == 0 ? 0 : lastTick - frames.Peek().tick;
        internal bool HasModernAi => world.Bots.Any(bot => ZAiDifficulty.IsModern(bot.Difficulty));

        void AtTick(ZWorld _) => Events();

        void Events()
        {
            if (eventCursor > world.Events.Count) eventCursor = 0;
            if (eventCursor == world.Events.Count) return;
            List<ZEvent> visible = null;
            for (int i = eventCursor; i < world.Events.Count; i++)
            {
                var item = world.Events[i];
                if (world.DuelIsReplica && ((!VisibleId(item.objId) || !VisibleId(item.otherId)) ||
                    !OzFogOfWar.ContactVisible(item.x, item.y))) continue;
                (visible ??= new List<ZEvent>()).Add(item);
            }
            if (visible != null) Add(new DebugEntry { category = "Simulation", events = visible.ToArray() });
            eventCursor = world.Events.Count;
        }

        bool VisibleId(int id) => id <= 0 || world.GetAny(id) is ZObject unit && !OzFogOfWar.Covers(unit);

        internal void ObserveFrame()
        {
            Events();
            Sample(false);
            // CombatView clears the event list immediately after consuming it.
            eventCursor = 0;
        }

        internal void AddRemote(long tick, DebugUnit[] units)
        {
            if (tick < remoteTick) return;
            remoteTick = tick;
            foreach (var unit in units)
                if (!remoteUnits.TryGetValue(unit.id, out var previous) || previous.order != unit.order ||
                    previous.wait != unit.wait || previous.replans != unit.replans)
                    Add(new DebugEntry { unit = unit.id, category = "Pathfinding",
                        message = $"{unit.order} to ({unit.goalX},{unit.goalY}): {unit.wait}, {unit.replans} replans" }, tick);
            remoteUnits.Clear();
            foreach (var unit in units) remoteUnits[unit.id] = unit;
        }

        readonly Dictionary<int, DebugUnit> remoteUnits = new Dictionary<int, DebugUnit>();
        long remoteTick = -1;

        void Sample(bool force, bool checkpointFrame = false)
        {
            long tick = world.TickIndex;
            if (tick < lastTick || !force && tick - lastTick < SampleTicks) return;
            bool full = checkpointFrame || checkpoint < 0 || tick - checkpoint >= CheckpointTicks;
            if (full) checkpoint = tick;
            var units = new List<DebugUnit>(world.Objects.Count);
            foreach (var unit in world.Objects)
            {
                if (world.DuelIsReplica && OzFogOfWar.Covers(unit)) continue;
                bool own = unit.Owner == game.player;
                var record = DebugUnit.Read(unit, !world.DuelIsReplica);
                if (world.DuelIsReplica && own)
                {
                    if (Math.Abs(tick - remoteTick) <= 45 && remoteUnits.TryGetValue(unit.Id, out var remote))
                    {
                        record.order = remote.order; record.wait = remote.wait; record.reason = remote.reason;
                        record.route = remote.route; record.replans = remote.replans; record.heldBy = remote.heldBy;
                        record.goalX = remote.goalX; record.goalY = remote.goalY; record.target = remote.target;
                    }
                    else { record.order = null; record.wait = null; }
                }
                units.Add(record);
            }
            DuelDelta nativeState = null;
            if (!world.DuelIsReplica && !nativeReplayUnavailable)
            {
                try { nativeState = replica.CaptureDelta(world, full); }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is InvalidOperationException || ex is OverflowException)
                {
                    nativeReplayUnavailable = true;
                    Add(new DebugEntry { category = "Capture", message = "Native recording unavailable: " + ex.GetType().Name });
                }
            }
            frames.Enqueue(new DebugFrame {
                tick = tick, gameTime = world.Time, objects = units.ToArray(),
                territoryOwners = world.Zones.Select(zone => (int)zone.Owner).ToArray(),
                state = nativeState
            });
            lastTick = tick;
            while (frames.Count > 1 && (frames.Count > 330 || frames.Peek().tick < tick - WindowTicks - CheckpointTicks))
                frames.Dequeue();
            while (entries.Count > 0 && entries.Peek().tick < tick - WindowTicks) entries.Dequeue();
        }

        void Decision(ZObject unit, string category, string message) =>
            Add(new DebugEntry { unit = unit.Id, category = category, message = message });

        internal void NetworkSample(string transport, bool connected, float ping) =>
            Add(new DebugEntry { category = "Network", message = $"{transport}, {(connected ? "connected" : "disconnected")}, RTT {ping:0} ms" });

        static readonly Regex PrivateText = new Regex(@"(?:https?://|[A-Za-z]:[\\/]|/(?:home|Users)/)\S+|\b(?:\d{1,3}\.){3}\d{1,3}\b|\b(?:token|secret|password|invite|authorization)\s*[:=]\s*\S+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        void SystemMessage(string message, string stack, LogType type)
        {
            if (type == LogType.Log || string.IsNullOrEmpty(message)) return;
            string line = message.Split('\n')[0];
            line = PrivateText.Replace(line, "[redacted]");
            Add(new DebugEntry { category = type.ToString(), message = line.Substring(0, Math.Min(400, line.Length)) });
        }

        void Add(DebugEntry entry, long tick = -1)
        {
            if (disposed) return;
            if (tick >= 0) entry.tick = tick;
            else entry.tick = world.TickIndex;
            if (entries.Count == EntryLimit) { entries.Dequeue(); dropped++; }
            entries.Enqueue(entry);
        }

        internal DebugClip Freeze(long trigger)
        {
            Events();
            if (world.TickIndex == trigger && lastTick != trigger) Sample(true, true);
            var copy = frames.Where(frame => frame.tick <= trigger).ToArray();
            return new DebugClip(copy, entries.Where(item => item.tick >= trigger - WindowTicks && item.tick <= trigger).ToArray(), dropped);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            world.DebugTick -= AtTick;
            world.DebugDecision -= Decision;
            Application.logMessageReceived -= SystemMessage;
        }
    }

    internal sealed class DebugClip
    {
        [Serializable] sealed class Timeline
        {
            public string format = "OpenZ-VK debug timeline v1";
            public TimelineFrame[] frames;
        }

        [Serializable] sealed class TimelineFrame
        {
            public long tick;
            public double gameTime;
            public bool full;
            public DebugUnit[] objects;
            public int[] removed, territoryOwners;
        }
        [Serializable] sealed class Entries { public DebugEntry[] entries; }
        internal readonly DebugFrame[] FramesInMemory;
        internal readonly DebugEntry[] Trace;
        internal readonly int Dropped;

        internal DebugClip(DebugFrame[] frames, DebugEntry[] trace, int dropped)
        {
            FramesInMemory = frames;
            Trace = trace;
            Dropped = dropped;
        }

        internal DebugFrame At(long tick)
        {
            int lo = 0, hi = FramesInMemory.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (FramesInMemory[mid].tick <= tick) lo = mid;
                else hi = mid - 1;
            }
            return FramesInMemory[lo];
        }

        internal Task<string> Save(string directory, DebugReport report, string grid, string rules, ReplayHeader header)
        {
            string metadata = JsonUtility.ToJson(report, true);
            return Task.Run(async () =>
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, $"debug-{report.utc}-{report.id}.zip");
                string partial = path + ".partial";
                string replay = path + ".ozreplay";
                try
                {
                    if (header != null) await WriteReplay(replay, header, report);
                    using (var stream = new FileStream(partial, FileMode.CreateNew))
                    using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                    {
                        Write(zip, "report.json", metadata);
                        Write(zip, "map.json", grid);
                        if (!string.IsNullOrEmpty(rules)) Write(zip, "rules.json", rules);
                        Write(zip, "timeline.json", JsonUtility.ToJson(EncodeTimeline()));
                        Write(zip, "trace.json", JsonUtility.ToJson(new Entries { entries = Trace }));
                        if (File.Exists(replay))
                        {
                            using var entry = zip.CreateEntry("recording.ozreplay", CompressionLevel.NoCompression).Open();
                            using var source = File.OpenRead(replay);
                            await source.CopyToAsync(entry);
                        }
                    }
                    File.Move(partial, path);
                    return path;
                }
                finally
                {
                    DeleteTemporary(partial);
                    DeleteTemporary(replay);
                    DeleteTemporary(replay + ".partial");
                }
            });
        }

        Timeline EncodeTimeline()
        {
            var result = new TimelineFrame[FramesInMemory.Length];
            var previous = new Dictionary<int, DebugUnit>();
            for (int i = 0; i < result.Length; i++)
            {
                var frame = FramesInMemory[i];
                var current = frame.objects.ToDictionary(unit => unit.id);
                bool full = i == 0 || i % 50 == 0;
                result[i] = new TimelineFrame {
                    tick = frame.tick, gameTime = frame.gameTime, full = full,
                    objects = full ? frame.objects : frame.objects.Where(unit =>
                        !previous.TryGetValue(unit.id, out var old) || !unit.SameAs(old)).ToArray(),
                    removed = full ? Array.Empty<int>() : previous.Keys.Where(id => !current.ContainsKey(id)).ToArray(),
                    territoryOwners = full || !frame.territoryOwners.SequenceEqual(FramesInMemory[i - 1].territoryOwners) ?
                        frame.territoryOwners : Array.Empty<int>()
                };
                previous = current;
            }
            return new Timeline { frames = result };
        }

        async Task WriteReplay(string path, ReplayHeader header, DebugReport report)
        {
            int first = Array.FindIndex(FramesInMemory, frame => frame.state?.Full == true);
            if (first < 0 || FramesInMemory[FramesInMemory.Length - 1].state == null) return;
            var writer = new ReplayWriter(path, header);
            try
            {
                long previous = FramesInMemory[first].tick - 1;
                for (int i = first; i < FramesInMemory.Length; i++)
                {
                    var frame = FramesInMemory[i];
                    var delta = frame.state;
                    var kind = i == first ? ReplayBlockKind.Start : delta.Full ? ReplayBlockKind.Checkpoint : ReplayBlockKind.Delta;
                    long sequence = i - first + 1;
                    var events = Trace.Where(item => item.events != null && item.tick > previous && item.tick <= frame.tick)
                        .SelectMany(item => item.events).Take(DuelEventCodec.MaxEvents).ToArray();
                    previous = frame.tick;
                    while (!writer.TryAppend(frame.tick, kind,
                        () => ReplayRecorder.Encode(sequence, delta.Full, delta.Changed, delta.Removed, events, null)))
                    {
                        if (writer.Completion.IsCompleted) await writer.Completion;
                        await Task.Delay(5);
                    }
                }
            }
            finally { writer.Finish(report.triggerTick, ReplayOutcome.Unknown); await writer.Completion; }
        }

        static void DeleteTemporary(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static void Write(ZipArchive zip, string name, string content)
        {
            using var output = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
            output.Write(content);
        }

        internal static string Hash(string content) => Hash(Encoding.UTF8.GetBytes(content));

        internal static string Hash(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }
    }
}

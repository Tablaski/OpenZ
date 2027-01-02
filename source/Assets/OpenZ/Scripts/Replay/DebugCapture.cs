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
        static readonly string[] OrderNames = Enum.GetValues(typeof(WpMode)).Cast<WpMode>()
            .OrderBy(value => (int)value).Select(value => value.ToString()).ToArray();
        static readonly string[] WaitNames = Enum.GetNames(typeof(ZPathWait));
        public int id, x, y, owner, hp, maxHp, target, goalX, goalY, heldBy, replans, radius;
        public float heading;
        public string type, order, wait, reason, intent;
        public bool mobile, destroyed;
        public int[] route;
        internal string StatsType => type == "heroes" ? ZHeroSquads.Get(ZHeroSquads.AlanBrad).BaseType : type;
        internal string positioningIntent;

        internal static DebugUnit Read(ZObject unit, bool inspect, DebugUnit previous = null, DebugUnit remote = null,
            string aiIntent = null, bool describeTarget = true)
        {
            string type = unit.IsHero ? "heroes" : unit.Type;
            bool mobile = unit.IsUnit, destroyed = unit.Destroyed;
            if (!mobile && previous != null && !previous.mobile && inspect &&
                previous.owner == (int)unit.Owner && previous.hp == unit.Health && previous.maxHp == unit.MaxHealth &&
                previous.destroyed == destroyed && previous.type == type &&
                previous.x == unit.CenterX && previous.y == unit.CenterY) return previous;
            inspect &= mobile;
            var waypoint = mobile && unit.Waypoints.Count > 0 ? unit.Waypoints[0] : ZWaypoint.Cleared;
            // Stationary fire can run without a waypoint. Keep explicit orders first and
            // never add enemy coordinates to the restricted guest route stream.
            if (inspect && describeTarget && !destroyed && waypoint.mode == WpMode.None &&
                unit.AttackObject is { Destroyed: false } enemy)
                waypoint = new ZWaypoint { mode = WpMode.Agro, refId = enemy.Id, x = enemy.CenterX, y = enemy.CenterY };
            int owner = (int)unit.Owner;
            float heading = unit.Dx == 0 && unit.Dy == 0 && previous != null ? previous.heading :
                mobile ? Mathf.Atan2(unit.Dx, -unit.Dy) * Mathf.Rad2Deg : 0f;
            var order = inspect ? OrderNames[(int)waypoint.mode + 1] : remote?.order;
            int radius = mobile ? unit.RingRadius : 0;
            var intent = inspect && !destroyed ? DescribeIntent(unit, waypoint, aiIntent, describeTarget) : remote?.intent;
            string positioningIntent = null;
            if (!destroyed && unit.CanMove && intent != null && previous != null && previous.owner == owner)
            {
                positioningIntent = previous.positioningIntent;
                if (previous.x != unit.CenterX || previous.y != unit.CenterY)
                    positioningIntent = PositioningLabel(previous.order, previous.intent) ??
                        PositioningLabel(order, intent) ?? positioningIntent;
                if (intent == "Idle" && positioningIntent != null)
                    intent = previous.positioningIntent == positioningIntent &&
                        previous.intent?.StartsWith("Idle (last: ", StringComparison.Ordinal) == true
                        ? previous.intent : $"Idle (last: {positioningIntent})";
            }
            var wait = inspect ? unit.PathPending ? "Pending" : WaitNames[(int)unit.PathWait] : remote?.wait;
            var reason = inspect ? unit.PathState.LastOrderEnd : remote?.reason;
            int target = inspect ? waypoint.refId : remote?.target ?? -1;
            int goalX = remote?.goalX ?? waypoint.x;
            int goalY = remote?.goalY ?? waypoint.y;
            int heldBy = inspect ? unit.PathState.heldBy?.Id ?? -1 : remote?.heldBy ?? -1;
            int replans = inspect ? unit.PathState.Repaths : remote?.replans ?? 0;
            var route = inspect ? unit.DebugRoute(previous?.route) : remote?.route ?? Array.Empty<int>();
            if (previous != null && previous.x == unit.CenterX && previous.y == unit.CenterY &&
                previous.owner == owner && previous.hp == unit.Health && previous.maxHp == unit.MaxHealth &&
                previous.type == type && previous.mobile == mobile && previous.destroyed == destroyed && previous.radius == radius &&
                previous.heading == heading && previous.order == order && previous.target == target && previous.intent == intent &&
                previous.positioningIntent == positioningIntent &&
                previous.goalX == goalX && previous.goalY == goalY && previous.wait == wait && previous.heldBy == heldBy &&
                previous.reason == reason && previous.replans == replans && ReferenceEquals(previous.route, route))
                return previous;
            return new DebugUnit
            {
                id = unit.Id, x = unit.CenterX, y = unit.CenterY, owner = owner,
                hp = unit.Health, maxHp = unit.MaxHealth, type = type, mobile = mobile, radius = radius,
                destroyed = destroyed, heading = heading, order = order, target = target, intent = intent,
                positioningIntent = positioningIntent,
                goalX = goalX, goalY = goalY, wait = wait, heldBy = heldBy, reason = reason, replans = replans, route = route
            };
        }

        static string PositioningLabel(string order, string intent) => order switch
        {
            "Move" or "ForceMove" or "Enter" or "Attack" or "Agro" or "EnterFort" or
                "CraneRepair" or "UnitRepair" or "PickupGrenades" => intent,
            _ when intent == "Retreat" => intent,
            _ => null
        };

        static string DescribeIntent(ZObject unit, ZWaypoint waypoint, string aiIntent, bool describeTarget)
        {
            if (waypoint.mode == WpMode.Dodge) return "Dodge";
            if (aiIntent != null) return aiIntent;
            if (unit.BehaviorRetreating) return "Retreat";
            var target = describeTarget ? unit.World.Get(waypoint.refId) : null;
            string Attack(ZObject enemy) => enemy?.IsFort == true ? "Attack fort" :
                enemy?.Kind == ZKind.Building ? "Attack building" : "Attack";
            return waypoint.mode switch
            {
                WpMode.Attack or WpMode.Agro => Attack(target),
                WpMode.Enter => target?.Owner == Team.Neutral && target.IsUnit ? "Rush to unclaimed unit" : "Board unit",
                WpMode.EnterFort => "Enter enemy fort",
                WpMode.CraneRepair => "Repair building",
                WpMode.UnitRepair => "Go for repairs",
                WpMode.PickupGrenades => "Pick up grenades",
                WpMode.Move or WpMode.ForceMove when target?.Type == "flag" => "Capture flag",
                WpMode.Move or WpMode.ForceMove when waypoint.sprint => "Sprint",
                WpMode.Move or WpMode.ForceMove when waypoint.fightOnWay => "Attack move",
                WpMode.Move or WpMode.ForceMove => "Move",
                _ => unit.AttackObject != null ? Attack(describeTarget ? unit.AttackObject : null) : "Idle"
            };
        }
    }

    [Serializable]
    internal sealed class ProductionSnapshot
    {
        [Serializable] internal struct Item
        {
            public int id;
            public string type;
            public double finish;
        }
        public long tick;
        public Item[] items;
    }

    [Serializable]
    internal sealed class AnalysisStatus
    {
        public long tick;
        public int[] scores, obstacles, cancelledBuilds;
        public double[] cancelledBuildSeconds;
    }

    [Serializable]
    internal sealed class DebugFrame
    {
        public long tick;
        public double gameTime;
        public DebugUnit[] objects;
        [NonSerialized] internal AnalysisStatus status;
        [NonSerialized] internal ProductionSnapshot.Item[] production;
        public int[] territoryOwners;
        public AiDecisionGroup[] aiGroups;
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
        public float areaHeight;
    }

    [Serializable]
    internal sealed class DebugScreenshot
    {
        public long tick;
        public Vector3 cameraPosition, cameraRotation;
        public float cameraFov;
        public string file;
        [NonSerialized] internal byte[] jpeg;
    }

    [Serializable]
    internal sealed class DebugReport
    {
        public DebugScreenshot[] screenshots;
        public string recordingId;
        public bool hasAnalysisResult, finished;
        public double durationSeconds;
        public int winner;
        public string playerId;
        public int schema = 4, seat, droppedEntries;
        public string id, utc, match, version, build, commit, builtUtc, buildGuid, map, mapHash, seed, mode, role, description;
        public bool buildDirty;
        public int generatorVersion, generatorFactoryLevel, generatorStartingVehicles;
        public int generatorVehicleFactoryLevel, generatorRobotFactoryLevel, generatorFortLevel;
        public int[] generatorFortTurrets, generatorStartingVehicleSlots;
        public string[] generatorFortTurretTypes, generatorStartingVehicleTypes;
        public string[] categories, bots;
        public AiDecisionGroup[] aiGroups;
        public DebugPlayerAi[] aiOpponentsByPlayer;
        public string unityVersion, platform, operatingSystem, graphicsApi, graphicsDevice;
        public DebugBattleSettings battle;
        public OzForkPreferences.Snapshot preferences;
        public string settingsSummary, bindings, rulesJson, requestedRulesJson, tankDynamics, robotDynamics;
        public string[] buildKeys;
        public int screenWidth, screenHeight;
        public bool fullscreen;
        public DebugNetworkReport network;
        public long firstTick, triggerTick, pauseTick, bookmarkTick = -1;
        public Vector3 cameraFocus, cameraPosition, cameraRotation;
        public float cameraHeight, cameraFov;
        public DebugMark[] highlights;
    }

    [Serializable]
    internal sealed class DebugPlayerAi
    {
        public string team;
        public DebugAiOpponent[] opponents;
    }

    [Serializable]
    internal sealed class DebugAiOpponent
    {
        public string team, profile, generation;
    }

    [Serializable]
    internal sealed class DebugBattleSettings
    {
        public string difficulty, dynamicsProfile, tankProfileId, tankProfileName, robotProfileId, robotProfileName;
        public string unitStatsProfile, radarLoss, unitRoster;
        public int worldSeed, vehicleFactoryTech, robotFactoryTech, planningSeconds, headStartUnits;
        public bool moveSpeed1996;
        public int customShuttleHp, customShuttleSpeedPx;
        public bool nativeMapTech, mayhem, startingShuttle, headStartSelected, headStartRefusedMayhem, retryEvilZod;
        public bool radarFogActive, radarZoomLocked, radarJammed, campaignFog;
        public bool classicMissileLauncher, heavy1996, nerfedHowitzers, friendlyFire, allForOne, tankDamageEffects, disableFortMegaMortar;
        public string fortDefense, howitzerUnprecision;
        public bool replaceFortTurrets;
        public bool noFortMissiles;
        public bool fortMissileNerf1996, fortMissileNerf1996Effective;
        public string fortMissileNerf1996SkipReason;
        public bool mapBalancingRequested, mapBalancingApplied, mapBalancingOutcomeKnown;
        public string mapBalancingResult, mapBalancingSource;
        public bool sniperGhillie, thinIce, repairApron;
        public bool playerBalancingAvailable, playerBalancingEnabled;
        // The legacy pair above describes automatic map balancing.
        public bool balancingRecorded, mapBalancingEnabled, individualPlayerBalancingEnabled;
        public bool smootherPathing, friendlyUnitsOverlap, fastUnitsOvertake, enemyStrikeGroups, highGroundRange;
        public bool ai2026TacticalGroups, ai2026GrenadeTactics, ai2026ObservedApproaches;
        public bool ai2026InitialRush;
        public bool ai2026MissionContinuity;
        public bool lavaBurnsRobots, landableShuttleOrders, tacticalPause;
        public float gameSpeed;
        public string[] allowedUnits;
        public ZUnitSettings[] customUnitStats;
        public DebugBattleSeat[] seats;
    }

    [Serializable]
    internal sealed class DebugBattleSeat
    {
        public string team;
        public string[] allies, startingUnits, additionalUnits, fortTurrets;
        public double buildDurationPercent = 100;
        public int techBonus, aiIdleSeconds, aiFactoryCapture;
        public bool aiManageProduction, aiCancelProduction;
    }

    [Serializable]
    internal sealed class DebugNetworkReport
    {
        public string route;
        public bool connected, binaryStateEvents, compressedState;
        public int sendQueueBytes, receiveQueueBytes, interpolationMs, receiveBudgetMs, targetSnapshotHz;
        public DebugNetworkLink[] links;
        public DebugNetworkRouteChange[] routeChanges;
        public DebugNetworkSample[] recentSamples;
    }

    [Serializable]
    internal struct DebugNetworkRouteChange
    {
        public string route;
        public float matchSeconds;
    }

    [Serializable]
    internal sealed class DebugNetworkLink
    {
        public string team, route;
        public bool connected;
        public double rttMs = -1, rttVariationMs = -1, baselineRttMs = -1, lastPacketAgeMs = -1;
    }

    [Serializable]
    internal sealed class DebugNetworkSample
    {
        public string route;
        public float matchSeconds, windowSeconds, rttMs, stateHz, stateGapMs, queueWaitMs, queueKiB, wireStateKiBPerSecond;
    }

    // OZDM v1 is a single Brotli stream. Each record is a byte tag, little-endian
    // Int32 byte length and payload. Timeline blocks share one OZDT v3 dictionary.
    internal sealed class DebugMatch
    {
        [Serializable] sealed class Groups { public GroupFrame[] frames; }
        [Serializable] sealed class GroupFrame { public long tick; public AiDecisionGroup[] groups; }
        readonly DebugTimelineCodec timeline = new();
        readonly MemoryStream compressed = new(), block = new();
        readonly List<DebugFrame> pending = new(50);
        readonly List<DebugEntry> entries = new();
        DebugBrotli.Encoder encoder;
        Task tail = Task.CompletedTask;
        AiDecisionGroup[] previousGroups;
        ProductionSnapshot.Item[] previousProduction;
        readonly Dictionary<int, int> recordedRadii = new();
        internal readonly DebugReport Metadata;
        internal int EntryCount { get; private set; }

        internal DebugMatch(DebugReport metadata, string grid, string rules, string dynamics, string brotliDirectory)
        {
            Metadata = metadata;
            Enqueue(() =>
            {
                encoder = new DebugBrotli.Encoder(brotliDirectory, compressed);
                using var output = Begin();
                output.Write(0x4D445A4Fu); // OZDM
                output.Write((byte)1);
                Text(output, 4, grid);
                Text(output, 5, rules);
                Text(output, 6, dynamics);
                encoder.Append(block, false);
            });
        }

        void Enqueue(Action action)
        {
            var previous = tail;
            tail = Task.Run(async () =>
            {
                await previous.ConfigureAwait(false);
                try { action(); }
                catch { encoder?.Dispose(); throw; }
            });
        }

        BinaryWriter Begin()
        {
            block.SetLength(0);
            return new BinaryWriter(block, Encoding.UTF8, true);
        }

        static void Text(BinaryWriter output, byte type, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var bytes = Encoding.UTF8.GetBytes(text);
            output.Write(type);
            output.Write(bytes.Length);
            output.Write(bytes);
        }

        internal void Add(DebugEntry entry)
        {
            entries.Add(entry);
            EntryCount++;
            if (entries.Count >= 1024) Flush();
        }

        internal void Add(DebugFrame frame)
        {
            pending.Add(frame);
            if (pending.Count >= 50) Flush();
        }

        // Keep event floats bit-exact and skip repeated JSON field names. Signed
        // tick deltas also support a delayed network inspection of an earlier tick.
        static void WriteTrace(BinaryWriter output, DebugEntry[] trace)
        {
            output.Write((byte)9);
            long start = output.BaseStream.Position;
            output.Write(0);
            output.Write(trace.Length);
            long tick = 0;
            foreach (var item in trace)
            {
                Signed(item.tick - tick);
                tick = item.tick;
                Signed(item.unit);
                output.Write(item.category ?? "");
                output.Write(item.message != null);
                if (item.message != null) output.Write(item.message);
                Signed(item.events?.Length ?? -1);
                if (item.events == null) continue;
                foreach (var e in item.events)
                {
                    Signed((int)e.type);
                    Signed(e.objId);
                    Signed(e.otherId);
                    Signed(e.x);
                    Signed(e.y);
                    Signed(e.radius);
                    output.Write(e.value);
                    output.Write(e.end);
                    output.Write((byte)((e.flag ? 1 : 0) | (e.flag2 ? 2 : 0) | (e.driver ? 4 : 0)));
                }
            }
            long end = output.BaseStream.Position;
            output.BaseStream.Position = start;
            output.Write(checked((int)(end - start - 4)));
            output.BaseStream.Position = end;

            void Signed(long n)
            {
                ulong value = (ulong)((n << 1) ^ (n >> 63));
                while (value >= 128)
                {
                    output.Write((byte)((value & 127) | 128));
                    value >>= 7;
                }
                output.Write((byte)value);
            }
        }

        static bool SameGroups(AiDecisionGroup[] a, AiDecisionGroup[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if ((a?.Length ?? 0) != (b?.Length ?? 0)) return false;
            for (int i = 0; i < (a?.Length ?? 0); i++)
            {
                var x = a[i];
                var y = b[i];
                if (x.id != y.id || x.kind != y.kind || x.team != y.team || x.target != y.target ||
                    x.joining != y.joining || !x.members.AsSpan().SequenceEqual(y.members)) return false;
            }
            return true;
        }

        void Flush()
        {
            if (pending.Count == 0 && entries.Count == 0) return;
            var batch = pending.ToArray();
            var trace = entries.ToArray();
            pending.Clear();
            entries.Clear();
            Enqueue(() =>
            {
                using var output = Begin();
                List<GroupFrame> groups = null;
                foreach (var frame in batch)
                {
                    timeline.Append(frame);
                    // Optional range changes preserve crew and terrain effects without changing timeline masks.
                    foreach (var unit in frame.objects)
                    {
                        if (!unit.mobile || unit.destroyed ||
                            recordedRadii.TryGetValue(unit.id, out int prior) && prior == unit.radius) continue;
                        recordedRadii[unit.id] = unit.radius;
                        output.Write((byte)12);
                        output.Write(16);
                        output.Write((long)frame.tick);
                        output.Write(unit.id);
                        output.Write(unit.radius);
                    }
                    // Independent blocks leave the v3 timeline readable by older players.
                    if (frame.status != null)
                        Text(output, 11, JsonUtility.ToJson(frame.status));
                    if (frame.production != null && frame.production != previousProduction)
                    {
                        Text(output, 10, JsonUtility.ToJson(new ProductionSnapshot { tick = frame.tick, items = frame.production }));
                        previousProduction = frame.production;
                    }
                    if (!SameGroups(frame.aiGroups, previousGroups))
                        (groups ??= new()).Add(new GroupFrame { tick = frame.tick, groups = frame.aiGroups });
                    previousGroups = frame.aiGroups;
                }
                if (batch.Length > 0) timeline.Drain(output);
                if (trace.Length > 0) WriteTrace(output, trace);
                if (groups != null) Text(output, 3, JsonUtility.ToJson(new Groups { frames = groups.ToArray() }));
                encoder.Append(block, false);
            });
        }

        internal Task<string> Save(string directory, long lastTick)
        {
            if (AnalysisRecording.DisplaysZeroTime(Metadata.durationSeconds))
            {
                // Release the encoder after any queued writes without publishing an archive.
                Enqueue(() => encoder.Dispose());
                return Complete(tail, null);
            }
            Flush();
            Metadata.triggerTick = Metadata.pauseTick = lastTick;
            string path = Path.Combine(directory, $"debug-{Metadata.utc}-{Metadata.id}.br");
            Enqueue(() =>
            {
                using var output = Begin();
                Text(output, 7, JsonUtility.ToJson(Metadata));
                output.Write((byte)8);
                output.Write(4);
                output.Write(timeline.Count);
                encoder.Append(block, true);
                encoder.Dispose();
                Directory.CreateDirectory(directory);
                using (var file = new FileStream(path + ".partial", FileMode.Create, FileAccess.Write, FileShare.None))
                    compressed.WriteTo(file);
                File.Move(path + ".partial", path);
            });
            return Complete(tail, path);
        }

        static async Task<string> Complete(Task task, string path)
        {
            await task.ConfigureAwait(false);
            return path;
        }
    }

    internal sealed class DebugCapture : IDisposable
    {
        internal const int WindowSeconds = 30, ReviewFrames = 30;
        internal const int WindowTicks = (int)(WindowSeconds / ZConst.TICK);
        const int SampleTicks = 10, EntryLimit = 32000;
        readonly DebugMatch recording;
        readonly long firstTick;
        readonly Queue<DebugFrame> frames = new Queue<DebugFrame>();
        readonly Dictionary<int, (ZWaypoint Waypoint, Team Owner, string Label)> aiIntents = new();
        DebugUnit[] previousObjects = Array.Empty<DebugUnit>();
        readonly Dictionary<int, DebugUnit> reordered = new();
        readonly ZGame game;
        readonly ZWorld world;
        readonly ReplayPoseSampler dashcam;
        internal bool RecordingRewind => dashcam != null;
        readonly Queue<ReplayPoseFrame> visualFrames = new();
        readonly Queue<ReplayShot> visualShots = new();
        int[] territoryOwners = Array.Empty<int>();
        long lastTick = -1;
        int eventCursor;
        bool disposed;

        internal DebugCapture(ZGame game, bool capturePoses = false, DebugMatch recording = null)
        {
            this.recording = recording;
            this.game = game;
            world = game.World;
            firstTick = world.TickIndex;
            // Rewind is configured in the main menu and remains fixed for the match.
            if (capturePoses)
            {
                dashcam = new ReplayPoseSampler(ReplayPresentation.DashcamFps, compactRig: true);
                ReplayPresentation.Attach(game);
            }
            eventCursor = world.Events.Count;
            world.DebugTick += AtTick;
            world.DebugDecision += Decision;
            world.DebugAiOrder += AcceptedAiOrder;
            Application.logMessageReceived += SystemMessage;
            Sample(true);
        }

        internal bool HasModernAi => world.Bots.Any(bot => ZAiDifficulty.IsModern(bot.Difficulty));

        void AtTick(ZWorld _) => Events();

        void Events()
        {
            if (eventCursor > world.Events.Count) eventCursor = 0;
            if (eventCursor == world.Events.Count) return;
            if (!world.DuelIsReplica)
            {
                var batch = new ZEvent[world.Events.Count - eventCursor];
                world.Events.CopyTo(eventCursor, batch, 0, batch.Length);
                Add(new DebugEntry { category = "Simulation", events = batch });
                eventCursor = world.Events.Count;
                return;
            }
            List<ZEvent> visible = null;
            for (int i = eventCursor; i < world.Events.Count; i++)
            {
                var item = world.Events[i];
                if (!VisibleId(item.objId) || !VisibleId(item.otherId) || !OzFogOfWar.ContactVisible(item.x, item.y)) continue;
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

        internal void ObservePresentation()
        {
            if (dashcam == null) return;
            long tick = world.TickIndex;
            if (dashcam?.Sample(game, tick, world.DuelIsReplica) is ReplayPoseFrame pose)
            {
                visualFrames.Enqueue(pose);
                while (visualFrames.Count > ReviewFrames + 1 || visualFrames.Peek().Tick < tick - WindowTicks) visualFrames.Dequeue();
            }
            while (visualShots.Count > 0 && visualShots.Peek().Tick < tick - WindowTicks - 1200) visualShots.Dequeue();
        }

        internal void ObserveShot(ReplayShot shot)
        {
            if (dashcam == null) return;
            if (world.DuelIsReplica)
            {
                var from = ZGame.WorldToPx(shot.From); var to = ZGame.WorldToPx(shot.To);
                if (!OzFogOfWar.ContactVisible(from.x, from.y) || !OzFogOfWar.ContactVisible(to.x, to.y)) return;
            }
            if (visualShots.Count >= EntryLimit) visualShots.Dequeue();
            visualShots.Enqueue(shot);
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

        readonly ZWorld.ForceStats[] analysisForces = new ZWorld.ForceStats[8];
        readonly int[] scores = new int[9];
        int[] lastCancelledBuilds;
        double[] lastCancelledBuildSeconds;
        int analysisSeats;
        bool recordedObstacles;
        AnalysisStatus SampleStatus(long tick)
        {
            if (recording == null) return null;
            bool changed = !recordedObstacles;
            // Never expose hidden forces in a client recording.
            if (!world.DuelIsReplica)
            {
                if (analysisSeats == 0)
                    analysisSeats = world.Map.skirmish ? Math.Clamp(OzAiMapCatalog.FindSkirmishMap(game.level)?.Starts ?? 3,2,8) : 2;
                int seats = analysisSeats;
                world.ReadForceStats(analysisForces,seats,true,true);
                for (int i = 0; i < seats; i++)
                {
                    int score = (int)Math.Round(analysisForces[i].Status);
                    changed |= scores[i+1] != score;
                    scores[i+1] = score;
                }
            }
            if (!world.DuelIsReplica && (lastCancelledBuilds == null || !world.CancelledBuilds.AsSpan().SequenceEqual(lastCancelledBuilds)))
            {
                lastCancelledBuilds = (int[])world.CancelledBuilds.Clone();
                lastCancelledBuildSeconds = (double[])world.CancelledBuildSeconds.Clone();
                changed = true;
            }
            if (!changed) return null;
            var sample = new AnalysisStatus { tick = tick, scores = world.DuelIsReplica ? null : (int[])scores.Clone(),
                cancelledBuilds = world.DuelIsReplica ? null : lastCancelledBuilds,
                cancelledBuildSeconds = world.DuelIsReplica ? null : lastCancelledBuildSeconds };
            if (!recordedObstacles)
                sample.obstacles = world.Objects.Where(o => o.Type == ZWorld.DetailPropType && o.BlockTiles?.Length > 0)
                    .Select(o => o.Id).ToArray();
            recordedObstacles = true;
            return sample;
        }

        readonly List<ProductionSnapshot.Item> sampledProduction = new();
        ProductionSnapshot.Item[] lastProduction = Array.Empty<ProductionSnapshot.Item>();

        void Sample(bool force)
        {
            long tick = world.TickIndex;
            if (tick < lastTick || !force && tick - lastTick < SampleTicks) return;
            sampledProduction.Clear();
            var units = new DebugUnit[world.Objects.Count];
            int count = 0;
            bool indexed = false;
            foreach (var unit in world.Objects)
            {
                if (world.DuelIsReplica && OzFogOfWar.Covers(unit)) continue;
                DebugUnit remote = null;
                if (world.DuelIsReplica && unit.Owner == game.player && Math.Abs(tick - remoteTick) <= 45)
                    remoteUnits.TryGetValue(unit.Id, out remote);
                // The world normally keeps objects in order. Index only when removal,
                // respawn or visibility changes shift the remaining IDs.
                var previous = count < previousObjects.Length ? previousObjects[count] : null;
                if (previous?.id != unit.Id && (previous != null || indexed))
                {
                    if (!indexed)
                    {
                        reordered.Clear();
                        foreach (var item in previousObjects) reordered.Add(item.id, item);
                        indexed = true;
                    }
                    reordered.TryGetValue(unit.Id, out previous);
                }
                var record = DebugUnit.Read(unit, !world.DuelIsReplica, previous, remote,
                    unit.IsUnit && aiIntents.Count > 0 ? ActiveAiIntent(unit) : null);
                if (!world.DuelIsReplica && unit.BehaviorDodging)
                    Decision(unit, "Dodging", unit.DebugDodgeMotion());
                if (unit.IsProducer && !unit.Destroyed && unit.Building && unit.CurUnit != null &&
                    (!world.DuelIsReplica || unit.Owner == game.player))
                    sampledProduction.Add(new ProductionSnapshot.Item { id = unit.Id, type = unit.CurUnit, finish = unit.BFinal });
                units[count++] = record;
            }
            if (units.Length != count) Array.Resize(ref units, count);
            previousObjects = units;
            if (lastProduction.Length != sampledProduction.Count ||
                !sampledProduction.SequenceEqual(lastProduction))
                lastProduction = sampledProduction.ToArray();
            var frame = new DebugFrame {
                tick = tick, gameTime = world.Time, objects = units, production = lastProduction, status = SampleStatus(tick),
                territoryOwners = CaptureTerritoryOwners(),
                aiGroups = world.DuelIsReplica ? null : world.CaptureAiDecisionGroups()
            };
            recording?.Add(frame);
            frames.Enqueue(frame);
            lastTick = tick;
            while (frames.Count > 1 && frames.Peek().tick < tick - WindowTicks - SampleTicks)
                frames.Dequeue();
        }

        int[] CaptureTerritoryOwners()
        {
            var zones = world.Zones;
            int unchanged = 0;
            if (territoryOwners.Length == zones.Count)
            {
                while (unchanged < zones.Count && territoryOwners[unchanged] == (int)zones[unchanged].Owner)
                    unchanged++;
                if (unchanged == zones.Count) return territoryOwners;
            }
            // Earlier frames keep their snapshot. Copy only when ownership or the zone count changes.
            var owners = new int[zones.Count];
            Array.Copy(territoryOwners, owners, unchanged);
            for (int i = unchanged; i < owners.Length; i++) owners[i] = (int)zones[i].Owner;
            return territoryOwners = owners;
        }

        void AcceptedAiOrder(ZObject unit, string reason)
        {
            string label = reason switch
            {
                "TryRetreat" => "Retreat",
                "TryCrossfire" => "Set up crossfire",
                "Suppress fort turret" => "Suppress fort turret",
                "Cover contested flag" => "Cover contested flag",
                "Stage support before contesting flag" => "Stage flag support",
                "Capture evaluated against local threats" => "Capture flag",
                "Delay production before capture" => "Delay factory production",
                "Cover a threatened ally" => "Cover ally",
                "Take the winning fort route" => "Attack fort entrance",
                "Concentrate fire on the fort" => "Concentrate fire on the fort",
                "Take a covered position for fort fire" => "Position for fort fire",
                "Defend a production flag" => "Defend factory flag",
                "Screen a threatened production front" => "Screen factory front",
                "PlanFortSecurity" => "Guard fort",
                "Defend fort approach" => "Defend fort approach",
                "Rally before taking the tank fight" => "Rally with another tank",
                "Close on the enemy tank with support" => "Approach tank with support",
                "Take a covered angle with the leading tank" => "Take a covered firing angle",
                "Engage the tank together" => "Engage with another tank",
                "Cover a tank withdrawing from infantry" => "Cover a withdrawing tank",
                "Cover the first tank making contact" => "Cover the leading tank",
                "Reinforce an allied advance" => "Reinforce allied advance",
                "Put an idle unit on a reachable objective" => "Go to a reachable flag",
                "Delay a dangerous enemy reinforcement" => "Delay dangerous reinforcement",
                "Counterattack a fort bombardment" => "Counterattack fort bombardment",
                "Suppress the gate together" => "Suppress gate defenses",
                _ => null
            };
            if (label != null) aiIntents[unit.Id] = (unit.Waypoints[0], unit.Owner, label);
        }

        string ActiveAiIntent(ZObject unit)
        {
            var leader = unit.Leader ?? unit;
            if (!aiIntents.TryGetValue(leader.Id, out var intent)) return null;
            int index = leader.BehaviorDodging ? 1 : 0;
            if (leader.Owner == intent.Owner && !leader.Destroyed && index < leader.Waypoints.Count &&
                leader.Waypoints[index].Equals(intent.Waypoint)) return intent.Label;
            aiIntents.Remove(leader.Id);
            return null;
        }

        void Decision(ZObject unit, string category, string message)
        {
            if (category == "Order") aiIntents.Remove(unit.Id);
            Add(new DebugEntry { unit = unit.Id, category = category, message = message });
        }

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
            recording?.Add(entry);
        }

        internal DebugClip Freeze(long trigger)
        {
            Events();
            if (world.TickIndex == trigger && lastTick != trigger) Sample(true);
            return new DebugClip(firstTick, recording?.Metadata.id, frames.Where(frame => frame.tick <= trigger).ToArray(),
                dashcam == null ? null : new ReplayPresentationBatch(
                    visualFrames.Where(frame => frame.Tick >= trigger - WindowTicks && frame.Tick < trigger).TakeLast(ReviewFrames).ToArray(),
                    visualShots.Where(shot => shot.Tick <= trigger).ToArray()));
        }

        internal DebugReport RecordingInfo => recording?.Metadata;

        internal Task<string> Finish(string directory)
        {
            if (disposed || recording == null) throw new InvalidOperationException("No active Debug match.");
            Events();
            if (world.TickIndex > lastTick) Sample(true);
            Dispose();
            recording.Metadata.hasAnalysisResult = true;
            recording.Metadata.durationSeconds = world.Time;
            recording.Metadata.finished = world.GameOver;
            recording.Metadata.winner = (int)world.Winner;
            return recording.Save(directory, lastTick);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            world.DebugTick -= AtTick;
            world.DebugDecision -= Decision;
            world.DebugAiOrder -= AcceptedAiOrder;
            Application.logMessageReceived -= SystemMessage;
        }
    }

    internal sealed class DebugClip
    {
        internal readonly DebugFrame[] FramesInMemory;
        internal readonly long FirstTick;
        internal readonly string RecordingId;
        internal readonly ReplayPresentationBatch Visuals;
        internal readonly List<DebugScreenshot> Screenshots = new();

        internal DebugClip(long firstTick, string recordingId, DebugFrame[] frames, ReplayPresentationBatch visuals)
        {
            FirstTick = firstTick;
            RecordingId = recordingId;
            FramesInMemory = frames;
            Visuals = visuals;
        }

        internal DebugFrame At(long tick) => At(tick, out _);

        internal DebugFrame At(long tick, out DebugFrame next)
        {
            int lo = 0, hi = FramesInMemory.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (FramesInMemory[mid].tick <= tick) lo = mid;
                else hi = mid - 1;
            }
            next = lo + 1 < FramesInMemory.Length ? FramesInMemory[lo + 1] : null;
            return FramesInMemory[lo];
        }

        internal Task<string> Save(string directory, DebugReport report, byte[] incidentImage = null, bool preferLiveIncident = false)
        {
            report.recordingId = RecordingId;
            report.aiGroups = At(report.triggerTick).aiGroups;
            bool useLiveIncident = incidentImage?.Length > 0 &&
                (preferLiveIncident || !Screenshots.Any(shot => shot.tick == report.triggerTick));
            var screenshots = new List<DebugScreenshot>(Screenshots);
            foreach (var shot in screenshots)
                shot.file = !useLiveIncident && shot.tick == report.triggerTick ? "incident.jpg" : $"highlight-{shot.tick:D10}.jpg";
            if (useLiveIncident)
                screenshots.Insert(0, new DebugScreenshot {
                    tick = report.triggerTick, file = "incident.jpg", jpeg = incidentImage,
                    cameraPosition = report.cameraPosition, cameraRotation = report.cameraRotation, cameraFov = report.cameraFov
                });
            report.screenshots = screenshots.ToArray();
            return Task.Run(() =>
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, $"debug-{report.utc}-{report.id}.zip");
                string partial = path + ".partial";
                try
                {
                    using (var stream = new FileStream(partial, FileMode.CreateNew))
                    using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                    {
                        foreach (var shot in report.screenshots) WriteImage(zip, shot.file, shot.jpeg);
                        Write(zip, "report.json", JsonUtility.ToJson(report));
                    }
                    File.Move(partial, path);
                    return path;
                }
                finally { DeleteTemporary(partial); }
            });
        }

        static void WriteImage(ZipArchive zip, string name, byte[] bytes)
        {
            using var image = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
            image.Write(bytes, 0, bytes.Length);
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

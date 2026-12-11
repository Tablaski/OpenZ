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
        internal string positioningIntent;

        internal static DebugUnit Read(ZObject unit, bool inspect, DebugUnit previous = null, DebugUnit remote = null,
            string aiIntent = null, bool describeTarget = true)
        {
            bool mobile = unit.IsUnit, destroyed = unit.Destroyed;
            inspect &= mobile;
            var waypoint = mobile && unit.Waypoints.Count > 0 ? unit.Waypoints[0] : ZWaypoint.Cleared;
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
                previous.type == unit.Type && previous.mobile == mobile && previous.destroyed == destroyed && previous.radius == radius &&
                previous.heading == heading && previous.order == order && previous.target == target && previous.intent == intent &&
                previous.positioningIntent == positioningIntent &&
                previous.goalX == goalX && previous.goalY == goalY && previous.wait == wait && previous.heldBy == heldBy &&
                previous.reason == reason && previous.replans == replans && ReferenceEquals(previous.route, route))
                return previous;
            return new DebugUnit
            {
                id = unit.Id, x = unit.CenterX, y = unit.CenterY, owner = owner,
                hp = unit.Health, maxHp = unit.MaxHealth, type = unit.Type, mobile = mobile, radius = radius,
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
    internal sealed class DebugFrame
    {
        public long tick;
        public double gameTime;
        public DebugUnit[] objects;
        public int[] territoryOwners;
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
    internal sealed class DebugReport
    {
        public int schema = 2, seat, droppedEntries;
        public string id, utc, match, version, build, commit, builtUtc, buildGuid, map, mapHash, seed, mode, role, description;
        public bool buildDirty;
        public int generatorVersion, generatorFactoryLevel, generatorStartingVehicles;
        public int generatorVehicleFactoryLevel, generatorRobotFactoryLevel, generatorFortLevel;
        public int[] generatorFortTurrets, generatorStartingVehicleSlots;
        public string[] generatorFortTurretTypes, generatorStartingVehicleTypes;
        public string[] categories, bots;
        public DebugPlayerAi[] aiOpponentsByPlayer;
        public string unityVersion, platform, operatingSystem, graphicsApi, graphicsDevice;
        public DebugBattleSettings battle;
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
        public bool playerBalancingAvailable, playerBalancingEnabled;
        public bool smootherPathing, friendlyUnitsOverlap, fastUnitsOvertake, enemyStrikeGroups, highGroundRange;
        public bool ai2026TacticalGroups, ai2026GrenadeTactics, ai2026ObservedApproaches;
        public bool ai2026InitialRush;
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

    internal sealed class DebugCapture : IDisposable
    {
        internal const int WindowSeconds = 60;
        internal const int WindowTicks = (int)(WindowSeconds / ZConst.TICK);
        const int SampleTicks = 10, FrameLimit = WindowTicks / SampleTicks + 10, EntryLimit = 32000;
        readonly Queue<DebugFrame> frames = new Queue<DebugFrame>();
        readonly Queue<DebugEntry> entries = new Queue<DebugEntry>();
        readonly Dictionary<int, (ZWaypoint Waypoint, Team Owner, string Label)> aiIntents = new();
        Dictionary<int, DebugUnit> previousObjects = new Dictionary<int, DebugUnit>();
        Dictionary<int, DebugUnit> nextObjects = new Dictionary<int, DebugUnit>();
        readonly ZGame game;
        readonly ZWorld world;
        ReplayPoseSampler dashcam;
        readonly Queue<ReplayPoseFrame> visualFrames = new();
        readonly Queue<ReplayShot> visualShots = new();
        readonly LinkedList<(long Tick, DuelDelta Delta)> replayStates = new();
        readonly Func<ZObject, bool> replayVisibility;
        DuelReplica.CaptureBuffer replayCapture;
        long replayCheckpoint = -1;
        int[] territoryOwners = Array.Empty<int>();
        long lastTick = -1;
        int eventCursor, dropped;
        bool disposed;

        internal DebugCapture(ZGame game, bool capturePoses = false)
        {
            this.game = game;
            world = game.World;
            if (world.DuelIsReplica) replayVisibility = unit => !OzFogOfWar.Covers(unit);
            SetReplayRecording(capturePoses && OzBattleOptions.DebugReplayRecording);
            eventCursor = world.Events.Count;
            world.DebugTick += AtTick;
            world.DebugDecision += Decision;
            world.DebugAiOrder += AcceptedAiOrder;
            Application.logMessageReceived += SystemMessage;
            Sample(true);
        }

        internal bool SetReplayRecording(bool enabled)
        {
            if ((dashcam != null) == enabled) return false;
            if (enabled)
            {
                dashcam = new ReplayPoseSampler(ReplayPresentation.DashcamFps);
                ReplayPresentation.Attach(game);
                replayCapture = new DuelReplica.CaptureBuffer();
            }
            else
            {
                dashcam = null;
                replayCapture = null;
                replayCheckpoint = -1;
                visualFrames.Clear(); visualFrames.TrimExcess();
                visualShots.Clear(); visualShots.TrimExcess();
                replayStates.Clear();
            }
            return true;
        }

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

        internal void ObservePresentation()
        {
            if (dashcam == null) return;
            long tick = world.TickIndex;
            if (dashcam?.Sample(game, tick, world.DuelIsReplica) is ReplayPoseFrame pose)
            {
                visualFrames.Enqueue(pose);
                while (visualFrames.Count > 1 && visualFrames.Peek().Tick < tick - WindowTicks - SampleTicks) visualFrames.Dequeue();
            }
            while (visualShots.Count > 0 && visualShots.Peek().Tick < tick - WindowTicks - 1200) visualShots.Dequeue();
            ObserveReplayState(tick, 20);
        }

        void ObserveReplayState(long tick, int interval)
        {
            if (replayCapture == null || replayStates.Last != null && tick - replayStates.Last.Value.Tick < interval) return;
            try
            {
                bool full = replayCheckpoint < 0 || tick - replayCheckpoint >= 700;
                replayStates.AddLast((tick, replayCapture.CaptureDashcam(world, full, replayVisibility)));
                if (!full) return;
                replayCheckpoint = tick;
                var baseline = replayStates.First;
                for (var node = baseline.Next; node != null && node.Value.Tick <= tick - WindowTicks; node = node.Next)
                    if (node.Value.Delta.Full) baseline = node;
                while (replayStates.First != baseline) replayStates.RemoveFirst();
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is InvalidOperationException || ex is OverflowException)
            {
                UnityEngine.Debug.LogWarning("Debug replay state unavailable: " + ex.Message);
                replayCapture = null;
                replayStates.Clear();
            }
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

        void Sample(bool force)
        {
            long tick = world.TickIndex;
            if (tick < lastTick || !force && tick - lastTick < SampleTicks) return;
            var units = new DebugUnit[world.Objects.Count];
            int count = 0;
            nextObjects.Clear();
            foreach (var unit in world.Objects)
            {
                if (world.DuelIsReplica && OzFogOfWar.Covers(unit)) continue;
                DebugUnit remote = null;
                if (world.DuelIsReplica && unit.Owner == game.player && Math.Abs(tick - remoteTick) <= 45)
                    remoteUnits.TryGetValue(unit.Id, out remote);
                previousObjects.TryGetValue(unit.Id, out var previous);
                var record = DebugUnit.Read(unit, !world.DuelIsReplica, previous, remote, ActiveAiIntent(unit));
                if (!world.DuelIsReplica && unit.BehaviorDodging)
                    Decision(unit, "Dodging", unit.DebugDodgeMotion());
                nextObjects.Add(unit.Id, record);
                units[count++] = record;
            }
            (previousObjects, nextObjects) = (nextObjects, previousObjects);
            if (units.Length != count) Array.Resize(ref units, count);
            frames.Enqueue(new DebugFrame {
                tick = tick, gameTime = world.Time, objects = units,
                territoryOwners = CaptureTerritoryOwners()
            });
            lastTick = tick;
            while (frames.Count > 1 && (frames.Count > FrameLimit || frames.Peek().tick < tick - WindowTicks - SampleTicks))
                frames.Dequeue();
            while (entries.Count > 0 && entries.Peek().tick < tick - WindowTicks) entries.Dequeue();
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
            if (entries.Count == EntryLimit) { entries.Dequeue(); dropped++; }
            entries.Enqueue(entry);
        }

        internal DebugClip Freeze(long trigger)
        {
            Events();
            if (world.TickIndex == trigger && lastTick != trigger) Sample(true);
            if (world.TickIndex == trigger) ObserveReplayState(trigger, 1);
            var copy = frames.Where(frame => frame.tick <= trigger).ToArray();
            return new DebugClip(copy, entries.Where(item => item.tick >= trigger - WindowTicks && item.tick <= trigger).ToArray(), dropped,
                dashcam == null ? null : new ReplayPresentationBatch(visualFrames.Where(frame => frame.Tick <= trigger).ToArray(),
                    visualShots.Where(shot => shot.Tick <= trigger).ToArray()),
                dashcam == null ? null : replayStates.Where(state => state.Tick <= trigger).ToArray(), OzBattleOptions.DebugReplayRecording);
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
        [Serializable] sealed class Entries { public DebugEntry[] entries; }
        internal readonly DebugFrame[] FramesInMemory;
        internal readonly DebugEntry[] Trace;
        internal readonly int Dropped;
        internal readonly ReplayPresentationBatch Visuals;
        readonly (long Tick, DuelDelta Delta)[] replayStates;
        readonly bool replayEnabled;
        DuelDelta incident;

        internal DebugClip(DebugFrame[] frames, DebugEntry[] trace, int dropped, ReplayPresentationBatch visuals = null,
            (long Tick, DuelDelta Delta)[] states = null, bool replayEnabled = false)
        {
            FramesInMemory = frames;
            Trace = trace;
            Dropped = dropped;
            Visuals = visuals;
            replayStates = states;
            this.replayEnabled = replayEnabled;
        }

        internal void CaptureIncident(ZWorld world, long tick)
        {
            if (!replayEnabled || incident != null || world.DuelIsReplica || world.TickIndex != tick) return;
            try { incident = new DuelReplica.CaptureBuffer(false).CaptureDelta(world, true); }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is InvalidOperationException || ex is OverflowException)
            { UnityEngine.Debug.LogWarning("Native debug incident state unavailable: " + ex.GetType().Name); }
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

        internal Task<string> Save(string directory, DebugReport report, string grid, string rules, ReplayHeader header,
            string combatDynamics = null, byte[] incidentImage = null, string brotliDirectory = null)
        {
            return Task.Run(async () =>
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, $"debug-{report.utc}-{report.id}.zip");
                string partial = path + ".partial";
                string replay = path + ".ozreplay";
                string dashcam = path + ".dashcam";
                try
                {
                    if (header != null) await WriteReplay(replay, header, report);
                    if (header != null && replayStates?.Length > 1 && Visuals?.Frames.Length > 0)
                        try { await WriteDashcam(dashcam, header, report, brotliDirectory); }
                        catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is InvalidOperationException || ex is OverflowException)
                        {
                            DeleteTemporary(dashcam);
                            UnityEngine.Debug.LogWarning("Debug dashcam could not be exported: " + ex.Message);
                        }
                    using (var stream = new FileStream(partial, FileMode.CreateNew))
                    using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                    {
                        Write(zip, "report.json", JsonUtility.ToJson(report, true));
                        Write(zip, "map.json", grid);
                        if (!string.IsNullOrEmpty(rules)) Write(zip, "rules.json", rules);
                        if (!string.IsNullOrEmpty(combatDynamics)) Write(zip, "combat-dynamics.json", combatDynamics);
                        WriteCompact(zip, "timeline.bin", brotliDirectory, stream => DebugTimelineCodec.Write(stream, FramesInMemory));
                        string trace = JsonUtility.ToJson(new Entries { entries = Trace });
                        WriteCompact(zip, "trace.json", brotliDirectory, stream =>
                        {
                            using var output = new StreamWriter(stream, new UTF8Encoding(false), 4096, true);
                            output.Write(trace);
                        });
                        if (incidentImage?.Length > 0)
                        {
                            using var screenshot = zip.CreateEntry("incident.jpg", CompressionLevel.NoCompression).Open();
                            screenshot.Write(incidentImage, 0, incidentImage.Length);
                        }
                        if (File.Exists(replay))
                        {
                            using var entry = zip.CreateEntry("incident.ozreplay", CompressionLevel.NoCompression).Open();
                            using var source = File.OpenRead(replay);
                            await source.CopyToAsync(entry);
                        }
                        if (File.Exists(dashcam))
                        {
                            using var entry = zip.CreateEntry("dashcam.ozreplay", CompressionLevel.NoCompression).Open();
                            using var source = File.OpenRead(dashcam);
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
                    DeleteTemporary(dashcam);
                    DeleteTemporary(dashcam + ".partial");
                }
            });
        }

        static void WriteCompact(ZipArchive zip, string name, string brotliDirectory, Action<Stream> encode)
        {
            using var raw = new MemoryStream();
            encode(raw);
            if (DebugBrotli.TryCompress(brotliDirectory, raw.GetBuffer(), (int)raw.Length, out var packed))
            {
                using var nativeEntry = zip.CreateEntry(name + ".br", CompressionLevel.NoCompression).Open();
                nativeEntry.Write(packed.Array, packed.Offset, packed.Count);
                return;
            }
            using var compressed = new MemoryStream();
            try
            {
                using var brotli = new BrotliStream(compressed, CompressionLevel.Optimal, true);
                raw.WriteTo(brotli);
            }
            catch (Exception ex) when (ex is PlatformNotSupportedException || ex is DllNotFoundException ||
                ex is EntryPointNotFoundException || ex is TypeInitializationException)
            {
                using var fallback = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
                raw.WriteTo(fallback);
                return;
            }
            using var entry = zip.CreateEntry(name + ".br", CompressionLevel.NoCompression).Open();
            compressed.Position = 0;
            compressed.CopyTo(entry);
        }

        async Task WriteReplay(string path, ReplayHeader header, DebugReport report)
        {
            if (incident == null) return;
            var writer = new ReplayWriter(path, header, CompressionLevel.Optimal);
            try
            {
                var events = Trace.Where(item => item.tick == report.triggerTick && item.events != null)
                    .SelectMany(item => item.events).Take(DuelEventCodec.MaxEvents).ToArray();
                if (!writer.TryAppend(report.triggerTick, ReplayBlockKind.Start,
                    () => ReplayRecorder.Encode(1, true, incident.Changed, null, events, null)))
                    throw new IOException("Unable to queue the incident state.");
            }
            finally { writer.Finish(report.triggerTick, ReplayOutcome.Unknown); await writer.Completion; }
        }

        async Task WriteDashcam(string path, ReplayHeader header, DebugReport report, string brotliDirectory)
        {
            var baseline = new Dictionary<int, byte[]>();
            var combatTrace = Trace.Where(item => item.events != null).OrderBy(item => item.tick).ToArray();
            int pose = 0, shot = 0, entry = 0;
            long sequence = 0;
            var writer = new ReplayWriter(path, header, compact: true, brotliDirectory: brotliDirectory);
            try
            {
                foreach (var (tick, delta) in replayStates)
                {
                    if (sequence == 0)
                    {
                        if (delta.Full) baseline.Clear();
                        foreach (var pair in delta.Changed) baseline[pair.Key] = pair.Value;
                        foreach (int id in delta.Removed) baseline.Remove(id);
                        if (tick < report.firstTick) continue;
                    }
                    bool start = sequence == 0;
                    bool full = start || delta.Full;
                    var records = start ? baseline : delta.Changed;
                    var frames = new List<ReplayPoseFrame>();
                    var shots = new List<ReplayShot>();
                    var events = new List<ZEvent>();
                    while (pose < Visuals.Frames.Length && Visuals.Frames[pose].Tick <= tick)
                    {
                        var frame = Visuals.Frames[pose++];
                        if (frame.Tick >= report.firstTick) frames.Add(frame);
                    }
                    while (shot < Visuals.Shots.Length && Visuals.Shots[shot].Tick <= tick)
                    {
                        var effect = Visuals.Shots[shot++];
                        if (effect.Tick + effect.Duration / ZConst.TICK >= report.firstTick) shots.Add(effect);
                    }
                    while (entry < combatTrace.Length && combatTrace[entry].tick <= tick)
                    {
                        var item = combatTrace[entry++];
                        if (item.tick >= report.firstTick)
                            foreach (var combat in item.events)
                                if (events.Count < DuelEventCodec.MaxEvents) events.Add(combat);
                    }
                    var batch = new ReplayPresentationBatch(frames.ToArray(), shots.Take(DuelEventCodec.MaxEvents).ToArray());
                    long currentSequence = ++sequence;
                    var kind = start ? ReplayBlockKind.Start : full ? ReplayBlockKind.Checkpoint : ReplayBlockKind.Delta;
                    while (!writer.TryAppend(tick, kind, () => ReplayRecorder.Encode(currentSequence, full, records,
                        full ? null : delta.Removed, events.ToArray(), null, batch)))
                    {
                        if (writer.Completion.IsCompleted) { await writer.Completion; throw new IOException("Debug replay writer closed."); }
                        await Task.Delay(10);
                    }
                }
            }
            finally { writer.Finish(replayStates[replayStates.Length - 1].Tick, ReplayOutcome.Unknown); await writer.Completion; }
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

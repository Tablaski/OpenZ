using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using OpenZ.Multiplayer;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Replay
{
    /// <summary>Observes presentation state on the main thread and hands immutable records to the archive writer.</summary>
    [AddComponentMenu("")]
    internal sealed class ReplayRecorder : MonoBehaviour
    {
        const int SampleTicks = 10;
        const int CheckpointTicks = 700;
        static ReplayRecorder active;

        readonly List<ZEvent> pendingEvents = new List<ZEvent>();
        readonly List<ReplayPoseFrame> pendingPoses = new();
        readonly List<ReplayShot> pendingShots = new();
        ReplayPoseSampler sampler;
        readonly (string Json, long Tick)[] remoteViews = new (string, long)[8];
        ZGame game;
        ZWorld world;
        ReplayWriter writer;
        DuelReplica.CaptureBuffer soloCapture;
        long lastTick = -1, lastCheckpoint = -1;
        long recordedSequence;
        long observedWorldTick;
        double menuTickOffset;
        int observedFactory = -1;
        bool observedFactoryList;
        bool wantsRecording, newSegment;
        ReplayOutcome outcome;
        ReplayEntry notes;

        internal static string DirectoryPath => Path.Combine(Application.persistentDataPath, "OpenZ-VK", "Replays");
        internal static string BrotliDirectory => Path.Combine(Application.streamingAssetsPath, DebugBrotli.FolderName);
        internal static bool Recording(ZGame game) => active && active.game == game && active.wantsRecording && active.writer != null;
        internal static bool CanRecord(ZGame game) => game && game.World != null && !game.World.GameOver &&
            !game.World.DuelIsReplica && !OzUnitEditor.Active &&
            (!DuelRuntime.Active || DuelRuntime.I.IsHost && DuelRuntime.I.Playing);

        internal static void Toggle(ZGame game)
        {
            if (!CanRecord(game)) return;
            if (!active || active.game != game || active.world != game.World)
            {
                if (active) active.FinalizeRecording();
                active = game.gameObject.AddComponent<ReplayRecorder>();
                active.game = game;
                active.world = game.World;
                ReplayPresentation.Attach(game);
            }
            if (active.wantsRecording)
            {
                if (!active.newSegment && (active.pendingPoses.Count > 0 || active.pendingShots.Count > 0)) active.SampleLocal(true);
                active.wantsRecording = false;
                active.pendingEvents.Clear();
                active.pendingPoses.Clear();
                active.pendingShots.Clear();
                active.sampler.Reset();
                return;
            }
            if (active.writer?.Completion.IsFaulted == true)
            {
                active.ReportWriteError();
                active.writer = null;
            }
            if (active.writer == null) active.BeginArchive();
            active.newSegment = true;
            active.observedWorldTick = active.world.TickIndex;
            active.observedFactory = -1;
            active.observedFactoryList = false;
            active.wantsRecording = true;
        }

        internal static void ObservePresentation(ZGame game)
        {
            if (!Recording(game) || active.world != game.World) return;
            if (active.sampler.Sample(game, active.TimelineTick, false) is ReplayPoseFrame pose)
            {
                if (active.pendingPoses.Count >= active.sampler.FramesPerSecond)
                {
                    active.pendingPoses.Clear();
                    active.pendingShots.Clear();
                    active.newSegment = true;
                }
                active.pendingPoses.Add(pose);
            }
            if (!DuelRuntime.Active || game.World.GameOver) active.SampleLocal(game.World.GameOver);
            if (game.World.GameOver && active.lastTick >= active.TimelineTick) active.FinalizeRecording();
        }

        internal static void ObserveShot(ZGame game, ReplayShot shot)
        {
            if (!Recording(game) || active.pendingShots.Count == DuelEventCodec.MaxEvents) return;
            active.pendingShots.Add(new ReplayShot(active.TimelineTick, shot.Kind, shot.From, shot.To, shot.Duration, shot.ArcHeight));
        }

        internal static void ObserveRemoteView(ZGame game, DuelRuntime.GhostFrame frame)
        {
            if (!Recording(game)) return;
            string json = JsonUtility.ToJson(frame);
            if (Encoding.UTF8.GetByteCount(json) <= 40 * 1024) active.remoteViews[frame.Seat] = (json, game.World.TickIndex);
        }

        void BeginArchive()
        {
            var map = Resources.Load<TextAsset>($"OpenZ/Maps/{game.level}_grid");
            using var sha = SHA256.Create();
            string mapHash = map ? BitConverter.ToString(sha.ComputeHash(map.bytes)).Replace("-", "") : "";
            var custom = OzPortfolioLibrary.Find(game.level);
            if (custom != null) mapHash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(custom.RecordingFingerprintInput()))).Replace("-", "");
            var mapName = custom?.title ?? OzAiMapGallery.Definition(game.level)?.Name ?? game.level;
            var mode = world.Map.skirmish ? ReplayMode.Skirmish : DuelRuntime.Active ? ReplayMode.Multiplayer : ReplayMode.Solo;
            // A resumed REC segment shares its archive's original target rate.
            sampler = new ReplayPoseSampler(OzBattleOptions.ReplayFps);
            var header = new ReplayHeader(Guid.NewGuid(), DateTime.UtcNow, game.level, mapName, mapHash,
                DuelReplica.ReplaySchema(game.level), OzForkVersion.Number, mode, (byte)game.player,
                world.DisableFortMegaMortar, world.ReplaceFortTurrets, world.OpenZFortDefense, (byte)sampler.FramesPerSecond, world.NoFortMissiles, world.ManualOpening, world.FortMissileNerf1996);
            notes = new ReplayEntry { Path = Path.Combine(DirectoryPath, header.MatchId.ToString("N") + ".ozreplay"),
                Details = new ReplayDetails { session = DuelRuntime.Active ? DuelRuntime.I.DebugMatchId : null } };
            writer = new ReplayWriter(notes.Path, header, compact: true, brotliDirectory: BrotliDirectory);
            if (notes.Details.session != null)
                try { ReplayLibrary.Save(notes); }
                catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { Debug.LogWarning("Replay metadata could not be saved: " + ex.Message); }
            soloCapture = null;
            lastTick = lastCheckpoint = -1;
            recordedSequence = 0;
            menuTickOffset = 0;
        }

        internal static void ObserveEvents(ZGame game)
        {
            if (!active || active.game != game || active.world != game.World || active.writer == null) return;
            if (active.writer.Completion.IsFaulted)
            {
                active.ReportWriteError();
                active.wantsRecording = false;
                active.writer = null;
                active.pendingEvents.Clear();
                active.pendingPoses.Clear();
                active.pendingShots.Clear();
                return;
            }
            if (active.wantsRecording)
            {
                var events = game.World.Events;
                if (events.Count > DuelEventCodec.MaxEvents - active.pendingEvents.Count)
                {
                    active.newSegment = true;
                    active.pendingEvents.Clear();
                }
                else active.pendingEvents.AddRange(events);
            }
            if (game.World.GameOver && !active.wantsRecording)
                active.FinalizeRecording();
        }

        void SampleLocal(bool final)
        {
            bool menuChanged = !DuelRuntime.Active && ObserveLocalMenus();
            long tick = TimelineTick;
            if (tick < lastTick || (!newSegment && !final && !menuChanged && tick - lastTick < SampleTicks)) return;
            if (!PrepareFrame()) return;
            try
            {
                soloCapture ??= new DuelReplica.CaptureBuffer();
                bool checkpoint = final || IsCheckpoint(tick);
                var delta = soloCapture.CaptureDelta(world, checkpoint);
                Queue(tick, delta.Changed, delta.Removed, checkpoint);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is ArgumentException || ex is OverflowException)
            {
                Debug.LogWarning("Replay capture stopped: " + ex.Message);
                FinalizeRecording();
            }
        }

        bool ObserveLocalMenus()
        {
            long worldTick = world.TickIndex;
            var hud = OpenZHud.I;
            int factory = hud && hud.Production ? hud.Production.Building?.Id ?? -1 : -1;
            bool factoryList = hud && hud.GhostFactoryListOpen;
            bool changed = factory != observedFactory || factoryList != observedFactoryList;
            // A production menu can stay open while solo simulation runs slowly or is frozen.
            if (observedFactory >= 0 || observedFactoryList)
                menuTickOffset += Time.unscaledDeltaTime / ZConst.TICK - (worldTick - observedWorldTick);
            observedWorldTick = worldTick;
            observedFactory = factory;
            observedFactoryList = factoryList;
            return changed;
        }

        long TimelineTick => world.TickIndex + (long)Math.Round(menuTickOffset);

        internal static long NoteTick(ZGame game) => Recording(game) ? active.TimelineTick : game.World.TickIndex;

        // Both host transports already own an immutable delta. Only checkpoints need a copy of the record index.
        internal static void ObserveHostState(ZGame game, DuelDelta delta, IDictionary<int, byte[]> fullState)
        {
            if (!active || !active.wantsRecording || active.writer == null || active.game != game || active.world != game.World ||
                game.World.GameOver) return;
            long tick = game.World.TickIndex;
            if (!active.PrepareFrame()) return;
            bool checkpoint = active.IsCheckpoint(tick) || delta.Full;
            var changed = checkpoint && !delta.Full ? new Dictionary<int, byte[]>(fullState) : delta.Changed;
            if (checkpoint && !delta.Full) DuelReplica.CompactRockCheckpoint(game.World, changed);
            active.Queue(tick, changed, checkpoint ? null : delta.Removed, checkpoint);
        }

        bool IsCheckpoint(long tick) => newSegment || tick - lastCheckpoint >= CheckpointTicks;

        bool PrepareFrame()
        {
            if (writer.CanAccept) return true;
            newSegment = true;
            pendingEvents.Clear();
            pendingPoses.Clear();
            pendingShots.Clear();
            return false;
        }

        void Queue(long tick, Dictionary<int, byte[]> changed, List<int> removed, bool checkpoint)
        {
            var kind = newSegment ? ReplayBlockKind.Start : checkpoint ? ReplayBlockKind.Checkpoint : ReplayBlockKind.Delta;
            var events = pendingEvents.Count == 0 ? Array.Empty<ZEvent>() : pendingEvents.ToArray();
            pendingEvents.Clear();
            long sequence = recordedSequence + 1;
            var perspective = DuelRuntime.I?.CaptureGhostPose((int)game.player - 1, game.player);
            var poses = pendingPoses.ToArray();
            var shots = pendingShots.ToArray();
            pendingPoses.Clear();
            pendingShots.Clear();
            string[] guestViews = null;
            byte seats = 0;
            for (int seat = 0; seat < remoteViews.Length; seat++)
            {
                var (json, at) = remoteViews[seat];
                if (json == null || tick - at > 100) continue;
                (guestViews ??= new string[8])[seat] = json;
                seats |= (byte)(1 << seat);
            }
            var batch = new ReplayPresentationBatch(poses, shots, guestViews, seats);
            if (writer.TryAppend(tick, kind, () => Encode(sequence, checkpoint, changed, removed, events, perspective, batch)))
            {
                lastTick = tick;
                if (checkpoint) lastCheckpoint = tick;
                recordedSequence = sequence;
                newSegment = false;
            }
            else newSegment = true;
        }

        internal static byte[] Encode(long sequence, bool checkpoint, Dictionary<int, byte[]> records, List<int> removed,
            ZEvent[] events, DuelRuntime.GhostFrame perspective, ReplayPresentationBatch batch = null)
        {
            // The replay container owns its version. The adapter identifies its world schema in the metadata.
            IReadOnlyList<int> removals = removed != null ? removed : (IReadOnlyList<int>)Array.Empty<int>();
            long stateLength = 25 + removals.Count * (long)sizeof(int);
            foreach (var record in records.Values) stateLength += sizeof(int) * 2L + record.Length;
            long length = sizeof(int) + stateLength + sizeof(ushort) + events.Length * (long)DuelEventCodec.RecordBytes;
            string ghost = perspective == null ? null : JsonUtility.ToJson(perspective);
            if (ghost != null && (Encoding.UTF8.GetByteCount(ghost) > 40 * 1024 || length + Encoding.UTF8.GetByteCount(ghost) + 5 > ReplayArchive.MaxPayload))
                ghost = null;
            if (length > ReplayArchive.MaxPayload) throw new InvalidDataException("Replay state is too large.");
            using var stream = new MemoryStream((int)length);
            using var output = new BinaryWriter(stream);
            output.Write((int)stateLength);
            DuelDeltaCodec.Write(output, sequence, sequence - 1, checkpoint, records, removals);
            DuelEventCodec.Write(output, events);
            if (ghost != null || batch != null) output.Write(ghost ?? "");
            batch?.Write(output);
            if (stream.Length > ReplayArchive.MaxPayload) throw new InvalidDataException("Replay picture data is too large.");
            return stream.ToArray();
        }

        internal static void LocalSurrender(ZGame game)
        {
            if (active && active.game == game && active.world == game.World && active.writer != null)
                active.outcome = ReplayOutcome.Surrendered;
        }

        internal static void AddLiveNote(ZGame game, long tick, string value, bool comment)
        {
            if (!Recording(game)) throw new InvalidOperationException("The recording has ended.");
            if (active.notes.Details.notes.Count >= 1000) throw new InvalidOperationException("This recording has reached its note limit.");
            var note = new ReplayNote { tick = tick, text = value, comment = comment };
            active.notes.Details.notes.Add(note);
            try { ReplayLibrary.Save(active.notes); }
            catch { active.notes.Details.notes.Remove(note); throw; }
        }

        void FinalizeRecording()
        {
            if (writer == null) return;
            if (outcome == ReplayOutcome.Unknown)
            {
                if (world.SkirmishEliminated(game.player)) outcome = ReplayOutcome.Lost;
                else if (!world.GameOver) outcome = ReplayOutcome.Exit;
                else if (world.Winner == Team.Neutral) outcome = ReplayOutcome.Draw;
                else outcome = world.Winner == game.player ? ReplayOutcome.Won : ReplayOutcome.Lost;
            }
            writer.Finish(TimelineTick, outcome);
            // Report errors even when the scene exits before the worker completes.
            var task = writer.Completion;
            _ = task.ContinueWith(failed => Debug.LogWarning("Replay could not be saved: " + failed.Exception.GetBaseException().Message),
                System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
            writer = null;
            wantsRecording = false;
            pendingEvents.Clear();
            pendingPoses.Clear();
            pendingShots.Clear();
            sampler.Reset();
            Array.Clear(remoteViews, 0, remoteViews.Length);
        }

        void ReportWriteError() => Debug.LogWarning("Replay could not be saved: " + writer.Completion.Exception.GetBaseException().Message);

        void OnDestroy()
        {
            FinalizeRecording();
            if (active == this) active = null;
        }
    }
}

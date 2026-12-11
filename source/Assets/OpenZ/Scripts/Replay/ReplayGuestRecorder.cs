using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using OpenZ.Multiplayer;
using UnityEngine;

namespace OpenZ.Replay
{
    // The guest's opt-in controls both the local POV file and sharing it with the recording host.
    internal sealed class ReplayGuestRecorder : MonoBehaviour
    {
        ZGame game;
        BlockingCollection<(long Tick, string View)> frames;
        Task completion;

        internal static bool Available(ZGame game) => game && !game.Replay && game.World != null && !game.World.GameOver &&
            DuelRuntime.I && DuelRuntime.I.GuestReplaySeat(game);

        internal static bool Recording(ZGame game) => game && game.TryGetComponent<ReplayGuestRecorder>(out var recorder) && recorder.Active;

        bool Active => frames != null && !frames.IsAddingCompleted && !completion.IsCompleted;

        internal static void Toggle(ZGame game)
        {
            if (!Available(game)) return;
            if (!game.TryGetComponent<ReplayGuestRecorder>(out var recorder)) recorder = game.gameObject.AddComponent<ReplayGuestRecorder>();
            if (recorder.Active) recorder.Finish();
            else recorder.StartRecording(game);
        }

        void StartRecording(ZGame owner)
        {
            game = owner;
            var queue = new BlockingCollection<(long, string)>(32);
            var runtime = DuelRuntime.I;
            string directory = Path.Combine(ReplayRecorder.DirectoryPath, "Perspectives");
            string name = $"pov-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.ozpov";
            string map = game.level;
            string match = runtime.DebugMatchId ?? "";
            int seat = (int)game.player - 1;
            frames = queue;
            completion = Task.Run(() => Write(queue, directory, name, map, match, seat));
        }

        internal static void Observe(ZGame game, DuelRuntime.GhostFrame frame)
        {
            if (Recording(game) && game.TryGetComponent<ReplayGuestRecorder>(out var recorder))
                recorder.frames.TryAdd((game.World.TickIndex, JsonUtility.ToJson(frame)));
        }

        static void Write(BlockingCollection<(long Tick, string View)> queue, string directory, string name, string map, string match, int seat)
        {
            string file = Path.Combine(directory, name);
            try
            {
                Directory.CreateDirectory(directory);
                using (var stream = new FileStream(file + ".partial", FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(0x50565A4F); // OZVP
                    writer.Write((ushort)1);
                    writer.Write(map); writer.Write(match); writer.Write((byte)seat);
                    foreach (var frame in queue.GetConsumingEnumerable()) { writer.Write(frame.Tick); writer.Write(frame.View); }
                }
                File.Move(file + ".partial", file);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogWarning("Player perspective could not be saved: " + ex.Message);
            }
        }

        void Update() { if (frames != null && (!game || !Available(game))) Finish(); }
        void Finish() { frames?.CompleteAdding(); frames = null; }
        void OnDestroy() => Finish();

        internal static List<(long Tick, string View)>[] ReadLocalTracks(ReplayEntry replay, System.Threading.CancellationToken cancellation)
        {
            var result = new List<(long, string)>[8];
            if (!Guid.TryParseExact(replay.Details?.session, "N", out _)) return result;
            string directory = Path.Combine(Path.GetDirectoryName(replay.Path), "Perspectives");
            if (!Directory.Exists(directory)) return result;
            foreach (string file in Directory.EnumerateFiles(directory, "*.ozpov"))
            {
                cancellation.ThrowIfCancellationRequested();
                try
                {
                    using var stream = File.OpenRead(file);
                    if (stream.Length > 128 * 1024 * 1024) continue;
                    using var reader = new BinaryReader(stream);
                    if (reader.ReadInt32() != 0x50565A4F || reader.ReadUInt16() != 1 ||
                        reader.ReadString() != replay.Header.MapId || reader.ReadString() != replay.Details.session) continue;
                    int seat = reader.ReadByte();
                    if (seat >= result.Length) continue;
                    var track = result[seat] ??= new List<(long, string)>();
                    while (stream.Position < stream.Length)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        long tick = reader.ReadInt64();
                        string view = reader.ReadString();
                        if (tick >= replay.First && tick <= replay.End && view.Length <= 40 * 1024) track.Add((tick, view));
                    }
                }
                catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { }
            }
            foreach (var track in result) track?.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            return result;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenZ.Experimental;
using OpenZ.Multiplayer;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ.Replay
{
    internal sealed class ReplayPlayback : MonoBehaviour
    {
        static ReplayEntry pending;
        ZGame game;
        RtsCamera cameraView;
        Camera lens;
        float originalFov;
        DuelRuntime.GhostFrame perspective;
        int current = -1;
        double position;
        readonly HashSet<int> unavailableViews = new HashSet<int>();

        internal ReplayEntry Entry { get; private set; }
        internal ReplayTimeline Timeline { get; private set; }
        internal long Tick => (long)position;
        internal bool Playing { get; private set; }
        internal bool InGap { get; private set; }
        internal bool ShowComments { get; set; } = true;
        internal bool PauseAtComments { get; set; }
        internal static readonly float[] Speeds = { .25f, .5f, .75f, 1f, 1.5f, 2f, 3f, 4f };
        internal static string RateLabel(float speed) =>
            speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x";

        internal float Speed { get; set; } = 1f;
        internal ReplayNote SelectedNote { get; private set; }
        internal bool Following { get; private set; }
        internal DuelRuntime.GhostFrame Perspective => Following && !InGap ? perspective : null;

        internal void SetFollow(bool follow)
        {
            Following = follow && Entry.HasPerspective;
            if (!follow && lens) lens.fieldOfView = originalFov;
        }
        internal string Status { get; private set; }

        internal static void Open(ReplayEntry entry, string scene, OzPortfolioMap map)
        {
            pending = entry;
            OzPortfolioKit.Pending = map;
            try { SceneManager.LoadScene(scene); }
            catch { pending = null; OzPortfolioKit.Pending = null; throw; }
        }

        internal static ReplayEntry TakePending(string level)
        {
            if (pending?.Header.MapId != level) return null;
            var entry = pending;
            pending = null;
            OzPortfolioKit.Pending = null;
            return entry;
        }

        internal void Initialize(ZGame owner, ReplayEntry entry)
        {
            game = owner;
            Entry = entry;
            Timeline = new ReplayTimeline(entry.Path, !entry.Complete, entry.BrotliDirectory);
            position = Timeline.FirstTick;
            if (!Timeline.Archive.Locate(Tick, out int checkpoint, out int target))
                throw new InvalidDataException("This replay has no recorded state.");
            Apply(checkpoint, target, false);
        }

        void Start()
        {
            if (Timeline == null) return;
            cameraView = FindFirstObjectByType<RtsCamera>();
            lens = cameraView ? cameraView.GetComponent<Camera>() : null;
            if (lens) originalFov = lens.fieldOfView;
            var fort = game.World.Objects.FirstOrDefault(obj => obj.IsFort && obj.Owner == game.player);
            if (cameraView && fort != null)
            {
                cameraView.focus = ZGame.PxToWorld(fort.CenterX, fort.CenterY);
                cameraView.Place();
            }
            DuelRuntime.I?.Menus.ShowReplayPlayback();
        }

        internal void TogglePlay()
        {
            if (Timeline == null || Status?.StartsWith("Playback failed:", StringComparison.Ordinal) == true) return;
            if (!Playing && Tick >= Timeline.LastTick) Seek(Timeline.FirstTick);
            Playing = !Playing;
            if (Playing) SelectedNote = null;
        }

        internal void Pause() => Playing = false;
        internal void ResumeAfterPvP() => Playing = true;

        internal void Step(float seconds)
        {
            if (Timeline == null || !Playing) return;
            double targetTick = Math.Min(Timeline.LastTick, position + Math.Min(seconds, .12f) * Speed / ZConst.TICK);
            if (Timeline.Archive.Locate(Tick, out _, out int oldFrame))
            {
                int next = oldFrame + 1;
                if (next < Timeline.Archive.Blocks.Count &&
                    Timeline.Archive.Blocks[next].Kind == ReplayBlockKind.Start &&
                    targetTick > Timeline.Archive.Blocks[oldFrame].Tick)
                {
                    long nextTick = Timeline.Archive.Blocks[next].Tick;
                    Seek(nextTick);
                    Status = "Skipped an unrecorded interval.";
                    return;
                }
            }
            else
            {
                int next = Timeline.NextSegment(Tick);
                if (next < 0) { Pause(); return; }
                Seek(Timeline.Archive.Blocks[Timeline.Segments[next].First].Tick);
                Status = "Skipped an unrecorded interval.";
                return;
            }

            var comment = PauseAtComments && ShowComments ? Entry.Details.notes.Where(note => note.comment &&
                note.tick > position && note.tick <= targetTick && Timeline.Archive.Locate(note.tick, out _, out _))
                .OrderBy(note => note.tick).FirstOrDefault() : null;
            Move(comment == null ? targetTick : comment.tick, false);
            if (comment != null || Tick >= Timeline.LastTick) Pause();
        }

        internal void Seek(long tick)
        {
            SelectedNote = null;
            Move(tick, true);
        }

        internal void SeekNote(ReplayNote note)
        {
            Pause();
            Seek(note.tick);
            SelectedNote = note;
        }

        void Move(double tick, bool seek)
        {
            if (Timeline == null) return;
            position = Math.Max(0, Math.Min(Timeline.EndTick, tick));
            if (seek)
            {
                game.World.Events.Clear();
                if (FxManager.I) FxManager.I.ClearReplayEffects();
                if (CombatAudio.I) CombatAudio.I.ClearReplaySounds();
            }
            Status = null;
            InGap = !Timeline.Archive.Locate(Tick, out int checkpoint, out int target);
            if (InGap)
            {
                int next = Timeline.NextSegment(Tick);
                long before = next > 0 ? Timeline.Archive.Blocks[Timeline.Segments[next - 1].Last].Tick :
                    next < 0 ? Timeline.LastTick : -1;
                string start = before < 0 ? "start of match" : Clock(before);
                string end = next < 0 ? Clock(Timeline.EndTick) : Clock(Timeline.Archive.Blocks[Timeline.Segments[next].First].Tick);
                Status = $"Unrecorded interval: {start} to {end}.";
                return;
            }
            try
            {
                if (seek || current < 0 || target < current)
                {
                    Apply(checkpoint, target, false);
                    SyncViews(true);
                }
                else if (target > current)
                {
                    Apply(current + 1, target, true);
                    SyncViews();
                }
            }
            catch (Exception ex) when (ReplayLibrary.IsFileError(ex))
            {
                Pause();
                Status = "Playback failed: " + ex.Message;
                Debug.LogWarning(Status);
            }
        }

        void LateUpdate()
        {
            var pose = Perspective;
            if (pose == null || !cameraView || !lens) return;
            cameraView.FocusGhostView(new Vector3(pose.FocusX, 0, pose.FocusZ), pose.Height);
            lens.fieldOfView = pose.Fov;
            cameraView.transform.SetPositionAndRotation(new Vector3(pose.X, pose.Y, pose.Z), Quaternion.Euler(pose.Pitch, pose.Yaw, pose.Roll));
        }

        static DuelRuntime.GhostFrame DecodePerspective(string frame)
        {
            if (frame == null) return null;
            var pose = JsonUtility.FromJson<DuelRuntime.GhostFrame>(frame);
            if (pose == null || pose.Seat < 0 || pose.Seat > 7 || !Safe(pose.X) || !Safe(pose.Y) || !Safe(pose.Z) ||
                !Safe(pose.FocusX) || !Safe(pose.FocusZ) || !Safe(pose.Height) || !Safe(pose.Pitch) || !Safe(pose.Yaw) ||
                !Safe(pose.Roll) || !(pose.Fov >= 1 && pose.Fov <= 179)) return null;
            return pose;
        }

        static bool Safe(float value) => Mathf.Abs(value) <= 100000;

        void Apply(int from, int to, bool sound)
        {
            for (int i = from; i <= to; i++)
            {
                var frame = Timeline.Read(i);
                DuelReplica.ApplyDelta(game.World, frame.Delta);
                if (i == to) perspective = DecodePerspective(frame.Perspective);
                if (sound && frame.Events.Length != 0) game.World.Events.AddRange(frame.Events);
            }
            current = to;
        }

        internal void SyncViews(bool restore = false)
        {
            if (restore)
                foreach (var pair in game.Views.ToArray())
                {
                    var currentObject = game.World.Get(pair.Key);
                    if (!pair.Value || currentObject == null || currentObject.Destroyed || pair.Value.Dying || !pair.Value.gameObject.activeSelf)
                    {
                        if (pair.Value) { pair.Value.gameObject.SetActive(false); Destroy(pair.Value.gameObject); }
                        game.Views.Remove(pair.Key);
                    }
                }
            foreach (var unit in game.World.Objects)
                if (unit.IsUnit && !unit.Destroyed && !game.Views.ContainsKey(unit.Id) && !unavailableViews.Contains(unit.Id))
                    if (!game.SpawnUnitView(unit)) unavailableViews.Add(unit.Id);
        }

        internal void AdjacentSegment(bool next)
        {
            if (next)
            {
                int index = Timeline.NextSegment(Tick);
                if (index >= 0) Seek(Timeline.Archive.Blocks[Timeline.Segments[index].First].Tick);
            }
            else
            {
                int index = Timeline.Segments.FindLastIndex(segment => Timeline.Archive.Blocks[segment.Last].Tick < Tick);
                if (index >= 0) Seek(Timeline.Archive.Blocks[Timeline.Segments[index].Last].Tick);
            }
        }

        internal static string Clock(long tick)
        {
            long seconds = (long)(tick * ZConst.TICK);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }

        void OnDestroy()
        {
            Timeline?.Dispose();
            if (lens) lens.fieldOfView = originalFov;
        }
    }
}

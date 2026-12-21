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
        readonly DuelRuntime.GhostFrame[] guestViews = new DuelRuntime.GhostFrame[8];
        readonly List<ReplayShot> recordedShots = new();
        readonly ReplayShotView shotView = new();
        readonly Dictionary<int, (Transform Root, Dictionary<int, Transform> Nodes)> rigs = new();
        readonly Dictionary<int, ReplayUnitPose> followingUnits = new();
        ReplayPoseFrame poseBefore, poseAfter;
        ReplayPresentationBatch currentPresentation, nextPresentation;
        int visualBlock = -1;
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
        internal static readonly float[] Speeds = { -2f, -1f, -.5f, -.25f, .25f, .5f, .75f, 1f, 1.5f, 2f, 3f, 4f, 6f, 8f };
        internal static string RateLabel(float speed) =>
            speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x";

        internal float Speed { get; set; } = 1f;
        internal ReplayNote SelectedNote { get; private set; }
        internal bool Following { get; private set; }
        internal int FollowedSeat { get; private set; }
        internal byte GuestSeats { get; set; }
        internal List<(long Tick, string View)>[] LocalPerspectives { get; set; }
        string localViewJson;
        DuelRuntime.GhostFrame localView;
        internal bool HasPerspective => Entry.HasPerspective || GuestSeats != 0;
        internal bool HasRecordedShots => currentPresentation != null;
        internal DuelRuntime.GhostFrame Perspective => Following && !InGap
            ? FollowedSeat == Entry.Header.Seat ? perspective : LocalView(FollowedSeat - 1) ?? guestViews[FollowedSeat - 1] : null;

        internal void SetFollow(bool follow)
        {
            if (follow)
            {
                int seat = HasSeat(FollowedSeat) ? FollowedSeat : Enumerable.Range(1, 8).FirstOrDefault(HasSeat);
                FollowSeat(seat);
                return;
            }
            Following = false;
            if (!follow && lens) lens.fieldOfView = originalFov;
        }

        internal bool HasSeat(int seat) => seat is >= 1 and <= 8 &&
            (seat == Entry.Header.Seat && Entry.HasPerspective || (GuestSeats & (1 << (seat - 1))) != 0);

        internal void FollowSeat(int seat)
        {
            if (!HasSeat(seat)) return;
            FollowedSeat = seat;
            Following = true;
        }

        DuelRuntime.GhostFrame LocalView(int seat)
        {
            var track = LocalPerspectives?[seat];
            if (track == null || track.Count == 0) return null;
            int low = 0, high = track.Count;
            while (low < high)
            {
                int mid = low + (high - low) / 2;
                if (track[mid].Tick <= Tick) low = mid + 1; else high = mid;
            }
            if (low == 0 || Tick - track[low - 1].Tick > 100) return null;
            string json = track[low - 1].View;
            if (!ReferenceEquals(json, localViewJson)) { localViewJson = json; localView = DecodePerspective(json); }
            return localView?.Seat == seat ? localView : null;
        }
        internal string Status { get; private set; }

        internal static void Open(ReplayEntry entry, string scene, OzPortfolioMap map)
        {
            pending = entry;
            OzPortfolioKit.Pending = map;
            try { if (SceneManager.LoadSceneAsync(scene) == null) throw new InvalidOperationException("Cannot load replay map."); }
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
            ReplayPresentation.Attach(game);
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
            if (!Playing && Speed > 0 && Tick >= Timeline.LastTick) Seek(Timeline.FirstTick);
            if (!Playing && Speed < 0 && position <= Timeline.FirstTick) Seek(Timeline.LastTick);
            if (Playing) Pause();
            else { Playing = true; SelectedNote = null; }
        }

        internal void Pause()
        {
            if (Playing && currentPresentation != null) ResetTransientViews();
            Playing = false;
        }
        internal void ResumeAfterPvP() => Playing = true;

        internal void Step(float seconds)
        {
            if (Timeline == null || !Playing) return;
            double targetTick = Math.Min(Timeline.LastTick, position + Math.Min(seconds, .12f) * Speed / ZConst.TICK);
            if (Speed < 0)
            {
                targetTick = Math.Max(Timeline.FirstTick,targetTick);
                if (!Timeline.Archive.Locate((long)targetTick,out _,out _))
                {
                    int next = Timeline.NextSegment((long)targetTick);
                    targetTick = next < 0 ? Timeline.LastTick : next == 0 ? Timeline.FirstTick :
                        Timeline.Archive.Blocks[Timeline.Segments[next-1].Last].Tick;
                }
                var previous = PauseAtComments && ShowComments ? Entry.Details.notes.Where(note => note.comment &&
                    note.tick < position && note.tick >= targetTick && Timeline.Archive.Locate(note.tick,out _,out _))
                    .OrderByDescending(note => note.tick).FirstOrDefault() : null;
                Move(previous == null ? targetTick : previous.tick,false);
                if (previous != null || position <= Timeline.FirstTick) Pause();
                return;
            }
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
                ResetTransientViews();
                poseBefore = poseAfter = null;
                visualBlock = -1;
                recordedShots.Clear();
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
                    if (!seek && target < current)
                    {
                        ResetTransientViews();
                        recordedShots.Clear();
                        poseBefore = poseAfter = null;
                        visualBlock = -1;
                    }
                    Apply(checkpoint, target, false);
                    SyncViews(true);
                    if (currentPresentation != null) RestoreShots(target);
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

        void ResetTransientViews()
        {
            game.World.Events.Clear();
            if (FxManager.I) FxManager.I.ClearReplayEffects();
            if (OpenZFxPlayer.I) OpenZFxPlayer.I.ClearReplayEffects();
            if (CombatAudio.I) CombatAudio.I.ClearReplaySounds();
            game.GetComponent<CombatView>()?.ResetReplayCombat();
            if (lens && lens.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var data))
                data.resetHistory = true;
        }

        internal void Present()
        {
            try { PresentFrame(); }
            catch (Exception ex) when (ReplayLibrary.IsFileError(ex))
            {
                Pause();
                InGap = true;
                Status = "Playback failed: " + ex.Message;
                Debug.LogWarning(Status);
            }
        }

        void PresentFrame()
        {
            if (InGap)
            {
                shotView.Draw(Array.Empty<ReplayShot>(), position);
                return;
            }
            PresentPoses();
            // Native effects and audio run during forward playback. On a seek or a paused
            // frame, draw the effects that still occupy the recorded instant.
            shotView.Draw(!Playing || jumped ? recordedShots : Array.Empty<ReplayShot>(), position,
                !Playing || jumped ? nextPresentation?.Shots : null);
            var pose = Perspective;
            if (!Following || !cameraView || !lens) return;
            if (pose != null && (FollowedSeat != Entry.Header.Seat || poseBefore?.Camera == null))
            {
                cameraView.FocusGhostView(new Vector3(pose.FocusX, 0, pose.FocusZ), pose.Height);
                lens.fieldOfView = pose.Fov;
                cameraView.transform.SetPositionAndRotation(new Vector3(pose.X, pose.Y, pose.Z), Quaternion.Euler(pose.Pitch, pose.Yaw, pose.Roll));
            }
            else if (FollowedSeat == Entry.Header.Seat && poseBefore?.Camera is ReplayCameraPose before)
            {
                var after = poseAfter?.Camera ?? before;
                float t = Blend();
                Vector3 where = Vector3.Lerp(before.Position, after.Position, t);
                Vector3 focus = Vector3.Lerp(before.Focus, after.Focus, t);
                cameraView.FocusGhostView(focus, Mathf.Max(1f, where.y - focus.y));
                lens.fieldOfView = Mathf.Lerp(before.Fov, after.Fov, t);
                cameraView.transform.SetPositionAndRotation(where, Quaternion.Slerp(before.Rotation, after.Rotation, t));
            }
        }

        void PresentPoses()
        {
            if (current < 0 || Timeline == null) return;
            if (visualBlock != current)
            {
                visualBlock = current;
                nextPresentation = current + 1 < Timeline.Archive.Blocks.Count &&
                    Timeline.Archive.Blocks[current + 1].Kind != ReplayBlockKind.Start
                    ? ReplayPresentationBatch.Read(Timeline.ReadPresentation(current + 1)) : null;
            }
            var before = poseBefore;
            ReplayPoseFrame after = null;
            Find(currentPresentation);
            Find(nextPresentation);
            if (before == null) return;
            if (after != poseAfter)
            {
                followingUnits.Clear();
                if (after != null) foreach (var unit in after.Units) followingUnits[unit.Id] = unit;
            }
            poseBefore = before;
            poseAfter = after;
            float blend = Blend();
            foreach (var unit in before.Units)
            {
                if (!game.Views.TryGetValue(unit.Id, out var view) || !view || !view.gameObject.activeSelf || view.Dying) continue;
                if (!rigs.TryGetValue(unit.Id, out var rig) || rig.Root != view.transform)
                    rigs[unit.Id] = rig = (view.transform, ReplayRig.Bind(view.transform));
                followingUnits.TryGetValue(unit.Id, out var to);
                ReplayRig.Place(view.transform, rig.Nodes, unit, to, blend);
            }

            void Find(ReplayPresentationBatch batch)
            {
                if (batch == null) return;
                foreach (var frame in batch.Frames)
                {
                    if (frame.Tick <= position && (before == null || frame.Tick > before.Tick)) before = frame;
                    if (frame.Tick > position && (after == null || frame.Tick < after.Tick)) after = frame;
                }
            }
        }

        float Blend() => poseBefore == null || poseAfter == null ? 0f :
            Mathf.Clamp01((float)((position - poseBefore.Tick) / (poseAfter.Tick - poseBefore.Tick)));

        void RestoreShots(int target)
        {
            recordedShots.Clear();
            long earliest = Tick - (long)Math.Ceiling(ReplayShot.MaxSeconds / ZConst.TICK);
            var blocks = Timeline.Archive.Blocks;
            for (int i = target; i >= 0 && blocks[i].Tick >= earliest; i--)
            {
                var shots = i == target ? currentPresentation.Shots : ReplayPresentationBatch.ReadShots(Timeline.ReadPresentation(i));
                recordedShots.AddRange(shots);
                if (blocks[i].Kind == ReplayBlockKind.Start) break;
            }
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
                // PresentPoses already decoded the adjacent block for interpolation.
                var cached = visualBlock >= 0 && i == visualBlock + 1 ? nextPresentation : null;
                var batch = i == to ? cached ?? ReplayPresentationBatch.Read(frame.Presentation) : null;
                if (sound && i != to) recordedShots.AddRange(cached?.Shots ?? ReplayPresentationBatch.ReadShots(frame.Presentation));
                if (sound && batch != null) recordedShots.AddRange(batch.Shots);
                if (i == to)
                {
                    currentPresentation = batch;
                    perspective = DecodePerspective(frame.Perspective);
                    Array.Clear(guestViews, 0, guestViews.Length);
                    if (batch?.Perspectives != null)
                        for (int seat = 0; seat < guestViews.Length; seat++)
                            guestViews[seat] = DecodePerspective(batch.Perspectives[seat]);
                }
                if (sound && frame.Events.Length != 0) game.World.Events.AddRange(frame.Events);
            }
            current = to;
            jumped = !sound;
            recordedShots.RemoveAll(shot => (position - shot.Tick) * ZConst.TICK >= shot.Duration);
        }
        bool jumped;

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
                        rigs.Remove(pair.Key);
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
            shotView.Dispose();
            if (lens) lens.fieldOfView = originalFov;
        }
    }
}

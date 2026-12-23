using System;
using System.Collections.Generic;
using System.IO;
using OpenZ.Multiplayer;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Replay
{
    // Sample after the late IK, recoil, attachment and camera updates.
    [DefaultExecutionOrder(11000)]
    internal sealed class ReplayPresentation : MonoBehaviour
    {
        internal const int DashcamFps = 1;
        ZGame game;

        internal static void Attach(ZGame game)
        {
            if (!game.TryGetComponent<ReplayPresentation>(out var observer))
                game.gameObject.AddComponent<ReplayPresentation>().game = game;
        }

        void LateUpdate()
        {
            if (!game) return;
            if (game.Replay) game.Replay.Present();
            else
            {
                ReplayRecorder.ObservePresentation(game);
                DebugSession.For(game)?.ObservePresentation();
            }
        }
    }

    internal sealed class ReplayPoseSampler
    {
        internal readonly int FramesPerSecond;
        readonly List<ReplayUnitPose> units = new();
        readonly Dictionary<int, ReplayRig> rigs = new();
        long firstTick = -1, lastSlot = -1;

        readonly bool compactRig;
        internal ReplayPoseSampler(int framesPerSecond, bool compactRig = false)
        {
            FramesPerSecond = framesPerSecond;
            this.compactRig = compactRig;
        }

        internal void Reset()
        {
            firstTick = lastSlot = -1;
            units.Clear();
            rigs.Clear();
        }

        internal bool Due(long tick)
        {
            // Anchor each slot to the segment start. A slow render frame skips missed
            // slots without duplicating poses or shifting the next sampling deadline.
            if (firstTick < 0) firstTick = tick;
            // Each tick represents [tick, tick + 1). At 60 Hz the second pose
            // falls inside tick 1, so waiting until tick 2 would miss it at 60 FPS.
            long slot = (long)Math.Ceiling((tick - firstTick + 1) * FramesPerSecond * ZConst.TICK) - 1;
            if (slot <= lastSlot) return false;
            lastSlot = slot;
            return true;
        }

        internal ReplayPoseFrame Sample(ZGame game, long tick, bool visibleOnly)
        {
            if (!Due(tick)) return null;
            units.Clear();
            if (units.Capacity == 0) units.Capacity = game.Views.Count;
            foreach (var pair in game.Views)
            {
                var view = pair.Value;
                if (!view || !view.gameObject.activeInHierarchy || view.Obj == null ||
                    visibleOnly && OzFogOfWar.Covers(view.Obj)) continue;
                if (!rigs.TryGetValue(pair.Key, out var rig) || rig.Root != view.transform)
                    rigs[pair.Key] = rig = new ReplayRig(view.transform, compactRig);
                units.Add(rig.Capture(pair.Key));
            }
            if (rigs.Count > game.Views.Count + 32)
            {
                var stale = new List<int>();
                foreach (var pair in rigs) if (!game.Views.ContainsKey(pair.Key)) stale.Add(pair.Key);
                foreach (int id in stale) rigs.Remove(id);
            }
            var camera = Camera.main;
            ReplayCameraPose? lens = camera && camera.TryGetComponent<RtsCamera>(out var rts)
                ? new ReplayCameraPose(camera.transform.position, camera.transform.rotation, camera.fieldOfView, rts.focus) : null;
            return new ReplayPoseFrame(tick, units.ToArray(), lens);
        }
    }

    internal sealed class ReplayRig
    {
        internal readonly Transform Root;
        readonly (int key, Transform node)[] tracked;

        internal ReplayRig(Transform root, bool compact)
        {
            Root = root;
            var nodes = new Dictionary<int, Transform>();
            if (compact && root.GetComponentInChildren<Animator>(true) is Animator animator && animator && animator.isHuman)
            {
                AddBone(HumanBodyBones.Hips); AddBone(HumanBodyBones.Chest);
                AddBone(HumanBodyBones.LeftUpperLeg); AddBone(HumanBodyBones.LeftLowerLeg);
                AddBone(HumanBodyBones.RightUpperLeg); AddBone(HumanBodyBones.RightLowerLeg);
                AddBone(HumanBodyBones.LeftUpperArm); AddBone(HumanBodyBones.RightUpperArm);

                void AddBone(HumanBodyBones bone) => Add(animator.GetBoneTransform(bone));
            }
            else
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer is SkinnedMeshRenderer skin && !compact)
                        foreach (var bone in skin.bones) AddChain(bone);
                    if (renderer is MeshRenderer or SkinnedMeshRenderer) AddChain(renderer.transform);
                }
            }
            var result = new List<(int, Transform)>(nodes.Count);
            foreach (var pair in nodes) result.Add((pair.Key, pair.Value));
            tracked = result.ToArray();

            void Add(Transform node)
            {
                if (node && node != root && node.IsChildOf(root)) nodes.TryAdd(Key(root, node), node);
            }
            void AddChain(Transform node)
            {
                int limit = compact ? 12 : ReplayPoseFrame.MaxNodes;
                for (; node && node != root && nodes.Count < limit; node = node.parent) Add(node);
            }
        }

        internal ReplayUnitPose Capture(int id)
        {
            var nodes = tracked.Length == 0 ? Array.Empty<ReplayNodePose>() : new ReplayNodePose[tracked.Length];
            int count = 0;
            foreach (var (key, node) in tracked)
            {
                if (!node) continue;
                node.GetLocalPositionAndRotation(out var position, out var rotation);
                nodes[count++] = new ReplayNodePose(key, position, rotation, node.localScale, node.gameObject.activeSelf);
            }
            if (count != nodes.Length) Array.Resize(ref nodes, count);
            Root.GetPositionAndRotation(out var rootPosition, out var rootRotation);
            return new ReplayUnitPose(id, rootPosition, rootRotation, Root.lossyScale, nodes);
        }

        internal static int Key(Transform root, Transform node)
        {
            if (!node || node == root) return 0;
            unchecked
            {
                int hash = Key(root, node.parent) * 16777619;
                foreach (char c in node.name) hash = (hash ^ c) * 16777619;
                int sameName = 0;
                int index = node.GetSiblingIndex();
                for (int i = 0; node.parent && i < index; i++)
                    if (node.parent.GetChild(i).name == node.name) sameName++;
                return (hash ^ sameName) * 16777619;
            }
        }

        internal static Dictionary<int, Transform> Bind(Transform root)
        {
            var nodes = new Dictionary<int, Transform>();
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                if (node != root) nodes.TryAdd(Key(root, node), node);
            return nodes;
        }

        internal static void Place(Transform root, Dictionary<int, Transform> rig, ReplayUnitPose from, ReplayUnitPose to, float blend)
        {
            if (to == null || (to.Position - from.Position).sqrMagnitude > 36f) blend = 0f;
            root.SetPositionAndRotation(blend == 0 ? from.Position : Vector3.Lerp(from.Position, to.Position, blend),
                blend == 0 ? from.Rotation : Quaternion.Slerp(from.Rotation, to.Rotation, blend));
            Vector3 scale = blend == 0 ? from.Scale : Vector3.Lerp(from.Scale, to.Scale, blend);
            Vector3 parentScale = root.parent ? root.parent.lossyScale : Vector3.one;
            root.localScale = new Vector3(Divide(scale.x, parentScale.x), Divide(scale.y, parentScale.y), Divide(scale.z, parentScale.z));
            var second = to?.Nodes;
            for (int i = 0; i < from.Nodes.Length; i++)
            {
                var pose = from.Nodes[i];
                if (!rig.TryGetValue(pose.Key, out var node) || !node) continue;
                if (blend != 0 && second != null && i < second.Length && second[i].Key == pose.Key)
                {
                    var end = second[i];
                    node.SetLocalPositionAndRotation(Vector3.Lerp(pose.Position, end.Position, blend), Quaternion.Slerp(pose.Rotation, end.Rotation, blend));
                    node.localScale = Vector3.Lerp(pose.Scale, end.Scale, blend);
                }
                else
                {
                    node.SetLocalPositionAndRotation(pose.Position, pose.Rotation);
                    node.localScale = pose.Scale;
                }
                node.gameObject.SetActiveFast(pose.Active);
            }
            static float Divide(float value, float scale) => Mathf.Abs(scale) < 1e-5f ? value : value / scale;
        }
    }

    internal sealed class ReplayPoseFrame
    {
        internal const int MaxNodes = 128;
        internal readonly long Tick;
        internal readonly ReplayUnitPose[] Units;
        internal readonly ReplayCameraPose? Camera;
        internal ReplayPoseFrame(long tick, ReplayUnitPose[] units, ReplayCameraPose? camera) => (Tick, Units, Camera) = (tick, units, camera);
    }

    internal sealed class ReplayUnitPose
    {
        internal readonly int Id;
        internal readonly Vector3 Position, Scale;
        internal readonly Quaternion Rotation;
        internal readonly ReplayNodePose[] Nodes;
        internal ReplayUnitPose(int id, Vector3 position, Quaternion rotation, Vector3 scale, ReplayNodePose[] nodes) =>
            (Id, Position, Rotation, Scale, Nodes) = (id, position, rotation, scale, nodes);
    }

    internal readonly struct ReplayNodePose
    {
        internal readonly int Key;
        internal readonly Vector3 Position, Scale;
        internal readonly Quaternion Rotation;
        internal readonly bool Active;
        internal ReplayNodePose(int key, Vector3 position, Quaternion rotation, Vector3 scale, bool active) =>
            (Key, Position, Rotation, Scale, Active) = (key, position, rotation, scale, active);
    }

    internal readonly struct ReplayCameraPose
    {
        internal readonly Vector3 Position, Focus;
        internal readonly Quaternion Rotation;
        internal readonly float Fov;
        internal ReplayCameraPose(Vector3 position, Quaternion rotation, float fov, Vector3 focus) =>
            (Position, Rotation, Fov, Focus) = (position, rotation, fov, focus);
    }

    internal sealed class ReplayPresentationBatch
    {
        internal readonly ReplayPoseFrame[] Frames;
        internal readonly ReplayShot[] Shots;
        internal readonly string[] Perspectives;
        internal readonly byte Seats;

        internal ReplayPresentationBatch(ReplayPoseFrame[] frames, ReplayShot[] shots, string[] perspectives = null, byte seats = 0) =>
            (Frames, Shots, Perspectives, Seats) = (frames, shots, perspectives, seats);

        internal void Write(BinaryWriter writer)
        {
            writer.Write(ReplayArchive.PresentationSignature);
            writer.Write(Seats);
            for (int seat = 0; seat < 8; seat++) if ((Seats & (1 << seat)) != 0) writer.Write(Perspectives[seat]);
            writer.Write(Shots.Length);
            foreach (var shot in Shots)
            {
                writer.Write(shot.Tick); writer.Write((byte)shot.Kind); writer.Write(shot.Duration);
                writer.Write(shot.ArcHeight);
                Vector(writer, shot.From); Vector(writer, shot.To);
            }
            writer.Write(Frames.Length);
            foreach (var frame in Frames)
            {
                writer.Write(frame.Tick);
                writer.Write(frame.Camera.HasValue);
                if (frame.Camera is ReplayCameraPose camera)
                {
                    Vector(writer, camera.Position); Rotation(writer, camera.Rotation);
                    writer.Write(camera.Fov); Vector(writer, camera.Focus);
                }
                writer.Write(frame.Units.Length);
                foreach (var unit in frame.Units)
                {
                    writer.Write(unit.Id); Vector(writer, unit.Position); Rotation(writer, unit.Rotation); Scale(writer, unit.Scale);
                    writer.Write((byte)unit.Nodes.Length);
                    foreach (var node in unit.Nodes)
                    {
                        writer.Write(node.Key); writer.Write(node.Active);
                        Vector(writer, node.Position); Rotation(writer, node.Rotation); Scale(writer, node.Scale);
                    }
                }
            }
        }

        internal static ReplayPresentationBatch Read(ArraySegment<byte> bytes)
        {
            if (bytes.Count == 0) return null;
            using var stream = new MemoryStream(bytes.Array, bytes.Offset, bytes.Count, false);
            using var reader = new BinaryReader(stream);
            byte seats = ReadPerspectives(reader, out var perspectives);
            var shots = ReadShots(reader);
            var frames = new ReplayPoseFrame[Count(reader, 256, 13)];
            long lastTick = -1;
            for (int i = 0; i < frames.Length; i++)
            {
                long tick = reader.ReadInt64();
                if (tick <= lastTick) throw new InvalidDataException("Invalid replay presentation time.");
                lastTick = tick;
                ReplayCameraPose? camera = null;
                if (reader.ReadBoolean())
                {
                    var position = Vector(reader); var rotation = Rotation(reader); float fov = reader.ReadSingle(); var focus = Vector(reader);
                    if (!(fov >= 1 && fov < 180)) throw new InvalidDataException("Invalid replay camera.");
                    camera = new ReplayCameraPose(position, rotation, fov, focus);
                }
                var units = new ReplayUnitPose[Count(reader, 12000, 34)];
                for (int u = 0; u < units.Length; u++)
                {
                    int id = reader.ReadInt32(); var position = Vector(reader); var rotation = Rotation(reader); var scale = Scale(reader);
                    int count = reader.ReadByte();
                    if (id <= 0 || count > ReplayPoseFrame.MaxNodes || count * 34 > stream.Length - stream.Position)
                        throw new InvalidDataException("Invalid replay unit pose.");
                    var nodes = new ReplayNodePose[count];
                    for (int j = 0; j < nodes.Length; j++)
                    {
                        int key = reader.ReadInt32(); bool active = reader.ReadBoolean();
                        nodes[j] = new ReplayNodePose(key, Vector(reader), Rotation(reader), Scale(reader), active);
                    }
                    units[u] = new ReplayUnitPose(id, position, rotation, scale, nodes);
                }
                frames[i] = new ReplayPoseFrame(tick, units, camera);
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Trailing replay presentation data.");
            return new ReplayPresentationBatch(frames, shots, perspectives, seats);
        }

        internal static ReplayShot[] ReadShots(ArraySegment<byte> bytes)
        {
            if (bytes.Count == 0) return Array.Empty<ReplayShot>();
            using var stream = new MemoryStream(bytes.Array, bytes.Offset, bytes.Count, false);
            using var reader = new BinaryReader(stream);
            ReadPerspectives(reader, out _);
            return ReadShots(reader);
        }

        static byte ReadPerspectives(BinaryReader reader, out string[] perspectives)
        {
            if (reader.ReadInt32() != ReplayArchive.PresentationSignature) throw new InvalidDataException("Invalid replay presentation signature.");
            byte seats = reader.ReadByte();
            perspectives = seats == 0 ? null : new string[8];
            for (int seat = 0; seat < 8; seat++) if ((seats & (1 << seat)) != 0)
            {
                string text = reader.ReadString();
                if (text.Length > 40 * 1024) throw new InvalidDataException("Invalid replay perspective.");
                perspectives[seat] = text;
            }
            return seats;
        }

        static ReplayShot[] ReadShots(BinaryReader reader)
        {
            var shots = new ReplayShot[Count(reader, DuelEventCodec.MaxEvents, 41)];
            for (int i = 0; i < shots.Length; i++)
            {
                long tick = reader.ReadInt64(); var kind = (ReplayShotKind)reader.ReadByte(); float duration = reader.ReadSingle();
                if (tick < 0 || kind > ReplayShotKind.Impact || !(duration > 0 && duration <= ReplayShot.MaxSeconds))
                    throw new InvalidDataException("Invalid replay shot.");
                float height = Number(reader);
                shots[i] = new ReplayShot(tick, kind, Vector(reader), Vector(reader), duration, height);
            }
            return shots;
        }

        static int Count(BinaryReader reader, int limit, int bytesPerItem)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > limit || count * (long)bytesPerItem > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("Invalid replay presentation count.");
            return count;
        }
        static void Vector(BinaryWriter writer, Vector3 v) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
        static Vector3 Vector(BinaryReader reader) => new Vector3(Number(reader), Number(reader), Number(reader));
        static void Rotation(BinaryWriter writer, Quaternion q) { writer.Write(q.x); writer.Write(q.y); writer.Write(q.z); writer.Write(q.w); }
        static Quaternion Rotation(BinaryReader reader) => new Quaternion(Number(reader), Number(reader), Number(reader), Number(reader));
        static void Scale(BinaryWriter writer, Vector3 scale)
        {
            bool custom = scale.x != 1f || scale.y != 1f || scale.z != 1f;
            writer.Write(custom);
            if (custom) Vector(writer, scale);
        }
        static Vector3 Scale(BinaryReader reader) => reader.ReadBoolean() ? Vector(reader) : Vector3.one;
        static float Number(BinaryReader reader)
        {
            float value = reader.ReadSingle();
            if (!(Mathf.Abs(value) <= 1000000f)) throw new InvalidDataException("Invalid replay transform.");
            return value;
        }
    }

    internal enum ReplayShotKind : byte { Tracer, Projectile, Impact }

    internal readonly struct ReplayShot
    {
        internal const float MaxSeconds = 12f;
        internal readonly long Tick;
        internal readonly ReplayShotKind Kind;
        internal readonly Vector3 From, To;
        internal readonly float Duration;
        internal readonly float ArcHeight;
        internal ReplayShot(long tick, ReplayShotKind kind, Vector3 from, Vector3 to, float duration, float arcHeight = 0f) =>
            (Tick, Kind, From, To, Duration, ArcHeight) = (tick, kind, from, to, duration, arcHeight);

        internal static void Record(ZGame game, ReplayShotKind kind, Vector3 from, Vector3 to, float seconds, float arcHeight = 0f)
        {
            if (!game || game.Replay) return;
            if (game.World == null) return;
            var shot = new ReplayShot(game.World.TickIndex, kind, from, to, Mathf.Clamp(seconds, .01f, MaxSeconds), arcHeight);
            ReplayRecorder.ObserveShot(game, shot);
            DebugSession.For(game)?.ObserveShot(shot);
        }
    }

    internal sealed class ReplayShotView : IDisposable
    {
        readonly List<LineRenderer> lines = new();
        Material material;
        int used;

        internal void Draw(IEnumerable<ReplayShot> shots, double tick, ReplayShot[] lookahead = null)
        {
            used = 0;
            DrawShots(shots);
            if (lookahead != null) DrawShots(lookahead);
            for (int i = used; i < lines.Count; i++) if (lines[i]) lines[i].enabled = false;

            void DrawShots(IEnumerable<ReplayShot> values)
            {
                foreach (var shot in values)
                {
                var age = (float)((tick - shot.Tick) * ZConst.TICK);
                if (age < 0 || age >= shot.Duration || used >= 256) continue;
                if (!material)
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (!shader) return;
                    material = new Material(shader);
                }
                var line = Line();
                float fraction = age / shot.Duration;
                float alpha = 1f - fraction;
                var color = new Color(1f, .67f, .24f, Mathf.Min(1f, alpha * 2f));
                line.loop = shot.Kind == ReplayShotKind.Impact;
                line.widthMultiplier = shot.Kind == ReplayShotKind.Tracer ? .055f : .095f;
                line.startColor = color;
                line.endColor = color;
                if (line.loop)
                {
                    line.positionCount = 12;
                    float radius = Mathf.Lerp(.3f, 2.2f, fraction);
                    for (int i = 0; i < line.positionCount; i++)
                    {
                        float angle = i * 2f * Mathf.PI / line.positionCount;
                        line.SetPosition(i, shot.To + new Vector3(Mathf.Cos(angle) * radius, .12f, Mathf.Sin(angle) * radius));
                    }
                }
                else
                {
                    line.positionCount = 2;
                    if (shot.Kind == ReplayShotKind.Tracer) { line.SetPosition(0, shot.From); line.SetPosition(1, shot.To); }
                    else
                    {
                        line.SetPosition(0, Flight(shot, Mathf.Max(0, fraction - .035f)));
                        line.SetPosition(1, Flight(shot, fraction));
                    }
                }
                }
            }
        }

        LineRenderer Line()
        {
            if (used == lines.Count || !lines[used])
            {
                var line = new GameObject("Recorded shot").AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (used == lines.Count) lines.Add(line); else lines[used] = line;
            }
            var result = lines[used++];
            result.enabled = true;
            return result;
        }

        static Vector3 Flight(ReplayShot shot, float fraction) => Vector3.Lerp(shot.From, shot.To, fraction) +
            Vector3.up * (4f * fraction * (1f - fraction) * shot.ArcHeight);

        public void Dispose()
        {
            foreach (var line in lines) if (line) UnityEngine.Object.Destroy(line.gameObject);
            lines.Clear();
            if (material) UnityEngine.Object.Destroy(material);
        }
    }
}

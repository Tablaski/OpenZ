using System.Collections.Generic;
using OpenZ.Multiplayer;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OpenZ.Replay
{
    internal sealed partial class DebugSession
    {
        sealed class ModelNode
        {
            public int key;
            public ModelNode parent;
            public Vector3 position, scale;
            public Quaternion rotation;
        }

        sealed class MeshPart
        {
            public Mesh mesh;
            public Material[] materials;
            public MaterialPropertyBlock rendererProperties;
            public MaterialPropertyBlock[] materialProperties;
            public ModelNode node;
            public ModelNode[] bones;
            public ModelNode rootBone;
            public Bounds bounds;
            public int layer, rendererPriority, sortingLayer, sortingOrder;
            public uint renderingLayerMask;
            public ShadowCastingMode shadows;
            public bool receiveShadows;
            public LightProbeUsage lightProbes;
            public ReflectionProbeUsage reflectionProbes;
        }

        sealed class HistoricalModel
        {
            public MeshPart[] parts;
            public float modelYaw;
            public Vector3 scale;
        }

        sealed class HistoricalView
        {
            public GameObject root;
            public HistoricalModel model;
            public int frame;
            public Dictionary<int, Transform> rig;
        }

        readonly Dictionary<Renderer, bool> liveVisibility = new Dictionary<Renderer, bool>();
        readonly Dictionary<int, HistoricalView> historicalViews = new Dictionary<int, HistoricalView>();
        readonly Dictionary<(int id, string type, int owner), HistoricalModel> models = new();
        readonly Dictionary<(string type, int owner), HistoricalModel> templates = new();
        readonly Dictionary<int, ReplayUnitPose> dashcamBefore = new(), dashcamAfter = new();
        readonly ReplayShotView historicalShots = new();
        ReplayPoseFrame lastDashcamBefore, lastDashcamAfter;
        double scanAt;
        int cachedModels, historicalFrame;
        bool localFogReview, reviewFogHidden;

        bool CanToggleReviewFog => clip != null && !pending && localFogReview && !DuelRuntime.Active &&
            world != null && !world.DuelIsReplica && Sim.ZBattleSight.RadarFog(OzRadarLoss.RuleFor(world)) &&
            OzFogOfWar.HasRadarLossFog;

        internal bool HidesReviewFog(Camera camera) => camera == lens && reviewFogHidden && CanToggleReviewFog;

        HistoricalModel ModelFor(DebugUnit unit)
        {
            if (models.TryGetValue((unit.id, unit.type, unit.owner), out var model) && model != null) return model;
            return templates.TryGetValue((unit.type, unit.owner), out model) ? model : null;
        }

        bool ShowingIncident => selectedTick == report.triggerTick;
        internal static bool HidesLiveEffects(ZGame game) => For(game) is DebugSession debug && debug.clip != null &&
            !debug.pending && !debug.capturingIncidentImage && !debug.ShowingIncident;

        void ResetReviewRenderHistory()
        {
            if (lens && lens.TryGetComponent<UniversalAdditionalCameraData>(out var data)) data.resetHistory = true;
        }

        bool HasHistoricalModel(DebugUnit unit) => ModelFor(unit) != null;

        void LateUpdate()
        {
            if (clip == null || pending || capturingIncidentImage)
            {
                if (historicalViews.Count > 0) ClearHistoricalViews();
                if (armed && OzBattleOptions.DebugReplayRecording && Time.unscaledTimeAsDouble >= scanAt)
                {
                    scanAt = Time.unscaledTimeAsDouble + .30;
                    CacheModels(false);
                }
                return;
            }
            if (!lens || ShowingIncident)
            {
                if (liveVisibility.Count > 0 || historicalViews.Count > 0) RestoreLiveViews();
                else historicalShots.Draw(System.Array.Empty<ReplayShot>(), 0);
                return;
            }
            CacheModels(true);
            var frame = clip.At(selectedTick);
            float dashcamBlend = IndexDashcamPoses();
            historicalFrame++;
            for (int i = 0; i < frame.objects.Length; i++)
            {
                var unit = frame.objects[i];
                dashcamBefore.TryGetValue(unit.id, out var animated);
                if (!unit.mobile || unit.destroyed && animated == null) continue;
                var model = ModelFor(unit);
                if (model == null) continue;
                if (!historicalViews.TryGetValue(unit.id, out var view) || view.model != model)
                {
                    if (view != null && view.root)
                    {
                        view.root.SetActive(false);
                        Destroy(view.root);
                    }
                    view = CreateHistoricalView(model);
                    historicalViews[unit.id] = view;
                }
                if (animated != null)
                {
                    dashcamAfter.TryGetValue(unit.id, out var following);
                    ReplayRig.Place(view.root.transform, view.rig, animated, following, dashcamBlend);
                }
                else
                {
                    Vector3 position = ZGame.PxToWorld(unit.x, unit.y);
                    position.y = game.GroundY(position.x, position.z);
                    view.root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, unit.heading + model.modelYaw, 0));
                    view.root.transform.localScale = model.scale;
                }
                view.frame = historicalFrame;
                view.root.SetActiveFast(true);
            }
            foreach (var view in historicalViews.Values) view.root.SetActiveFast(view.frame == historicalFrame);
            if (clip.Visuals != null) historicalShots.Draw(clip.Visuals.Shots, selectedTick);
        }

        float IndexDashcamPoses()
        {
            var frames = clip.Visuals?.Frames;
            if (frames == null || frames.Length == 0) return 0f;
            int low = 0, high = frames.Length;
            while (low < high)
            {
                int mid = low + (high - low) / 2;
                if (frames[mid].Tick <= selectedTick) low = mid + 1; else high = mid;
            }
            var before = low > 0 ? frames[low - 1] : null;
            var after = low < frames.Length ? frames[low] : null;
            Index(before, ref lastDashcamBefore, dashcamBefore);
            Index(after, ref lastDashcamAfter, dashcamAfter);
            return before == null || after == null ? 0f : Mathf.Clamp01((float)((selectedTick - before.Tick) / (after.Tick - before.Tick)));

            static void Index(ReplayPoseFrame frame, ref ReplayPoseFrame previous, Dictionary<int, ReplayUnitPose> poses)
            {
                if (frame == previous) return;
                previous = frame;
                poses.Clear();
                if (frame != null) foreach (var unit in frame.Units) poses[unit.Id] = unit;
            }
        }

        bool Project(DebugUnit unit, out Vector2 point)
        {
            if (!ShowingIncident && historicalViews.TryGetValue(unit.id, out var view) &&
                view.frame == historicalFrame && view.root)
                return Project(view.root.transform.position + Vector3.up * .25f, out point);
            return Project(unit.x, unit.y, out point);
        }

        HistoricalView CreateHistoricalView(HistoricalModel model)
        {
            var root = new GameObject("Debug replay model");
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, game.gameObject.scene);
            var nodes = new Dictionary<ModelNode, Transform>();
            var rig = new Dictionary<int, Transform>();
            foreach (var part in model.parts)
            {
                if (!part.mesh) continue;
                var partObject = new GameObject(part.mesh.name) { layer = part.layer };
                partObject.transform.SetParent(FindNode(part.node), false);
                Renderer renderer;
                if (part.bones != null)
                {
                    var skin = partObject.AddComponent<SkinnedMeshRenderer>();
                    skin.sharedMesh = part.mesh;
                    skin.bones = System.Array.ConvertAll(part.bones, FindNode);
                    skin.rootBone = FindNode(part.rootBone);
                    skin.localBounds = part.bounds;
                    renderer = skin;
                }
                else
                {
                    partObject.AddComponent<MeshFilter>().sharedMesh = part.mesh;
                    renderer = partObject.AddComponent<MeshRenderer>();
                }
                renderer.renderingLayerMask = part.renderingLayerMask;
                renderer.rendererPriority = part.rendererPriority;
                renderer.sortingLayerID = part.sortingLayer;
                renderer.sortingOrder = part.sortingOrder;
                renderer.shadowCastingMode = part.shadows;
                renderer.receiveShadows = part.receiveShadows;
                renderer.lightProbeUsage = part.lightProbes;
                renderer.reflectionProbeUsage = part.reflectionProbes;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                renderer.sharedMaterials = part.materials;
                if (part.rendererProperties != null) renderer.SetPropertyBlock(part.rendererProperties);
                for (int i = 0; i < part.materialProperties.Length; i++)
                    if (part.materialProperties[i] is MaterialPropertyBlock block) renderer.SetPropertyBlock(block, i);
            }
            return new HistoricalView { root = root, model = model, rig = rig };

            Transform FindNode(ModelNode node)
            {
                if (node == null) return root.transform;
                if (nodes.TryGetValue(node, out var created)) return created;
                created = new GameObject("Model transform").transform;
                created.SetParent(FindNode(node.parent), false);
                created.SetLocalPositionAndRotation(node.position, node.rotation);
                created.localScale = node.scale;
                nodes.Add(node, created);
                rig.TryAdd(node.key, created);
                return created;
            }
        }

        void CacheModels(bool hideLive)
        {
            if (!game || world == null) return;
            foreach (var pair in game.Views)
            {
                if (!pair.Value) continue;
                var unit = world.GetAny(pair.Key);
                var key = (pair.Key, unit?.Type, (int)(unit?.Owner ?? Team.Neutral));
                bool needsModel = unit?.IsUnit == true && pair.Value.Obj == unit && !unit.Destroyed && !pair.Value.Dying &&
                    !models.ContainsKey(key) && cachedModels < 1024 &&
                    (!world.DuelIsReplica || !OzFogOfWar.Covers(unit));
                if (!needsModel && !hideLive) continue;
                var root = pair.Value.transform;
                if (needsModel && root.TryGetComponent<TeamPaint>(out var paint))
                    needsModel = paint.Team == unit.Owner && !paint.Filling;
                if (!needsModel && !hideLive) continue;
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                if (needsModel)
                {
                    var parts = new List<MeshPart>();
                    var nodes = new Dictionary<Transform, ModelNode>();
                    var lowerLods = LowerLodRenderers(root);
                    foreach (var renderer in renderers)
                    {
                        if (!renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy) continue;
                        if (lowerLods.Contains(renderer) || renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                        var materials = renderer.sharedMaterials;
                        if (materials.Length == 0) continue;
                        Mesh mesh;
                        ModelNode[] bones = null;
                        ModelNode rootBone = null;
                        Bounds bounds = default;
                        if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh)
                        {
                            mesh = skinned.sharedMesh;
                            bones = System.Array.ConvertAll(skinned.bones, SnapshotNode);
                            rootBone = SnapshotNode(skinned.rootBone);
                            bounds = skinned.localBounds;
                        }
                        else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter))
                            mesh = filter.sharedMesh;
                        else continue;
                        if (!mesh) continue;
                        var rendererProperties = new MaterialPropertyBlock();
                        renderer.GetPropertyBlock(rendererProperties);
                        var materialProperties = new MaterialPropertyBlock[materials.Length];
                        for (int i = 0; i < materials.Length; i++)
                        {
                            var block = new MaterialPropertyBlock();
                            renderer.GetPropertyBlock(block, i);
                            if (!block.isEmpty) materialProperties[i] = block;
                        }
                        parts.Add(new MeshPart
                        {
                            mesh = mesh, materials = materials, node = SnapshotNode(renderer.transform),
                            bones = bones, rootBone = rootBone, bounds = bounds,
                            rendererProperties = rendererProperties.isEmpty ? null : rendererProperties,
                            materialProperties = materialProperties, layer = renderer.gameObject.layer,
                            renderingLayerMask = renderer.renderingLayerMask, rendererPriority = renderer.rendererPriority,
                            sortingLayer = renderer.sortingLayerID, sortingOrder = renderer.sortingOrder,
                            shadows = renderer.shadowCastingMode, receiveShadows = renderer.receiveShadows,
                            lightProbes = renderer.lightProbeUsage, reflectionProbes = renderer.reflectionProbeUsage
                        });
                    }
                    if (parts.Count > 0)
                    {
                        var model = new HistoricalModel { parts = parts.ToArray(), modelYaw = pair.Value.DebugModelYaw, scale = root.lossyScale };
                        models.Add(key, model);
                        templates.TryAdd((unit.Type, (int)unit.Owner), model);
                        cachedModels++;
                    }

                    ModelNode SnapshotNode(Transform source)
                    {
                        if (!source || source == root || !source.IsChildOf(root)) return null;
                        if (nodes.TryGetValue(source, out var node)) return node;
                        node = new ModelNode
                        {
                            key = ReplayRig.Key(root, source), parent = SnapshotNode(source.parent), position = source.localPosition,
                            rotation = source.localRotation, scale = source.localScale
                        };
                        nodes.Add(source, node);
                        return node;
                    }
                }
                if (!hideLive || unit?.IsUnit != true) continue;
                foreach (var renderer in renderers)
                {
                    if (!liveVisibility.ContainsKey(renderer)) liveVisibility.Add(renderer, renderer.forceRenderingOff);
                    renderer.forceRenderingOff = true;
                }
            }
        }

        static HashSet<Renderer> LowerLodRenderers(Transform root)
        {
            var lower = new HashSet<Renderer>();
            foreach (var group in root.GetComponentsInChildren<LODGroup>())
            {
                if (!group.enabled) continue;
                var levels = group.GetLODs();
                for (int i = 1; i < levels.Length; i++)
                    foreach (var renderer in levels[i].renderers) lower.Add(renderer);
                if (levels.Length > 0)
                    foreach (var renderer in levels[0].renderers) lower.Remove(renderer);
            }
            return lower;
        }

        void RestoreLiveViews()
        {
            if (liveVisibility.Count > 0 || historicalViews.Count > 0) ResetReviewRenderHistory();
            ClearHistoricalViews();
            foreach (var pair in liveVisibility)
                if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
            liveVisibility.Clear();
        }

        void ClearHistoricalViews()
        {
            lastDashcamBefore = lastDashcamAfter = null;
            dashcamBefore.Clear(); dashcamAfter.Clear();
            historicalShots.Draw(System.Array.Empty<ReplayShot>(), 0);
            foreach (var view in historicalViews.Values)
            {
                if (!view.root) continue;
                view.root.SetActive(false);
                Destroy(view.root);
            }
            historicalViews.Clear();
        }

        void ClearModels()
        {
            ClearHistoricalViews();
            models.Clear();
            templates.Clear();
            historicalShots.Dispose();
            cachedModels = 0;
        }
    }
}

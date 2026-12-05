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
        sealed class MeshPart
        {
            public Mesh mesh;
            public Material[] materials;
            public MaterialPropertyBlock rendererProperties;
            public MaterialPropertyBlock[] materialProperties;
            public Matrix4x4 offset;
            public int layer, rendererPriority, sortingLayer, sortingOrder;
            public uint renderingLayerMask;
            public ShadowCastingMode shadows;
            public bool receiveShadows;
            public LightProbeUsage lightProbes;
            public ReflectionProbeUsage reflectionProbes;
        }

        sealed class HistoricalView
        {
            public GameObject root;
            public int frame;
        }

        readonly Dictionary<Renderer, bool> liveVisibility = new Dictionary<Renderer, bool>();
        readonly Dictionary<int, HistoricalView> historicalViews = new Dictionary<int, HistoricalView>();
        readonly Dictionary<int, MeshPart[]> models = new Dictionary<int, MeshPart[]>();
        readonly Dictionary<string, MeshPart[]> templates = new Dictionary<string, MeshPart[]>();
        readonly List<Mesh> bakedMeshes = new List<Mesh>();
        double scanAt;
        int cachedModels, historicalFrame;
        bool localFogReview, reviewFogHidden;

        bool CanToggleReviewFog => clip != null && !pending && localFogReview && !DuelRuntime.Active &&
            world != null && !world.DuelIsReplica && Sim.ZBattleSight.RadarFog(OzRadarLoss.RuleFor(world)) &&
            OzFogOfWar.HasRadarLossFog;

        internal bool HidesReviewFog(Camera camera) => camera == lens && reviewFogHidden && CanToggleReviewFog;

        static string ModelKey(DebugUnit unit) => unit.type + ":" + unit.owner;

        MeshPart[] ModelFor(DebugUnit unit)
        {
            if (models.TryGetValue(unit.id, out var parts)) return parts;
            return templates.TryGetValue(ModelKey(unit), out parts) ? parts : null;
        }

        bool ShowingIncident => selectedTick == report.triggerTick;

        void ResetReviewRenderHistory()
        {
            if (lens && lens.TryGetComponent<UniversalAdditionalCameraData>(out var data)) data.resetHistory = true;
        }

        bool HasHistoricalModel(DebugUnit unit) => ModelFor(unit)?.Length > 0;

        void LateUpdate()
        {
            if (clip == null || pending || capturingIncidentImage)
            {
                if (historicalViews.Count > 0) ClearHistoricalViews();
                if (armed && Time.unscaledTimeAsDouble >= scanAt)
                {
                    scanAt = Time.unscaledTimeAsDouble + .30;
                    CacheModels(false);
                }
                return;
            }
            if (!lens || ShowingIncident)
            {
                if (liveVisibility.Count > 0 || historicalViews.Count > 0) RestoreLiveViews();
                return;
            }
            CacheModels(true);
            historicalFrame++;
            foreach (var unit in clip.At(selectedTick).objects)
            {
                if (!unit.mobile || unit.destroyed) continue;
                if (!historicalViews.TryGetValue(unit.id, out var view))
                {
                    var parts = ModelFor(unit);
                    if (parts == null) continue;
                    view = CreateHistoricalView(parts);
                    historicalViews.Add(unit.id, view);
                }
                Vector3 position = ZGame.PxToWorld(unit.x, unit.y);
                position.y = game.GroundY(position.x, position.z);
                view.root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, unit.heading, 0));
                view.frame = historicalFrame;
                view.root.SetActiveFast(true);
            }
            foreach (var view in historicalViews.Values) view.root.SetActiveFast(view.frame == historicalFrame);
        }

        HistoricalView CreateHistoricalView(MeshPart[] parts)
        {
            var root = new GameObject("Debug replay model");
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, game.gameObject.scene);
            foreach (var part in parts)
            {
                if (!part.mesh) continue;
                var partObject = new GameObject(part.mesh.name) { layer = part.layer };
                partObject.transform.SetParent(root.transform, false);
                partObject.transform.localPosition = part.offset.GetColumn(3);
                partObject.transform.localRotation = part.offset.rotation;
                partObject.transform.localScale = part.offset.lossyScale;
                partObject.AddComponent<MeshFilter>().sharedMesh = part.mesh;
                var renderer = partObject.AddComponent<MeshRenderer>();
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
            return new HistoricalView { root = root };
        }

        void CacheModels(bool hideLive)
        {
            if (!game || world == null) return;
            foreach (var pair in game.Views)
            {
                if (!pair.Value) continue;
                var unit = world.GetAny(pair.Key);
                bool needsModel = unit?.IsUnit == true && !unit.Destroyed && !pair.Value.Dying &&
                    !models.ContainsKey(pair.Key) && cachedModels < 1024 &&
                    (!world.DuelIsReplica || !OzFogOfWar.Covers(unit));
                if (!needsModel && !hideLive) continue;
                var root = pair.Value.transform;
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                if (needsModel)
                {
                    var parts = new List<MeshPart>();
                    float modelYaw = UnitAim.ModelYaw(root.gameObject, unit, 180f);
                    var modelSpace = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, modelYaw, 0), root.lossyScale) * root.worldToLocalMatrix;
                    foreach (var renderer in renderers)
                    {
                        if (!renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy) continue;
                        Mesh mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                        if (!mesh && renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh && bakedMeshes.Count < 256)
                        {
                            mesh = new Mesh();
                            skinned.BakeMesh(mesh);
                            bakedMeshes.Add(mesh);
                        }
                        if (!mesh) continue;
                        var materials = renderer.sharedMaterials;
                        if (materials.Length == 0) continue;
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
                            mesh = mesh, materials = materials, offset = modelSpace * renderer.localToWorldMatrix,
                            rendererProperties = rendererProperties.isEmpty ? null : rendererProperties,
                            materialProperties = materialProperties, layer = renderer.gameObject.layer,
                            renderingLayerMask = renderer.renderingLayerMask, rendererPriority = renderer.rendererPriority,
                            sortingLayer = renderer.sortingLayerID, sortingOrder = renderer.sortingOrder,
                            shadows = renderer.shadowCastingMode, receiveShadows = renderer.receiveShadows,
                            lightProbes = renderer.lightProbeUsage, reflectionProbes = renderer.reflectionProbeUsage
                        });
                    }
                    var model = parts.ToArray();
                    if (model.Length > 0)
                    {
                        models.Add(pair.Key, model);
                        templates.TryAdd(unit.Type + ":" + (int)unit.Owner, model);
                        cachedModels++;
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
            foreach (var mesh in bakedMeshes)
                if (mesh) Destroy(mesh);
            bakedMeshes.Clear();
            cachedModels = 0;
        }
    }
}

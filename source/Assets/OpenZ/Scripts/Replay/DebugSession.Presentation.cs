using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ.Replay
{
    internal sealed partial class DebugSession
    {
        sealed class MeshPart
        {
            public Mesh mesh;
            public RenderParams[] surfaces;
            public Matrix4x4 offset;
        }

        readonly Dictionary<Renderer, bool> liveVisibility = new Dictionary<Renderer, bool>();
        readonly Dictionary<int, MeshPart[]> models = new Dictionary<int, MeshPart[]>();
        readonly Dictionary<string, MeshPart[]> templates = new Dictionary<string, MeshPart[]>();
        readonly List<Mesh> bakedMeshes = new List<Mesh>();
        double scanAt;
        int cachedModels;

        static string ModelKey(DebugUnit unit) => unit.type + ":" + unit.owner;

        MeshPart[] ModelFor(DebugUnit unit)
        {
            if (models.TryGetValue(unit.id, out var parts)) return parts;
            return templates.TryGetValue(ModelKey(unit), out parts) ? parts : null;
        }

        bool ShowingIncident => selectedTick == report.triggerTick;

        internal bool ShowsRecordedFrame(Camera view) => lens && view == lens && clip != null &&
            !pending && !capturingIncidentImage && !ShowingIncident;

        bool HasHistoricalModel(DebugUnit unit) => ModelFor(unit)?.Length > 0;

        void LateUpdate()
        {
            if (clip == null || pending || capturingIncidentImage)
            {
                if (armed && Time.unscaledTimeAsDouble >= scanAt)
                {
                    scanAt = Time.unscaledTimeAsDouble + .30;
                    CacheModels(false);
                }
                return;
            }
            if (!ShowsRecordedFrame(lens))
            {
                if (liveVisibility.Count > 0) RestoreLiveViews();
                return;
            }
            CacheModels(true);
            foreach (var unit in clip.At(selectedTick).objects)
            {
                if (!unit.mobile || unit.destroyed) continue;
                var parts = ModelFor(unit);
                if (parts == null) continue;
                Vector3 position = ZGame.PxToWorld(unit.x, unit.y);
                position.y = game.GroundY(position.x, position.z);
                var root = Matrix4x4.TRS(position, Quaternion.Euler(0, unit.heading, 0), Vector3.one);
                foreach (var part in parts)
                {
                    if (!part.mesh) continue;
                    var matrix = root * part.offset;
                    var bounds = WorldBounds(part.mesh.bounds, matrix);
                    for (int i = 0; i < part.surfaces.Length; i++)
                    {
                        var surface = part.surfaces[i];
                        if (!surface.material) continue;
                        surface.camera = lens;
                        surface.worldBounds = bounds;
                        Graphics.RenderMesh(surface, part.mesh, i, matrix);
                    }
                }
            }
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
                        var surfaces = new RenderParams[System.Math.Min(materials.Length, mesh.subMeshCount)];
                        for (int i = 0; i < surfaces.Length; i++)
                        {
                            if (!materials[i]) continue;
                            var block = new MaterialPropertyBlock();
                            renderer.GetPropertyBlock(block, i);
                            if (block.isEmpty) renderer.GetPropertyBlock(block);
                            surfaces[i] = new RenderParams(materials[i])
                            {
                                matProps = block.isEmpty ? null : block,
                                layer = renderer.gameObject.layer,
                                renderingLayerMask = renderer.renderingLayerMask,
                                rendererPriority = renderer.rendererPriority,
                                shadowCastingMode = renderer.shadowCastingMode,
                                receiveShadows = renderer.receiveShadows,
                                lightProbeUsage = renderer.lightProbeUsage,
                                reflectionProbeUsage = renderer.reflectionProbeUsage,
                                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion
                            };
                        }
                        if (surfaces.Length > 0) parts.Add(new MeshPart { mesh = mesh, surfaces = surfaces,
                            offset = modelSpace * renderer.localToWorldMatrix });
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

        static Bounds WorldBounds(Bounds local, Matrix4x4 matrix)
        {
            var x = matrix.MultiplyVector(Vector3.right * local.extents.x);
            var y = matrix.MultiplyVector(Vector3.up * local.extents.y);
            var z = matrix.MultiplyVector(Vector3.forward * local.extents.z);
            var extent = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(matrix.MultiplyPoint3x4(local.center), extent * 2f);
        }

        void RestoreLiveViews()
        {
            foreach (var pair in liveVisibility)
                if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
            liveVisibility.Clear();
        }

        void ClearModels()
        {
            models.Clear();
            templates.Clear();
            foreach (var mesh in bakedMeshes)
                if (mesh) Destroy(mesh);
            bakedMeshes.Clear();
            cachedModels = 0;
        }
    }
}

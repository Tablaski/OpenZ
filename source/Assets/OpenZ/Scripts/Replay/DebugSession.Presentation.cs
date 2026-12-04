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
            public Material[] materials;
            public Matrix4x4 offset;
            public MaterialPropertyBlock[] properties;
            public int layer;
            public bool useRecordedOwner, robot;
            Team? paintedOwner;

            public void SetRecordedOwner(Team owner)
            {
                if (!useRecordedOwner || paintedOwner == owner) return;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!TeamPaint.HasOwnerPaint(materials[i])) continue;
                    properties[i] ??= new MaterialPropertyBlock();
                    TeamPaint.WriteRecordedOwner(properties[i], owner, robot);
                }
                paintedOwner = owner;
            }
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
            if (!lens || ShowingIncident)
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
                    part.SetRecordedOwner((Team)unit.owner);
                    for (int i = 0; i < part.materials.Length && i < part.mesh.subMeshCount; i++)
                        if (part.materials[i]) Graphics.DrawMesh(part.mesh, root * part.offset, part.materials[i], part.layer,
                            lens, i, part.properties[i], ShadowCastingMode.On, true);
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
                    var unitPaint = root.GetComponent<TeamPaint>();
                    foreach (var renderer in renderers)
                    {
                        if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                        Mesh mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                        if (!mesh && renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh && bakedMeshes.Count < 256)
                        {
                            mesh = new Mesh();
                            skinned.BakeMesh(mesh);
                            bakedMeshes.Add(mesh);
                        }
                        if (!mesh) continue;
                        var materials = renderer.sharedMaterials;
                        var properties = new MaterialPropertyBlock[materials.Length];
                        for (int i = 0; i < materials.Length; i++)
                        {
                            var block = new MaterialPropertyBlock();
                            renderer.GetPropertyBlock(block, i);
                            if (block.isEmpty) renderer.GetPropertyBlock(block);
                            if (!block.isEmpty) properties[i] = block;
                        }
                        var partPaint = renderer.GetComponentInParent<TeamPaint>(true);
                        parts.Add(new MeshPart { mesh = mesh, materials = materials, properties = properties,
                            useRecordedOwner = !partPaint || partPaint == unitPaint, robot = unit.IsRobot,
                            layer = renderer.gameObject.layer, offset = root.worldToLocalMatrix * renderer.localToWorldMatrix });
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

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    /// <summary>Opt-in renderer experiment for intact pillars on Desert P08M01.</summary>
    internal sealed class OzDesertRockBatches : MonoBehaviour
    {
        internal const string Argument = "-oz-batch-desert-rocks";
        internal const string CullArgument = "-oz-cull-desert-rock-batches";
        const float CellSize = 32f;
        const int MaxBatch = 511;
        static bool? optedIn;
        static readonly bool cullOptedIn = Array.IndexOf(Environment.GetCommandLineArgs(), CullArgument) >= 0;

        internal sealed class Entry
        {
            public MeshRenderer Renderer;
            public Group Batch;
            public int Index;
        }

        internal sealed class Group
        {
            public Mesh Mesh;
            public RenderParams Parameters;
            public Bounds Bounds;
            public readonly List<Entry> Entries = new List<Entry>();
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
        }

        readonly Dictionary<(Mesh mesh, Material material, Vector2Int cell, int layer, uint renderingLayers,
            ShadowCastingMode shadows, bool receive, LightProbeUsage probes, ReflectionProbeUsage reflections,
            MotionVectorGenerationMode motion, int priority), Group> groups = new();
        struct SectorPlane { public Vector3 Normal, AbsoluteNormal; public float Distance, ShadowReach; }
        readonly Plane[] frustum = new Plane[6];
        readonly SectorPlane[] sectorPlanes = new SectorPlane[6];
        bool logged;
        bool hasRealtimeProbes;
        bool hasOtherSceneShadowLights;
        float lastNightShadows = -10f;

        internal static Entry Register(RockPillar rock)
        {
            optedIn ??= cullOptedIn || Array.IndexOf(Environment.GetCommandLineArgs(), Argument) >= 0;
            var game = ZGame.I;
            if (!optedIn.Value || !game || game.level != "SMP08M01" || !SystemInfo.supportsInstancing) return null;
            var intact = rock.pillar;
            if (!intact || !intact.activeInHierarchy || !intact.TryGetComponent<MeshRenderer>(out var renderer) ||
                !intact.TryGetComponent<MeshFilter>(out var filter) || !renderer.enabled || renderer.forceRenderingOff ||
                renderer.HasPropertyBlock() || renderer.probeAnchor || renderer.lightProbeProxyVolumeOverride ||
                (renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 65534) || renderer.isPartOfStaticBatch)
                return null;
            var mesh = filter.sharedMesh;
            var material = renderer.sharedMaterial;
            if (!mesh || mesh.subMeshCount != 1 || !material || !material.enableInstancing ||
                material.renderQueue > (int)RenderQueue.GeometryLast || renderer.sharedMaterials.Length != 1 ||
                (renderer.lightProbeUsage != LightProbeUsage.Off && renderer.lightProbeUsage != LightProbeUsage.BlendProbes))
                return null;

            if (!game.TryGetComponent<OzDesertRockBatches>(out var batches))
                batches = game.gameObject.AddComponent<OzDesertRockBatches>();
            if (!batches.enabled) return null;
            var p = intact.transform.position;
            var cell = new Vector2Int(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
            var key = (mesh, material, cell, intact.layer, renderer.renderingLayerMask, renderer.shadowCastingMode,
                renderer.receiveShadows, renderer.lightProbeUsage, renderer.reflectionProbeUsage,
                renderer.motionVectorGenerationMode, renderer.rendererPriority);
            if (!batches.groups.TryGetValue(key, out var group))
            {
                group = new Group { Mesh = mesh, Bounds = renderer.bounds, Parameters = new RenderParams(material)
                {
                    layer = intact.layer,
                    renderingLayerMask = renderer.renderingLayerMask,
                    shadowCastingMode = renderer.shadowCastingMode,
                    receiveShadows = renderer.receiveShadows,
                    lightProbeUsage = renderer.lightProbeUsage,
                    reflectionProbeUsage = renderer.reflectionProbeUsage,
                    motionVectorMode = renderer.motionVectorGenerationMode,
                    rendererPriority = renderer.rendererPriority
                } };
                batches.groups.Add(key, group);
            }
            else group.Bounds.Encapsulate(renderer.bounds);
            var entry = new Entry { Renderer = renderer, Batch = group, Index = group.Entries.Count };
            group.Entries.Add(entry);
            group.Matrices.Add(intact.transform.localToWorldMatrix);
            renderer.forceRenderingOff = true;
            return entry;
        }

        internal static void Unregister(Entry entry)
        {
            if (entry?.Batch == null) return;
            var group = entry.Batch;
            int last = group.Entries.Count - 1;
            group.Entries[entry.Index] = group.Entries[last];
            group.Entries[entry.Index].Index = entry.Index;
            group.Matrices[entry.Index] = group.Matrices[last];
            group.Entries.RemoveAt(last);
            group.Matrices.RemoveAt(last);
            entry.Batch = null;
            if (entry.Renderer) entry.Renderer.forceRenderingOff = false;
        }

        void Awake()
        {
            if (!cullOptedIn) return;
            foreach (var probe in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                if (probe.mode == ReflectionProbeMode.Realtime) { hasRealtimeProbes = true; break; }
            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (light.gameObject.scene == gameObject.scene && light != RenderSettings.sun && light.shadows != LightShadows.None)
                { hasOtherSceneShadowLights = true; break; }
        }

        Camera CullingCamera(out int otherLayers)
        {
            otherLayers = 0;
            if (NightGrade.NightK > 0.01f) lastNightShadows = Time.unscaledTime;
            if (hasRealtimeProbes || OzWaterMirror.MayRenderObjectReflections || OzFpsView.On || OpenZEnding.Running ||
                OzUeHooks.Active || Time.unscaledTime - lastNightShadows < 4f) return null;
            var camera = Camera.main;
            if (!camera || !camera.isActiveAndEnabled || !camera.TryGetComponent<RtsCamera>(out var rig) || !rig.isActiveAndEnabled) return null;
            int count = OzBattleViewCulling.GetCameras(out var cameras);
            for (int i = 0; i < count; i++)
            {
                var other = cameras[i];
                if (other && other != camera && other.isActiveAndEnabled) otherLayers |= other.cullingMask;
            }
            return camera;
        }

        void PrepareSectorPlanes(Camera camera, Vector3 lightDirection)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, frustum);
            for (int i = 0; i < frustum.Length; i++)
            {
                var plane = frustum[i];
                var n = plane.normal;
                sectorPlanes[i] = new SectorPlane
                {
                    Normal = n,
                    AbsoluteNormal = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)),
                    Distance = plane.distance,
                    ShadowReach = Mathf.Max(0f, Vector3.Dot(n, lightDirection))
                };
            }
        }

        static float LowestShadowReceiver(Camera camera, float shadowDistance)
        {
            // URP receivers beyond the shadow distance cannot show a directional shadow.
            // Take the minimum over the entire near and far rectangles, including a safety margin.
            float far = Mathf.Clamp(shadowDistance + 8f, camera.nearClipPlane, camera.farClipPlane);
            float floor = float.PositiveInfinity;
            for (int corner = 0; corner < 4; corner++)
            {
                var point = new Vector3(corner & 1, corner >> 1, camera.nearClipPlane);
                floor = Mathf.Min(floor, camera.ViewportToWorldPoint(point).y);
                point.z = far;
                floor = Mathf.Min(floor, camera.ViewportToWorldPoint(point).y);
            }
            return floor - 2f;
        }

        bool OutsideSector(Group group, bool directionalShadows, float receiverFloor, float inverseFall)
        {
            bool castsShadows = group.Parameters.shadowCastingMode != ShadowCastingMode.Off;
            if (castsShadows && !directionalShadows) return false;
            var center = group.Bounds.center;
            var extents = group.Bounds.extents;
            float rayLength = castsShadows ? Mathf.Max(0f, center.y + extents.y - receiverFloor) * inverseFall : 0f;
            for (int i = 0; i < sectorPlanes.Length; i++)
            {
                ref readonly var plane = ref sectorPlanes[i];
                float radius = Vector3.Dot(plane.AbsoluteNormal, extents);
                if (Vector3.Dot(plane.Normal, center) + plane.Distance + radius + plane.ShadowReach * rayLength < -0.5f)
                    return true;
            }
            return false;
        }

        void LateUpdate()
        {
            try
            {
                long started = OzPerfNumbers.DetailedCapture ? OzPerfNumbers.Now() : 0;
                int count = 0, draws = 0, sectorsSkipped = 0;
                int otherLayers = 0;
                var camera = cullOptedIn ? CullingCamera(out otherLayers) : null;
                var sun = camera ? RenderSettings.sun : null;
                var pipeline = camera ? GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset : null;
                var lightDirection = sun ? sun.transform.forward : Vector3.zero;
                // This scene has one authored shadow light by day. The night rigs can add
                // local shadow casters, so keep submitting their sectors until they have faded.
                bool directionalShadows = camera && sun && sun.isActiveAndEnabled && sun.type == LightType.Directional &&
                    lightDirection.y < -0.05f && pipeline &&
                    (!pipeline.supportsAdditionalLightShadows || !hasOtherSceneShadowLights);
                float receiverFloor = directionalShadows ? LowestShadowReceiver(camera, pipeline.shadowDistance) : 0f;
                float inverseFall = directionalShadows ? -1f / lightDirection.y : 0f;
                if (camera) PrepareSectorPlanes(camera, lightDirection);
                foreach (var group in groups.Values)
                {
                    int total = group.Matrices.Count;
                    if (total == 0) continue;
                    count += total;
                    if (camera && (otherLayers & (1 << group.Parameters.layer)) == 0 &&
                        OutsideSector(group, directionalShadows, receiverFloor, inverseFall)) { sectorsSkipped++; continue; }
                    for (int start = 0; start < total; start += MaxBatch)
                    {
                        var parameters = group.Parameters;
                        parameters.worldBounds = group.Bounds;
                        Graphics.RenderMeshInstanced(parameters, group.Mesh, 0, group.Matrices,
                            Math.Min(MaxBatch, total - start), start);
                        draws++;
                    }
                }
                if (started != 0)
                {
                    OzPerfNumbers.RockSubmissionDone(started);
                    OzBattleViewCulling.SkippedRockSectors += sectorsSkipped;
                }
                if (!logged)
                {
                    logged = true;
                    Debug.Log($"[OpenZ Rock Batches] {count} intact pillars in {draws} instanced submissions, {sectorsSkipped} sectors skipped, daytime shadow culling {directionalShadows}");
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[OpenZ Rock Batches] Restoring the original renderers: {error.Message}");
                enabled = false;
            }
        }

        void OnDisable()
        {
            foreach (var group in groups.Values)
                while (group.Entries.Count != 0)
                    Unregister(group.Entries[group.Entries.Count - 1]);
            groups.Clear();
        }
    }
}

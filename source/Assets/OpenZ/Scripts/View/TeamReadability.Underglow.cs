using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public partial class TeamReadability
    {
        const int GlowBatchSize = 128; // Matches the shader's fixed instancing buffer.
        const float GlowReach = 1.40f, GlowCorner = .95f, GlowGain = .28f, ReferenceHalfWidth = 1.66f;
        static readonly int GlowTintId = Shader.PropertyToID("_GlowTint"), GlowShapeId = Shader.PropertyToID("_GlowShape");
        Dictionary<int, Bounds> glowFootprints;
        Matrix4x4[] glowMatrices;
        Vector4[] glowShapes, glowTints, teamTints;
        Material glowMaterial;
        MaterialPropertyBlock glowProperties;
        Camera glowCamera;
        UniversalAdditionalCameraData glowCameraData;
        Plane[] glowPlanes;
        bool glowMaterialTried;
        int glowCount;

        bool BeginUnderglow(float weight)
        {
            if (!SystemInfo.supportsInstancing || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline)
                return false;
            var camera = Camera.main;
            if (glowCamera != camera)
            {
                glowCamera = camera;
                glowCameraData = camera ? camera.GetComponent<UniversalAdditionalCameraData>() : null;
            }
            if (!camera || !(glowCameraData ? glowCameraData.requiresDepthTexture : pipeline.supportsCameraDepthTexture)) return false;
            if (!glowMaterialTried)
            {
                glowMaterialTried = true;
                var asset = Resources.Load<Material>("M_OpenZTeamUnderglow");
                if (asset && asset.shader.isSupported && asset.enableInstancing)
                    glowMaterial = asset;
            }
            if (!glowMaterial) return false;

            glowFootprints ??= new Dictionary<int, Bounds>();
            glowMatrices ??= new Matrix4x4[GlowBatchSize];
            glowShapes ??= new Vector4[GlowBatchSize];
            glowTints ??= new Vector4[GlowBatchSize];
            teamTints ??= new Vector4[unitDiscs.Length];
            glowProperties ??= new MaterialPropertyBlock();
            glowPlanes ??= new Plane[6];
            GeometryUtility.CalculateFrustumPlanes(camera, glowPlanes);
            glowCount = 0;
            for (int i = 0; i < teamTints.Length; i++)
            {
                var color = TeamColors.Disc((Team)i).linear;
                float highest = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
                float gain = GlowGain * weight * (i == 0 ? nightGainEmpty : 1f);
                teamTints[i] = new Vector4(color.r / highest, color.g / highest, color.b / highest, gain);
            }
            return true;
        }

        void QueueUnderglow(UnitView view, Vector3 position)
        {
            var unit = view.Obj;
            var root = view.transform;
            var rotation = Quaternion.Euler(0f, root.eulerAngles.y, 0f);
            Bounds chassis = default;
            if (unit.Kind != ZKind.Robot && !glowFootprints.TryGetValue(unit.Id, out chassis))
            {
                chassis = MeasureChassis(root);
                glowFootprints.Add(unit.Id, chassis);
            }
            Vector2 half;
            if (chassis.size.sqrMagnitude > 0f)
            {
                var scale = root.lossyScale;
                half = new Vector2(chassis.extents.x * Mathf.Abs(scale.x), chassis.extents.z * Mathf.Abs(scale.z));
                var offset = Vector3.Scale(chassis.center, scale);
                offset.y = 0f;
                position += rotation * offset;
            }
            else
            {
                float radius = Radius(view);
                half = new Vector2(radius, radius);
            }
            float proportion = Mathf.Min(1f, half.x / ReferenceHalfWidth);
            float reach = GlowReach * proportion;
            var size = new Vector3(2f * (half.x + reach), 1.6f, 2f * (half.y + reach));
            // A rotation around the unit's heading fits inside the footprint's diagonal.
            float diagonal = new Vector2(size.x, size.z).magnitude;
            if (!GeometryUtility.TestPlanesAABB(glowPlanes, new Bounds(position, new Vector3(diagonal, size.y, diagonal)))) return;
            glowMatrices[glowCount] = Matrix4x4.TRS(position, rotation, size);
            glowShapes[glowCount] = new Vector4(half.x, half.y, GlowCorner * proportion, reach);
            glowTints[glowCount] = teamTints[(int)unit.Owner];
            if (++glowCount == GlowBatchSize) FlushUnderglow();
        }

        static Bounds MeasureChassis(Transform root)
        {
            Bounds footprint = default;
            bool found = false;
            var inverse = root.worldToLocalMatrix;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || !renderer.sharedMaterial) continue;
                string name = renderer.name;
                if (!name.Contains("hull", StringComparison.OrdinalIgnoreCase) &&
                    !name.Contains("track", StringComparison.OrdinalIgnoreCase) &&
                    !name.Contains("wheel", StringComparison.OrdinalIgnoreCase)) continue;
                var matrix = inverse * renderer.localToWorldMatrix;
                var bounds = renderer.localBounds;
                var x = Abs(matrix.MultiplyVector(new Vector3(bounds.extents.x, 0f, 0f)));
                var y = Abs(matrix.MultiplyVector(new Vector3(0f, bounds.extents.y, 0f)));
                var z = Abs(matrix.MultiplyVector(new Vector3(0f, 0f, bounds.extents.z)));
                var part = new Bounds(matrix.MultiplyPoint3x4(bounds.center), 2f * (x + y + z));
                if (found) footprint.Encapsulate(part);
                else { footprint = part; found = true; }
            }
            return footprint;

            static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        }

        void FlushUnderglow()
        {
            if (glowCount == 0) return;
            glowProperties.SetVectorArray(GlowShapeId, glowShapes);
            glowProperties.SetVectorArray(GlowTintId, glowTints);
            var draw = new RenderParams(glowMaterial)
            {
                camera = glowCamera,
                matProps = glowProperties,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
            };
            Graphics.RenderMeshInstanced(draw, NightMeshes.Cube(), 0, glowMatrices, glowCount);
            glowCount = 0;
        }

    }
}

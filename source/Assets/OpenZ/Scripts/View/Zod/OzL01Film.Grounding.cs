using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class ZodBriefing
    {
        // The visibility hooks used by the headlamps, engine and trail all consult
        // this set, including effects that are drawn outside a unit's hierarchy.
        internal static bool BeginBikeCutaway(UnitView view) => endEnemyViews.Add(view);
        internal static void EndBikeCutaway(UnitView view) => endEnemyViews.Remove(view);
    }

    public sealed partial class OzL01Film
    {
        UnitView cutawayBike;
        bool ownsCutaway;
        readonly List<Renderer> bikeParts = new List<Renderer>(36);
        readonly HashSet<Renderer> mutedBikeParts = new HashSet<Renderer>();

        // Keep this separate from the chairs/squad reveal. The player gets
        // the mounted character only at handover, including a Space skip.
        void HoldBikeForPlay()
        {
            if (!redFilm || released || !game || game.World == null) return;
            if (!cutawayBike)
            {
                if (ownsCutaway) ReturnBike();
                foreach (var o in game.World.Objects)
                {
                    if (o == null || !o.IsGeneralBike || o.Destroyed ||
                        !game.Views.TryGetValue(o.Id, out var view) || !view) continue;
                    cutawayBike = view;
                    ownsCutaway = ZodBriefing.BeginBikeCutaway(view);
                    break;
                }
            }
            if (!cutawayBike) return;
            // Parts can be added after the initial build during warmup.
            cutawayBike.GetComponentsInChildren<Renderer>(true, bikeParts);
            foreach (var r in bikeParts)
            {
                if (!r || r.forceRenderingOff) continue;
                mutedBikeParts.Add(r);
                r.forceRenderingOff = true;
            }
        }

        void ReturnBike()
        {
            if (ownsCutaway) ZodBriefing.EndBikeCutaway(cutawayBike);
            ownsCutaway = false;
            cutawayBike = null;
            foreach (var r in mutedBikeParts) if (r) r.forceRenderingOff = false;
            mutedBikeParts.Clear();
            bikeParts.Clear();
        }

        Transform parkedBike;
        void BuildParkedBike()
        {
            // Bare chassis FBX only. It has no pilot, UnitView, engine or lamp script.
            parkedBike = new GameObject("Zod's parked motorcycle").transform;
            parkedBike.SetParent(transform, false);
            parkedBike.gameObject.SetActive(false);
            var art = Instantiate(Need<GameObject>("OpenZ/Zod/Bike/GeneralBike"), parkedBike, false);
            foreach (var c in art.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var r in art.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer = 0;
                r.renderingLayerMask = 1u;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            Vector3 a = Vector3.zero, b = Vector3.zero;
            foreach (var t in art.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "WheelFront") a = parkedBike.InverseTransformPoint(t.position);
                if (t.name == "WheelRear") b = parkedBike.InverseTransformPoint(t.position);
            }
            // Scale and roll are independent of the pilot. Fit each tire to the actual sand.
            float size = 3.04f / (2.3f * .825f * .90f);
            var centre = chairs + new Vector3(4.18f, 0, 8.14f);
            var yaw = Quaternion.AngleAxis(63.5f, Vector3.up);
            var span = (a - b) * size;
            var step = yaw * span * .5f;
            float pitch = -Mathf.Atan2(Ground(centre + step) - Ground(centre - step), Mathf.Max(.1f, span.z));
            var pose = yaw * Quaternion.Euler(pitch * Mathf.Rad2Deg, 0, -7.5f);
            var leftTire = pose * (a.x * Vector3.right + a.z * Vector3.forward) * size;
            var rightTire = pose * (b.x * Vector3.right + b.z * Vector3.forward) * size;
            var origin = centre - (leftTire + rightTire) * .5f;
            origin.y = Mathf.Max(Ground(origin + leftTire) - leftTire.y, Ground(origin + rightTire) - rightTire.y) + .003f;
            parkedBike.localScale = Vector3.one * size;
            parkedBike.SetPositionAndRotation(origin, pose);
        }

        // Draw the actual posed silhouettes into a small offscreen mat. Red
        // stores the sun projection, green stores contact with the ground. Max
        // blending prevents stacked chair parts from producing black seams.
        struct CampCaster
        {
            public Renderer renderer;
            public int submesh;
        }
        readonly List<CampCaster> campCasters = new List<CampCaster>(80);
        MeshRenderer sandReceiver;
        Mesh campSand;
        Material sandMaterial;
        RenderTexture sandMask;
        CommandBuffer campDraw;
        Vector3 sandCentre;
        const float ShadowSpan = 34f;
        const int ShadowWidth = 768;

        void CampCasters(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer skin) mesh = skin.sharedMesh;
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
                if (!mesh) continue;
                var materials = r.sharedMaterials;
                for (int i = 0; i < Mathf.Min(materials.Length, mesh.subMeshCount); ++i)
                {
                    if (!materials[i] || materials[i].renderQueue > 2500) continue;
                    campCasters.Add(new CampCaster { renderer = r, submesh = i });
                }
            }
        }

        void BuildLandingSet()
        {
            HoldBikeForPlay();
            BuildParkedBike();
            var shader = Resources.Load<Shader>("OpenZ/FX/OzL01CampShadow");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("[OpenZ L01] camp projection not supported");
                return;
            }
            CampCasters(ship);
            CampCasters(set.Root);
            foreach (var p in players) CampCasters(p.walker);
            CampCasters(general);
            CampCasters(parkedBike);
            sandCentre = Vector3.Lerp(pad, chairs, .53f);
            sandCentre.y = Ground(sandCentre);
            const int cells = 68, stride = cells + 1;
            var vertices = new Vector3[stride * stride];
            var tex = new Vector2[vertices.Length];
            var triangles = new int[cells * cells * 6];
            int k = 0;
            for (int z = 0; z <= cells; z++)
            for (int x = 0; x <= cells; x++)
            {
                int i = z * stride + x;
                var uv = tex[i] = new Vector2((float)x / cells, (float)z / cells);
                var p = sandCentre + new Vector3(uv.x - .5f, 0, uv.y - .5f) * ShadowSpan;
                p.y = Ground(p) + .015f;
                vertices[i] = p - sandCentre;
                if (x == cells || z == cells) continue;
                triangles[k++] = i; triangles[k++] = i + stride; triangles[k++] = i + 1;
                triangles[k++] = i + 1; triangles[k++] = i + stride; triangles[k++] = i + stride + 1;
            }
            var go = new GameObject("Landing party sand receiver");
            go.transform.SetParent(transform, false);
            go.transform.position = sandCentre;
            campSand = new Mesh { name = go.name, vertices = vertices, uv = tex, triangles = triangles };
            campSand.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = campSand;
            sandReceiver = go.AddComponent<MeshRenderer>();
            sandReceiver.enabled = false;
            sandReceiver.shadowCastingMode = ShadowCastingMode.Off;
            sandReceiver.receiveShadows = false;
            sandReceiver.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            sandReceiver.lightProbeUsage = LightProbeUsage.Off;
            sandMaterial = new Material(shader) { name = "L01 sand penumbra", hideFlags = HideFlags.DontSave };
            sandMaterial.SetVector("_SandRegion", new Vector4(sandCentre.x, sandCentre.z, sandCentre.y, 1f / ShadowSpan));
            sandReceiver.sharedMaterial = sandMaterial;
            sandMask = new RenderTexture(ShadowWidth, ShadowWidth, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "L01 cast and contact", hideFlags = HideFlags.DontSave, useMipMap = false,
                autoGenerateMips = false, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            sandMaterial.SetTexture("_CampMask", sandMask);
            campDraw = new CommandBuffer { name = "L01 camp silhouettes" };
            Debug.Log($"[OpenZ L01] cast and contact ready, {campCasters.Count} painted surfaces, bike held={cutawayBike != null}");
        }

        void DrawLandingSet()
        {
            HoldBikeForPlay();
            bool visible = now >= Signal && now < PullBack && general && general.gameObject.activeInHierarchy;
            if (parkedBike && parkedBike.gameObject.activeSelf != visible) parkedBike.gameObject.SetActive(visible);
            if (!sandReceiver) return;
            sandReceiver.enabled = false;
            if (now < 5.19f || now >= PullBack || !ship) return;
            if (!sandMask.IsCreated() && !sandMask.Create()) return;
            var sun = RenderSettings.sun;
            Vector3 ray = sun ? sun.transform.forward : new Vector3(-.84f, -.61f, .34f);
            Vector2 slip = new Vector2(ray.x, ray.z);
            slip = Vector2.ClampMagnitude(slip / Mathf.Max(.25f, -ray.y), 1.26f);
            sandMaterial.SetVector("_CampRay", new Vector4(slip.x, slip.y, Ease(5.19f, Impact - .16f, now), 1f / ShadowWidth));
            campDraw.Clear();
            campDraw.SetRenderTarget(sandMask);
            campDraw.ClearRenderTarget(false, true, Color.black);
            foreach (var c in campCasters)
            {
                var r = c.renderer;
                if (!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                campDraw.DrawRenderer(r, sandMaterial, c.submesh, 0);
                campDraw.DrawRenderer(r, sandMaterial, c.submesh, 1);
            }
            var saved = RenderTexture.active;
            try { Graphics.ExecuteCommandBuffer(campDraw); }
            finally { RenderTexture.active = saved; }
            sandReceiver.enabled = true;
        }

        void ReleaseLandingSet()
        {
            ReturnBike();
            if (parkedBike) parkedBike.gameObject.SetActive(false);
            if (sandReceiver) sandReceiver.enabled = false;
            if (campDraw != null) { campDraw.Release(); campDraw = null; }
            if (sandMask)
            {
                if (sandMask.IsCreated()) sandMask.Release();
                Destroy(sandMask);
            }
            if (sandMaterial) Destroy(sandMaterial);
            if (campSand) Destroy(campSand);
            campCasters.Clear();
        }
    }
}

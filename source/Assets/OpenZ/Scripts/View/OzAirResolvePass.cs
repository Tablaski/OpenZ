using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    // At the end of geometry the colour buffer already has its hardware MSAA
    // resolve. Read that image directly. Blitting the resolve back to MSAA
    // before compositing only duplicates each pixel into four identical samples.
    internal sealed class OzAirResolvePass : ScriptableRenderPass
    {
        internal Material lens;
        internal OzAirResolvePass()
        {
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Color | ScriptableRenderPassInput.Depth);
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        }
        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var res = frame.Get<UniversalResourceData>();
            var src = res.activeColorTexture;
            var desc = graph.GetTextureDesc(src);
            desc.name = "OpenZ atmosphere";
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            var dst = graph.CreateTexture(desc);
            var optical = frame.GetOrCreate<OzSmokeFog.Layer>().depth;
            var air = new RenderGraphUtils.BlitMaterialParameters(src, dst, lens, 0);
            using (var b = graph.AddBlitPass(air, passName:"OpenZ atmosphere", returnBuilder:true, file:"OzAirResolvePass.cs"))
            {
                b.UseTexture(res.cameraDepthTexture, AccessFlags.Read);
                if (optical.IsValid()) b.UseTexture(optical, AccessFlags.Read);
                if (res.mainShadowsTexture.IsValid()) b.UseTexture(res.mainShadowsTexture, AccessFlags.Read);
            }
            res.cameraColor = dst;
        }
    }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    // Gameplay has a final resolved frame before the atmospheric composite. Scope the
    // replacement to the main camera. Keep the renderer asset and every other camera
    // on their regular pass, including the menu, feeds, icons and stack overlays.
    internal static class OzAirRoute
    {
        static Camera owner;
        static FullScreenPassRendererFeature held;
        static OzAirResolvePass air;
        static Material source, lens;
        static bool reported;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oz-classic-air") >= 0 ||
                SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 ||
                SystemInfo.graphicsShaderLevel < 50) return;
            air = new OzAirResolvePass();
            RenderPipelineManager.beginCameraRendering += Before;
            RenderPipelineManager.endCameraRendering += After;
            Application.quitting += Stop;
        }

        static void Before(ScriptableRenderContext ctx, Camera c)
        {
            if (held || !c || c.cameraType != CameraType.Game || !c.allowMSAA || c.targetTexture ||
                !c.TryGetComponent<RtsCamera>(out var rts) || !rts.isActiveAndEnabled ||
                !c.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                data.renderType != CameraRenderType.Base || !data.renderPostProcessing) return;
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!rp || rp.msaaSampleCount < 2 || rp.rendererDataList.Length == 0 ||
                !rp.rendererDataList[0] || data.scriptableRenderer != rp.GetRenderer(0)) return;
            var stack = data.cameraStack;
            if (stack != null && stack.Count > 0) return;
            var features = rp.rendererDataList[0].rendererFeatures;
            for (int i = 0; i < features.Count; ++i)
            {
                if (!(features[i] is FullScreenPassRendererFeature feature) || !feature ||
                    !feature.isActive || feature.name != "OpenZ Atmosphere" || feature.passIndex != 0 ||
                    !feature.passMaterial || !feature.passMaterial.HasProperty("_OzThinAir")) continue;
                if (!lens || source != feature.passMaterial)
                {
                    if (lens) Object.Destroy(lens);
                    source = feature.passMaterial;
                    lens = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
                    // On Radeon keep the native resolve, but integrate haze independently
                    // per pixel. Do not share derivatives across moving depth boundaries.
                    lens.SetFloat("_OzThinAir", SystemInfo.graphicsDeviceVendorID == 0x1002 ? 0f : 1f);
                }
                air.lens = lens;
                data.scriptableRenderer.EnqueuePass(air);
                owner = c;
                held = feature;
                feature.SetActive(false);
                if (!reported) { reported = true; Debug.Log("[OpenZ] Direct gameplay atmosphere, native MSAA resolve."); }
                return;
            }
        }

        static void After(ScriptableRenderContext ctx, Camera c)
        {
            if (!held || owner != c) return;
            held.SetActive(true);
            held = null;
            owner = null;
        }

        static void Stop()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            RenderPipelineManager.endCameraRendering -= After;
            if (held) held.SetActive(true);
            if (lens) Object.Destroy(lens);
        }
    }
#endif
}

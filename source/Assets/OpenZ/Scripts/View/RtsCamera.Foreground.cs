// OpenZ. Near-field treatment for the main tactical and first-person camera.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public partial class RtsCamera
    {
        static readonly int RimParams=Shader.PropertyToID("_OZNearRim");
        static readonly int RimEye=Shader.PropertyToID("_OZRimEye");
        Camera tacticalEye;
        Material nearGlass;
        NearGlassPass nearPass;
        bool rimActive, briefingLens;



        internal void BeginDesertLens()
        {
            if (briefingLens || isActiveAndEnabled || !Application.isPlaying) return;
            briefingLens=true;
            tacticalEye=GetComponent<Camera>();
            RenderPipelineManager.beginCameraRendering+=BeforeTactical;
        }

        void EndDesertLens()
        {
            if (!briefingLens) return;
            briefingLens=false;
            EndTactical();
        }

        void OnDestroy() => EndDesertLens();
        internal int SoftPasses => nearPass?.recorded ?? 0;
        void OnEnable()
        {
            EndDesertLens();
            if (!Application.isPlaying) return;
            tacticalEye=GetComponent<Camera>();
            // A single invalid HDR sample can spread over the field through bloom.
            // Protect the base camera before its first draw, including after a handoff.
            if (tacticalEye && tacticalEye.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                && data.renderType == CameraRenderType.Base)
                data.stopNaN = true;
            RenderPipelineManager.beginCameraRendering+=BeforeTactical;
            RenderPipelineManager.endCameraRendering+=AfterTactical;
        }

        void EndTactical()
        {
            RenderPipelineManager.beginCameraRendering-=BeforeTactical;
            RenderPipelineManager.endCameraRendering-=AfterTactical;
            if(rimActive) Shader.SetGlobalVector(RimParams,Vector4.zero);
            rimActive=false;
            if(nearGlass) CoreUtils.Destroy(nearGlass);
            nearPass=null;
        }

        void BeforeTactical(ScriptableRenderContext unused,Camera cam)
        {
            if(cam!=tacticalEye || !cam || !ZGame.I) return;
            if(OzFpsView.On && OzFpsView.I && OzFpsView.I.Cam==cam && !cam.orthographic)
            {
                AddNearLens(cam,1f,1f,false,true);
                return;
            }
            if(briefingLens)
            {
                if(ZodFlyover.Live==null || !ZodFlyover.Live.Active) return;
                float plane=Vector3.Dot(focus-cam.transform.position,cam.transform.forward);
                if (plane>35f && plane<164f)
                    AddNearLens(cam,plane,.83f,true);
                return;
            }
            if(yawHeld || !FreeLook || InputLocked) return;
            var eye=cam.transform.position;
            float depth=Vector3.Dot(focus-eye,cam.transform.forward);
            if(depth<10f || depth>140f) return;
            float amount=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(39f,64f,eye.y));
            if(amount<.001f) return;
            // Do not change any auxiliary, reflection, character or briefing camera.
            Shader.SetGlobalVector(RimEye,new Vector4(eye.x,eye.y,eye.z,0));
            Shader.SetGlobalVector(RimParams,new Vector4(1f/depth,amount,mapSizeMeters.x,mapSizeMeters.y));
            rimActive=true;
            AddNearLens(cam,depth,amount,false);
        }

        void AddNearLens(Camera cam,float depth,float amount,bool flying,bool firstPerson=false)
        {
            if(!cam.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.scriptableRenderer==null) return;
            if(!nearGlass)
            {
                var sh=Resources.Load<Shader>("OpenZ/TacticalNear");
                if(!sh || !sh.isSupported)return;
                nearGlass=CoreUtils.CreateEngineMaterial(sh);
                nearPass=new NearGlassPass(nearGlass);
            }
            nearPass.firstPerson=firstPerson;
            nearGlass.SetFloat("_FlyLens",flying ? 1f : 0f);
            nearGlass.SetVector("_FocalSpan",new Vector4(1f/depth,amount,mapSizeMeters.x,mapSizeMeters.y));
            data.scriptableRenderer.EnqueuePass(nearPass);
        }
        void AfterTactical(ScriptableRenderContext unused,Camera cam)
        {
            if(cam!=tacticalEye || !rimActive)return;
            Shader.SetGlobalVector(RimParams,Vector4.zero);
            rimActive=false;
        }

        sealed class NearGlassPass : ScriptableRenderPass
        {
            readonly Material lens;
            static readonly int VeilId = Shader.PropertyToID("_OZFrontVeil");
            internal bool firstPerson;
            static readonly int FxGain=Shader.PropertyToID("_OzNearFx");
            internal int recorded;
            public NearGlassPass(Material m)
            {
                lens=m;
                requiresIntermediateTexture=true;
                renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing+2;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var res=frame.Get<UniversalResourceData>();
                if (!lens || res.isActiveTargetBackBuffer || !res.cameraDepthTexture.IsValid())return;
                var src=res.activeColorTexture;
                var desc=graph.GetTextureDesc(src);
                desc.name="Tactical near focus";
                desc.clearBuffer=false;
                desc.msaaSamples=MSAASamples.None;
                desc.bindTextureMS=false;
                var dst=graph.CreateTexture(desc);
                if (firstPerson)
                {
                    var layer=frame.GetOrCreate<OzSmokeFog.Layer>().depth;
                    bool optical=layer.IsValid();
                    lens.SetFloat(FxGain,optical?1f:0f);
                    var pass=new RenderGraphUtils.BlitMaterialParameters(src,dst,lens,3);
                    using(var builder=graph.AddBlitPass(pass,passName:"OpenZ first-person near focus",returnBuilder:true,file:"RtsCamera.Foreground.cs"))
                    {
                        builder.UseTexture(res.cameraDepthTexture,AccessFlags.Read);
                        if(optical)builder.UseTexture(layer,AccessFlags.Read);
                    }
                    res.cameraColor=dst;
                    recorded++;
                    return;
                }
                // Bayer coverage lives on a four-pixel lattice. Resolve that lattice once
                // to a foreground-only colour and weight, then spread it off the sharp layer.
                var size=frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                var small=new TextureDesc(Mathf.Max(1,(size.width+3)/4),Mathf.Max(1,(size.height+3)/4))
                {
                    name="OpenZ front layer",
                    format=UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat,
                    dimension=desc.dimension,
                    slices=desc.slices,
                    filterMode=FilterMode.Bilinear,
                    wrapMode=TextureWrapMode.Clamp,
                    clearBuffer=false
                };
                var front=graph.CreateTexture(small);
                var gather=new RenderGraphUtils.BlitMaterialParameters(src,front,lens,0);
                using(var builder=graph.AddBlitPass(gather,passName:"OpenZ near coverage",returnBuilder:true,file:"RtsCamera.Foreground.cs"))
                    builder.UseTexture(res.cameraDepthTexture,AccessFlags.Read);
                small.name="OpenZ front bokeh";
                var veil=graph.CreateTexture(small);
                var soften=new RenderGraphUtils.BlitMaterialParameters(front,veil,lens,1);
                using(var builder=graph.AddBlitPass(soften,passName:"OpenZ near feather",returnBuilder:true,file:"RtsCamera.Foreground.cs"))
                {
                    builder.AllowGlobalStateModification(true);
                    builder.SetGlobalTextureAfterPass(veil,VeilId);
                }
                var compose=new RenderGraphUtils.BlitMaterialParameters(src,dst,lens,2);
                using(var builder=graph.AddBlitPass(compose,passName:"OpenZ tactical foreground",returnBuilder:true,file:"RtsCamera.Foreground.cs"))
                {
                    builder.UseTexture(res.cameraDepthTexture,AccessFlags.Read);
                    builder.UseTexture(veil,AccessFlags.Read);
                }
                res.cameraColor=dst;
                recorded++;
            }
        }
    }
}

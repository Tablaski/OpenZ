// OpenZ (GPL-3.0). The departing unit and the incoming sight have different
// focal planes. Draw each as one surface so we never see the inside of a helmet,
// the cab through a roof, or the far side of the hull through a fading track.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Experimental.Rendering;

namespace OpenZ
{
    public sealed partial class OzFpsFeel
    {
#if UNITY_EDITOR // Probe701
        public static string Probe701Rack(Camera eye,int w,int h,System.Action render)
            => CameraLens.Probe701Pair(eye,w,h,render);
#endif // Probe701
        CameraLens hull, sight, passing;
        UniversalAdditionalCameraData viewData;
        readonly List<Material> focusPaint = new List<Material>(12);
        readonly Dictionary<Shader,int> litSlots = new Dictionary<Shader,int>();
        static readonly ShaderTagId lightMode = new ShaderTagId("LightMode");
        static readonly ShaderTagId forward = new ShaderTagId("UniversalForward");
        static readonly ShaderTagId forwardOnly = new ShaderTagId("UniversalForwardOnly");
        static readonly ShaderTagId unlit = new ShaderTagId("SRPDefaultUnlit");

                                                                        
                                                                             
        bool LiveSight => (gliding || viewOn) && active && FadeOn && !deathShot &&
                          viewData && sight != null && sight.lens && viewData.scriptableRenderer != null;
        bool LiveRack => gliding && LiveSight && hull != null && hull.lens;

        void PrepareRack()
        {
            if (hull!=null || !cam || !cam.TryGetComponent(out viewData)) return;
            var sh=Resources.Load<Shader>("OpenZ/OwnerFocus");
            if (!sh || !sh.isSupported) return;
            hull=new CameraLens(sh,false);
            passing=new CameraLens(sh,false);
            sight=new CameraLens(sh,true);
        }

        void EndRack()
        {
            hull?.Release();
            sight?.Release();
            passing?.Release();
            hull=sight=passing=null;
            capLayers.Clear();ownLayers.Clear();snowFrame=-1;
            litSlots.Clear();
            focusPaint.Clear();
        }

        int ForwardSlot(Material m)
        {
            var sh=m.shader;
            if (!sh) return -1;
            if (litSlots.TryGetValue(sh,out var pass)) return pass;
            pass=-1;
            for (int i=0;i<m.passCount;i++)
            {
                var tag=sh.FindPassTagValue(i,lightMode);
                if (tag==forward || tag==forwardOnly) { pass=i; break; }
                if (pass<0 && (tag==unlit || string.IsNullOrEmpty(tag.name))) pass=i;
            }
            litSlots[sh]=pass;
            return pass;
        }

        struct LensPart
        {
            public Renderer renderer;
            public Material material;
            public int sub,slot;
            public Mesh direct;
            public Matrix4x4[] group;
            public int count;
            public Matrix4x4 pose;
            public MaterialPropertyBlock block;
        }

        struct Caster
        {
            public Renderer item;
            public ShadowCastingMode mode;
        }
        readonly List<Caster> casting=new List<Caster>(64);
        void ReleaseCasters()
        {
            for (int i=0;i<casting.Count;i++)
            {
                var c=casting[i];
                if (c.item && c.item.shadowCastingMode==ShadowCastingMode.ShadowsOnly)
                    c.item.shadowCastingMode=c.mode;
            }
            casting.Clear();
        }
        void LensList(CameraLens target,List<Renderer> part,float visible,bool casts=false)
        {
            for (int i=0;i<part.Count;i++)
            {
                Renderer r=part[i];
                if (!r || r.forceRenderingOff || !r.enabled || !r.gameObject.activeInHierarchy
                    || r.shadowCastingMode==ShadowCastingMode.ShadowsOnly) continue;
                if (visible>.0005f)
                {
                    int before=target.parts.Count;
                    Mesh rifle=null;
                    if(target==sight && r.TryGetComponent(out MeshFilter filter) && OzFpsView.IsCloseProp(filter.sharedMesh))
                        rifle=filter.sharedMesh;
                    r.GetSharedMaterials(focusPaint);
                    for (int j=0;j<focusPaint.Count;j++)
                    {
                        var m=focusPaint[j];
                        if (!m) continue;
                        int slot=ForwardSlot(m);
                        if(slot<0)continue;
                        var item=new LensPart{renderer=r,material=m,sub=j,slot=slot};
                        if(rifle && j<rifle.subMeshCount)
                        {
                            item.direct=rifle;
                            item.pose=r.localToWorldMatrix;
                            item.block=target.RifleBlock(j);
                            r.GetPropertyBlock(item.block,j);
                        }
                        target.parts.Add(item);
                    }
                    // No usable forward pass: leave this renderer to the game.
                    if (target.parts.Count==before) continue;
                }
                if (casts && visible>.0005f && r.shadowCastingMode!=ShadowCastingMode.Off)
                {
                    casting.Add(new Caster{item=r,mode=r.shadowCastingMode});
                    r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                    continue;
                }
                r.forceRenderingOff=true;
                heldNow.Add(r);
            }
        }

        // Graphics.RenderMesh draws are not children of the vehicle. During
        // a transition submit them to the same depth surface as their host.
        // Snow depth and accumulated amount stay independent of body opacity.
        int snowFrame=-1;
        readonly List<LensPart> capLayers=new List<LensPart>(12);
        readonly List<LensPart> ownLayers=new List<LensPart>(6);
        internal static float LayerCut(UnitView v,out bool own)
        {
            own=false;
            if(!inst || !v || !inst.active || !inst.fades.TryGetValue(v.transform,out var f))return -1f;
            if(f.throughGlass)return f.shown;
            if(f.own && inst.LiveRack && f.shown>.0005f){own=true;return f.shown;}
            return -1f;
        }
        internal static void LensSnow(bool own,Renderer host,Mesh mesh,Material mat,Matrix4x4 pose,
            MaterialPropertyBlock block,Matrix4x4[] group=null,int count=0)
        {
            if(inst.snowFrame!=Time.frameCount)
            {
                inst.snowFrame=Time.frameCount;
                inst.capLayers.Clear();
                inst.ownLayers.Clear();
            }
            var parts=own?inst.ownLayers:inst.capLayers;
            parts.Add(new LensPart{renderer=host,material=mat,direct=mesh,pose=pose,block=block,group=group,count=count});
        }

        void BeforeRack(OzFpsView fv)
        {
            hull.parts.Clear();
            sight.parts.Clear();
            var v=fv?fv.View:null;
            if (!v) return;
            // Draw all crossing bodies as one depth-tested layer. The nearest
            // fragment carries its own per-renderer opacity. Occluded panels
            // never accumulate alpha or punch a screen-door through the gun.
            passing.parts.Clear();
            foreach (var kv in fades)
            {
                var f=kv.Value;
                if (!f.throughGlass || f.own || !f.root) continue;
                LensList(passing,f.fade,1f-f.shown,true);
            }
            if(snowFrame==Time.frameCount && passing.parts.Count!=0)passing.parts.AddRange(capLayers);
            if(passing.parts.Count!=0) passing.Submit(viewData,1f);
            float body=LiveRack ? 1f-CutOf(v.transform) : 1f;
            if (body<.99995f)
            {
                foreach (var kv in fades)
                {
                    var f=kv.Value;
                    if (!f.own || !f.seen || !f.root) continue;
                    LensList(hull,f.fade,body,true);
                    LensList(hull,f.other,body);
                }
                if(snowFrame==Time.frameCount && hull.parts.Count!=0)hull.parts.AddRange(ownLayers);
                hull.Submit(viewData,body);
            }

            // Keep the gun that was actually in the player's hands on the
            // way out. Both curves follow camera progress even on a reversal.
            float gun=gliding ? SightAmount(CameraShare(g)) : 1f;
            if (fv.GunRenderers.Count!=0)
            {
                LensList(sight,fv.GunRenderers,gun);
                var o=fv.Unit;
                string type=o.Type=="apc" ? o.CrewWeaponType : o.Type;
                sight.energy=type=="laser" ? 1f : type=="electrobot" ? 2f : type=="gun" ? 3f : 0f;
                sight.shot=type=="gun" ? Mathf.Clamp01(1f-(Time.time-v.LastFireAt)/.146f) : 0f;
                sight.Submit(viewData,gun);
            }
        }

        static float SightAmount(float share) =>
            Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(GunRiseFrom,.996f,share));

        sealed class CameraLens : ScriptableRenderPass
        {
            static readonly int Area=Shader.PropertyToID("_OZOwnerArea");
            // Restrict the disk filter to the subject and a padded fringe.
            // At a near-plane crossing use the full screen for safety.
            Vector4 Window(Camera camera)
            {
                Bounds bounds=parts[0].renderer.bounds;
                for(int i=1;i<parts.Count;i++)
                    if(parts[i-1].renderer!=parts[i].renderer) bounds.Encapsulate(parts[i].renderer.bounds);
                var a=bounds.min;
                var b=bounds.max;
                Vector2 lo=Vector2.one,hi=Vector2.zero;
                for(int j=0;j<8;j++)
                {
                    var p=camera.WorldToViewportPoint(new Vector3((j&1)==0?a.x:b.x,(j&2)==0?a.y:b.y,(j&4)==0?a.z:b.z));
                    if (p.z<=camera.nearClipPlane) return new Vector4(0,0,1,1);
                    lo=Vector2.Min(lo,p);
                    hi=Vector2.Max(hi,p);
                }
                // Cover both render target origins without assuming a graphics device.
                float y=Mathf.Min(lo.y,1f-hi.y)-.025f;
                float pad=.025f/Mathf.Max(.1f,camera.aspect);
                return new Vector4(lo.x-pad,y,hi.x+pad,1f-y);
            }
            static readonly int OwnerZ=Shader.PropertyToID("_OZOwnerDepth");
            static readonly int Rack=Shader.PropertyToID("_OZRack");
            internal readonly Material lens;
            readonly bool hands;
            internal float energy,shot;
            static readonly int Shot=Shader.PropertyToID("_OZShotHeat");
            internal readonly List<LensPart> parts = new List<LensPart>(128);
            float amount;
            MaterialPropertyBlock[] rifleBlocks;
            internal MaterialPropertyBlock RifleBlock(int n)
            {
                rifleBlocks ??= new MaterialPropertyBlock[7];
                return rifleBlocks[n] ??= new MaterialPropertyBlock();
            }

            public CameraLens(Shader shader,bool gun)
            {
                lens=CoreUtils.CreateEngineMaterial(shader);
                hands=gun;
                requiresIntermediateTexture=true;
                // World haze, fog of war and the camera's foreground pass read world
                // depth. None of those buffers contains the separately drawn gun.
                // Keep its own depth rejection and focus, but draw it last.
                renderPassEvent=gun ? RenderPassEvent.BeforeRenderingPostProcessing+3 :
                    RenderPassEvent.BeforeRenderingPostProcessing-1;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }
            internal void Submit(UniversalAdditionalCameraData camera,float opacity)
            {
                if (parts.Count==0 || opacity<.0005f) return;
                amount=opacity;
                lens.SetVector(Area,Window(camera.GetComponent<Camera>()));
                camera.scriptableRenderer.EnqueuePass(this);
            }
            internal void Release() { parts.Clear(); if(lens) CoreUtils.Destroy(lens); }
            sealed class Surface { public List<LensPart> items; }
            sealed class Blend { public TextureHandle src; public Material lens; public int pass; public Rect clip; }

            // Rack already returns transparent black outside _OZOwnerArea. Trim exactly
            // that redundant coverage on the native D3D11 path. Keep the original shader
            // bounds check, full-size inputs and viewport, including the near-plane fallback.
            static Rect RackClip(UniversalCameraData data, in TextureDesc target, Vector4 area)
            {
                if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11 ||
                    target.sizeMode!=TextureSizeMode.Explicit || target.dimension!=TextureDimension.Tex2D ||
                    target.slices!=1 || target.useDynamicScale || target.useDynamicScaleExplicit ||
                    (target.format!=GraphicsFormat.B10G11R11_UFloatPack32 && target.format!=GraphicsFormat.R16G16B16A16_SFloat))
                    return default;

                int w=target.width, h=target.height;
                var cam=data.camera;
                if (!cam || cam.cameraType!=CameraType.Game || cam.stereoEnabled || cam.targetTexture ||
                    cam.allowDynamicResolution || cam.rect!=new Rect(0,0,1,1) || w!=cam.pixelWidth || h!=cam.pixelHeight ||
                    !(area.x<area.z && area.y<area.w && area.z>0f && area.w>0f && area.x<1f && area.y<1f))
                    return default;

#if UNITY_EDITOR // Probe701
                return Probe701Clip(w,h,area);
            }
            static Rect Probe701Clip(int w,int h,Vector4 area)
            {
#endif // Probe701
                // Blitter uses identity scale/bias. Include both Y origins and leave two
                // extra pixels at each edge for interpolation, coverage and rounding.
                int x0=Mathf.Max(0,Mathf.FloorToInt(Mathf.Clamp01(area.x)*w)-2);
                int x1=Mathf.Min(w,Mathf.CeilToInt(Mathf.Clamp01(area.z)*w)+2);
                float y=Mathf.Clamp01(Mathf.Min(area.y,1f-area.w));
                int inset=Mathf.Max(0,Mathf.FloorToInt(y*h)-2);
                if (x1<=x0 || h<=2*inset || (x0==0 && x1==w && inset==0)) return default;
                return new Rect(x0,inset,x1-x0,h-2*inset);
            }

            // Only a held laser needs a halo. The playfield is never an input
            // to the filter. Keeping the scattering buffers at 270 lines also
            // keeps the radius stable at both 1080p and 4K.
#if UNITY_EDITOR // Probe701
            public static string Probe701Pair(Camera cam,int w,int h,System.Action render)
            {
                var pass=new Probe701Lens();
                try {return pass.Compare(cam,w,h,render);}
                finally {pass.Free();}
            }

            sealed class Probe701Lens : ScriptableRenderPass
            {
                sealed class Data { public Blend test; public TextureHandle depth; }
                readonly RTHandle[] handles=new RTHandle[2];
                readonly RenderTexture[] plates=new RenderTexture[2];
                readonly Texture2D[] cpu=new Texture2D[2];
                readonly Vector4 area=new Vector4(.184f,.328f,.788f,.672f);
                Rect clip;
                int width,height,queued,recorded;
                Camera eye;
                Material lens;
                string frameFormat701;

                public void Free()
                {
                    for(int i=0;i<2;i++)
                    {
                        if(cpu[i])UnityEngine.Object.Destroy(cpu[i]);
                        handles[i]?.Release();
                        if(plates[i])RenderTexture.ReleaseTemporary(plates[i]);
                    }
                    if(lens)CoreUtils.Destroy(lens);
                }
                void Hook(ScriptableRenderContext _,Camera camera)
                {
                    if(camera!=eye)return;
                    if(++queued!=1)throw new System.InvalidOperationException("Duplicate camera");
                    eye.GetComponent<UniversalAdditionalCameraData>().scriptableRenderer.EnqueuePass(this);
                }
                static void Draw(Blend x,RasterGraphContext c)
                {
                        bool trim=x.clip.width>0f;
                        if (trim) c.cmd.EnableScissorRect(x.clip);
                        try { Blitter.BlitTexture(c.cmd,x.src,new Vector4(1,1,0,0),x.lens,0); }
                        finally { if (trim) c.cmd.DisableScissorRect(); }}

                public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
                {
                    var r=frame.Get<UniversalResourceData>();
                    var data=frame.Get<UniversalCameraData>();
                    var src=r.activeColorTexture;
                    var dep=r.cameraDepthTexture;
                    var desc=graph.GetTextureDesc(src);
                    if(++recorded!=1 || data.camera!=eye || !dep.IsValid() || r.isActiveTargetBackBuffer ||
                       desc.width!=width || desc.height!=height || desc.msaaSamples!=MSAASamples.MSAA4x ||
                       !eye.targetTexture || RackClip(data,desc,area).width!=0)
                        throw new System.InvalidOperationException("Unsupported Rack inputs or camera guard");
                    frameFormat701=$"{desc.width}x{desc.height} {desc.format} {desc.msaaSamples}";
                    for(int i=0;i<2;i++)
                    {
                        using var b=graph.AddRasterRenderPass<Data>("Probe701 Rack "+i,out var d,profilingSampler,file:"OzFpsFeel.Focus.cs");
                        d.test=new Blend{src=src,lens=lens,clip=i==1 ? clip : default};
                        d.depth=dep;
                        b.UseTexture(src,AccessFlags.Read);
                        b.UseTexture(dep,AccessFlags.Read);
                        b.SetRenderAttachment(graph.ImportTexture(handles[i]),0,AccessFlags.ReadWrite);
                        b.AllowPassCulling(false);
                        b.SetRenderFunc((Data x,RasterGraphContext c)=>
                        {
                            RTHandle z=x.depth;
                            if(!z.rt)throw new System.InvalidOperationException("No depth source");
                            x.test.lens.SetTexture(OwnerZ,z.rt);
                                Draw(x.test,c);
                        });
                    }
                }
                public string Compare(Camera cam,int w,int h,System.Action render)
                {
                    eye=cam; width=w; height=h;
                    var shader=Resources.Load<Shader>("OpenZ/OwnerFocus");
                    if(!shader || !shader.isSupported || SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11 ||
                       !cam.allowMSAA || !cam.allowHDR || cam.targetTexture || w!=1280 || h!=720 ||
                       QualitySettings.activeColorSpace!=ColorSpace.Linear)
                        throw new System.InvalidOperationException("Unsupported Rack pairing");
                    clip=Probe701Clip(w,h,area);
                    var native=Probe701Clip(3840,2160,area);
                    if(clip!=new Rect(233,234,778,252) || native!=new Rect(704,706,2324,748) ||
                       Probe701Clip(w,h,new Vector4(0,0,1,1)).width!=0)
                        throw new System.InvalidOperationException($"Unexpected clip {clip} native {native}");
                    requiresIntermediateTexture=true;
                    renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing+3;
                    ConfigureInput(ScriptableRenderPassInput.Depth);
                    lens=CoreUtils.CreateEngineMaterial(shader);
                    lens.SetVector(Area,area);
                    lens.SetVector(Rack,new Vector4(1,5,1,3));
                    lens.SetFloat(Shot,.25f);
                    if(!string.Equals(lens.GetPassName(0),"Rack",System.StringComparison.OrdinalIgnoreCase))throw new System.InvalidOperationException("Bad Rack pass");
                    UnityEditor.ShaderUtil.CompilePass(lens,0,true);
                    if(!UnityEditor.ShaderUtil.IsPassCompiled(lens,0) || UnityEditor.ShaderUtil.ShaderHasError(shader))
                        throw new System.InvalidOperationException("Rack not compiled");
                    var desc=new RenderTextureDescriptor(w,h,GraphicsFormat.R16G16B16A16_SFloat,GraphicsFormat.None)
                        {msaaSamples=4,bindMS=true};
                    for(int i=0;i<2;i++)
                    {
                        plates[i]=RenderTexture.GetTemporary(desc);
                        if(plates[i].antiAliasing!=4 || plates[i].graphicsFormat!=desc.graphicsFormat)
                            throw new System.InvalidOperationException("MSAA4 HDR target unavailable");
                        handles[i]=RTHandles.Alloc(plates[i],false);
                    }
                    if(plates[0]==plates[1] || !plates[0].bindTextureMS || !plates[1].bindTextureMS)
                        throw new System.InvalidOperationException("Invalid MSAA plates");

                    // RenderGraph reads the old destination during blending, just as
                    // in the actual player. Verify both imports before drawing into
                    // either. The preflight uses exactly the final resolve path.
                    var old=RenderTexture.active;
                    bool gamma=GL.sRGBWrite;
                    desc.msaaSamples=1; desc.bindMS=false;
                    var resolved=RenderTexture.GetTemporary(desc);
                    try
                    {
                        if(resolved.graphicsFormat!=desc.graphicsFormat || resolved.antiAliasing!=1)
                            throw new System.InvalidOperationException("Invalid resolve target");
                        for(int i=0;i<2;i++)
                        {
                            cpu[i]=new Texture2D(w,h,TextureFormat.RGBAHalf,false,true);
                            RenderTexture.active=plates[i];
                            GL.sRGBWrite=false;
                            GL.Clear(false,true,i==0?new Color(.03125f,.0625f,.125f,.5f):new Color(.125f,.0625f,.03125f,.5f));
                            RenderTexture.active=old;
                            GL.sRGBWrite=gamma;
                        }
                        ReadPair(resolved);
                        for(int i=0;i<2;i++)
                    {
                        var raw=cpu[i].GetRawTextureData<ushort>();
                        if(raw.Length!=4*width*height)throw new System.InvalidOperationException("Bad seed surface");
                        for(int j=0;j<raw.Length;j+=4)
                            if(raw[j]!=(i==0?0x2800:0x3000) || raw[j+1]!=0x2c00 ||
                               raw[j+2]!=(i==0?0x3000:0x2800) || raw[j+3]!=0x3800)
                                throw new System.InvalidOperationException("Incorrect alternating seed "+i+" at "+j);
                    }
                    RenderTexture.active=plates[1];GL.sRGBWrite=false;
                    GL.Clear(false,true,new Color(.03125f,.0625f,.125f,.5f));
                    RenderTexture.active=old;GL.sRGBWrite=gamma;
                    ReadPair(resolved);
                    string initial=Validate(true);
                        if(RenderTexture.active!=old || GL.sRGBWrite!=gamma)
                            throw new System.InvalidOperationException("Seed state not restored");
                        RenderPipelineManager.beginCameraRendering+=Hook;
                        try { render(); }
                        finally { RenderPipelineManager.beginCameraRendering-=Hook; }
                        if(queued!=1 || recorded!=1 || frameFormat701==null)
                            throw new System.InvalidOperationException("No live pair");
                        if(RenderTexture.active!=old)throw new System.InvalidOperationException("Camera RT not restored");
                        if(!UnityEditor.ShaderUtil.IsPassCompiled(lens,0) || UnityEditor.ShaderUtil.ShaderHasError(shader))
                            throw new System.InvalidOperationException("Rack variant missing after draw");
                        ReadPair(resolved);
                        string live=Validate(false);
                        return $"input={frameFormat701} target=RGBAHalf4x seeded={initial} compiled=true {live} clip={clip} math3840={native} cameraFallback=true";
                    }
                    finally
                    {
                        RenderTexture.active=old;
                        GL.sRGBWrite=gamma;
                        RenderTexture.ReleaseTemporary(resolved);
                    }
                }
                void ReadPair(RenderTexture resolved)
                {
                    var old=RenderTexture.active;
                    bool gamma=GL.sRGBWrite;
                    try
                    {
                        for(int i=0;i<2;i++)
                        {
                            RenderTexture.active=old;
                            plates[i].ResolveAntiAliasedSurface(resolved);
                            // Binding the new resolve as an active RT can discard its first contents.
                        var request=UnityEngine.Rendering.AsyncGPUReadback.Request(resolved,0);
                        request.WaitForCompletion();
                        if(!request.done || request.hasError)throw new System.InvalidOperationException("Rack readback failed");
                        cpu[i].LoadRawTextureData(request.GetData<ushort>());
                        }
                    }
                    finally {RenderTexture.active=old; GL.sRGBWrite=gamma;}
                }
                string Validate(bool seed)
                {
                    var a=cpu[0].GetRawTextureData<ushort>();
                    var b=cpu[1].GetRawTextureData<ushort>();
                    if(a.Length!=4*width*height || a.Length!=b.Length)throw new System.InvalidOperationException("Pair dimensions");
                    int changed=0,trial=0,beyond=0,trimBeyond=0,diff=0,alpha=0,nan=0,first=-1;
                    for(int i=0;i<a.Length;i+=4)
                    {
                        bool left=a[i]!=0x2800 || a[i+1]!=0x2c00 || a[i+2]!=0x3000 || a[i+3]!=0x3800;
                        bool right=b[i]!=0x2800 || b[i+1]!=0x2c00 || b[i+2]!=0x3000 || b[i+3]!=0x3800;
                        if(!left && !right)continue;
                        int x=i/4%width,y=i/4/width;
                        bool outside=x<clip.xMin || x>=clip.xMax || y<clip.yMin || y>=clip.yMax;
                        if(left) {changed++; if(outside)beyond++;}
                        if(right) {trial++; if(outside)trimBeyond++;}
                        if(a[i+3]!=0x3800 || b[i+3]!=0x3800)alpha++;
                        for(int j=i;j<i+4;j++)
                        {
                            if(a[j]!=b[j])diff++;
                            if((a[j]&0x7c00)==0x7c00 || (b[j]&0x7c00)==0x7c00)nan++;
                        }
                        if(first<0 && (seed || outside || diff!=0 || alpha!=0 || nan!=0))first=i;
                    }
                    string counts=$"changed={changed}/{trial} outside={beyond}/{trimBeyond} diff={diff} alpha={alpha} nonfinite={nan}";
                    if(first>=0 || (!seed && changed<width*height/100))
                    {
                        int k=first>=0?first:4*((height/2)*width+width/2);
                        string at=$"{k/4%width},{k/4/width} full={a[k]:X4},{a[k+1]:X4},{a[k+2]:X4},{a[k+3]:X4} trimmed={b[k]:X4},{b[k+1]:X4},{b[k+2]:X4},{b[k+3]:X4}";
                        throw new System.InvalidOperationException($"Rack seed={seed} input={frameFormat701} {counts} at={at}");
                    }
                    return seed?a.Length.ToString():$"resolvedEqual={a.Length} {counts}";
                }
            }
#endif // Probe701
            void Spread(RenderGraph graph, TextureHandle src, TextureHandle dst, int pass,
                        TextureHandle depth=default, TextureHandle subject=default)
            {
                using var b=graph.AddRasterRenderPass<Blend>(
                    pass==1 ? "OpenZ laser lights" : pass==2 ? "OpenZ laser horizontal" :
                    pass==3 ? "OpenZ laser vertical" : "OpenZ laser halo", out var d, profilingSampler,
                    file:"OzFpsFeel.Focus.cs");
                d.src=src;
                d.lens=lens;
                d.pass=pass;
                b.UseTexture(src,AccessFlags.Read);
                if (pass==1)
                {
                    b.UseTexture(depth,AccessFlags.Read);
                    b.UseTexture(subject,AccessFlags.Read);
                }
                b.SetRenderAttachment(dst,0,pass==4 ? AccessFlags.ReadWrite : AccessFlags.Write);
                b.SetRenderFunc((Blend x,RasterGraphContext ctx)=>
                    Blitter.BlitTexture(ctx.cmd,x.src,new Vector4(1,1,0,0),x.lens,x.pass));
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var res=frame.Get<UniversalResourceData>();
                if (!lens || parts.Count==0 || !res.cameraDepthTexture.IsValid()) return;
                var dst=res.activeColorTexture;
                var desc=graph.GetTextureDesc(dst);
                var clip=RackClip(frame.Get<UniversalCameraData>(),desc,lens.GetVector(Area));
                desc.name="OpenZ near subject";
                desc.format=GraphicsFormat.R16G16B16A16_SFloat;
                desc.clearBuffer=true;
                desc.clearColor=Color.clear;
                desc.filterMode=FilterMode.Bilinear;
                desc.msaaSamples=MSAASamples.None;
                desc.bindTextureMS=false;
                var color=graph.CreateTexture(desc);
                desc.name="OpenZ near subject depth";
                desc.format=SystemInfo.GetGraphicsFormat(DefaultFormat.DepthStencil);
                desc.filterMode=FilterMode.Point;
                var z=graph.CreateTexture(desc);
                using (var b=graph.AddRasterRenderPass<Surface>("OpenZ near subject",out var d,profilingSampler,file:"OzFpsFeel.Focus.cs"))
                {
                    d.items=parts;
                    b.UseAllGlobalTextures(true);
                    b.SetRenderAttachment(color,0,AccessFlags.Write);
                    b.SetRenderAttachmentDepth(z,AccessFlags.Write);
                    b.AllowGlobalStateModification(true);
                    b.SetGlobalTextureAfterPass(z,OwnerZ);
                    b.SetRenderFunc((Surface x,RasterGraphContext c)=>
                    {
                        for (int i=0;i<x.items.Count;i++)
                        {
                            var p=x.items[i];
                            if(!p.material)continue;
                            if(p.group!=null) c.cmd.DrawMeshInstanced(p.direct,p.sub,p.material,p.slot,p.group,p.count,p.block);
                            else if(p.direct) c.cmd.DrawMesh(p.direct,p.pose,p.material,p.sub,p.slot,p.block);
                            else if(p.renderer) c.cmd.DrawRenderer(p.renderer,p.material,p.sub,p.slot);
                        }
                    });
                }
                float soft=1f-amount;
                // A short focus falloff on the near weapon at full sight. Only the
                // isolated gun is filtered, never the reticle or the target.
                float radius=Mathf.Lerp(hands?5.0f:0f,hands?10f:17f,soft*(1.55f-.55f*soft));
                lens.SetVector(Rack,new Vector4(amount,radius,hands?1f:0f,energy));
                if (energy==3f) lens.SetFloat(Shot,shot*shot);
                using (var b=graph.AddRasterRenderPass<Blend>("OpenZ focus pull",out var d,profilingSampler,file:"OzFpsFeel.Focus.cs"))
                {
                    d.src=color;
                    d.clip=clip;
                    d.lens=lens;
                    b.UseTexture(color,AccessFlags.Read);
                    b.UseTexture(z,AccessFlags.Read);
                    b.UseTexture(res.cameraDepthTexture,AccessFlags.Read);
                    b.SetRenderAttachment(dst,0,AccessFlags.ReadWrite);
                    b.SetRenderFunc((Blend x,RasterGraphContext c)=>
                    {
                        bool trim=x.clip.width>0f;
                        if (trim) c.cmd.EnableScissorRect(x.clip);
                        try { Blitter.BlitTexture(c.cmd,x.src,new Vector4(1,1,0,0),x.lens,0); }
                        finally { if (trim) c.cmd.DisableScissorRect(); }
                    });
                }
                if (hands && energy==1f && amount>.005f && lens.passCount>=5)
                {
                    var screen=frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                    int rows=Mathf.Min(screen.height,270);
                    var t=new TextureDesc(Mathf.Max(1,Mathf.RoundToInt((float)screen.width*rows/screen.height)),rows)
                    {
                        name="OpenZ laser mask",
                        format=GraphicsFormat.R8_UNorm,
                        filterMode=FilterMode.Bilinear,
                        wrapMode=TextureWrapMode.Clamp,
                        msaaSamples=MSAASamples.None
                    };
                    TextureHandle cells=graph.CreateTexture(t);
                    t.name="OpenZ laser soft X";
                    TextureHandle xBlur=graph.CreateTexture(t);
                    t.name="OpenZ laser soft Y";
                    TextureHandle halo=graph.CreateTexture(t);
                    Spread(graph,color,cells,1,res.cameraDepthTexture,z);
                    Spread(graph,cells,xBlur,2);
                    Spread(graph,xBlur,halo,3);
                    Spread(graph,halo,dst,4);
                }
            }
        }
    }
}

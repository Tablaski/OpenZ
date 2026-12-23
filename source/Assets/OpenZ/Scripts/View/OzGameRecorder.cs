// OpenZ. Desktop game capture. The game framebuffer, its cursor and its
// listener's final interleaved samples ever cross the recorder boundary.
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
using System;
using System.IO;
using System.Threading;
using System.Collections;
using System.Runtime.InteropServices;

using UnityEngine;
using Unity.Collections;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TimeBase=System.Diagnostics.Stopwatch;

namespace OpenZ
{
    [DefaultExecutionOrder(31880)]
    public sealed partial class OzGameRecorder : MonoBehaviour
    {
        const string Native="OpenZCapture";
        const int W=3840,H=2160,Hz=60,Samples=48000, Stereo=2,Packet=Samples*Stereo/Hz;
        const int RingFrames=Samples*24, GpuLimit=5, ReserveLimit=32;
        // Only completed NV12 pictures can extend the ring. At normal load use
        // five readbacks. Allocate extra storage only on actual backpressure.
        int slots=GpuLimit, slotLimit=ReserveLimit, maxGap;
        bool refused;
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int OzState();
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int OzError();
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int OzQueued();
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern void OzStop();
        [DllImport(Native,CallingConvention=CallingConvention.Cdecl)] static extern int OzSound([In] float[] block,int values);
        static OzGameRecorder self;
        static volatile Track activeAudio;
        public static bool Recording=>self && self.running;
        internal static bool Clean=>OzState()==0 && OzError()==0 && self && self.count==0 &&
            self.failures==0 && self.sent>0 && self.reasonForStop!="incomplete";
        public static bool Available=>self && self.capable && !self.draining && !self.checking && self.encoder!=null;
        public static bool Toggle()
        {
            if(Recording){Stop();return true;}
            return self && self.Request();
        }
        public static void Stop()
        {
            if(!self)return;
            self.requested=false;
            if(!Recording)return;
            if(!self.announced){self.stopAfterFirst=true;return;}
            self.CloseSession("stop");
        }
        public static void PushAudio(float[] data,int channels)
        {
                                                                                     
            var sink=activeAudio;
            if(sink!=null && channels==Stereo && data!=null) sink.Append(data);
        }


                                                                                         
                                                                                          
                                                                                       
        sealed class MovieClock
        {
            public readonly long origin, limit, fadeIn;
            public MovieClock(long start, long stop = long.MaxValue, long join = -1)
            { origin = start; limit = stop; fadeIn = join; }
            public long Elapsed(long now) => Math.Max(0L, Math.Min(now,limit)-origin);
            public MovieClock Hold(long end) => new MovieClock(origin, Math.Max(origin,end),fadeIn);
            public MovieClock Resume(long now) => now<=limit
                ? new MovieClock(origin,long.MaxValue,fadeIn)
                : new MovieClock(origin+(now-limit),long.MaxValue,Elapsed(limit)*Samples/TimeBase.Frequency);
        }

        // A load belongs to the outgoing scene. The sceneLoaded callback precedes
        // Start, shaders and the long first render. Resume at that render's END.
        const int LoadingFrames=Hz*5/2;
        long loadUntil;
        int loadingScene;
        bool holdLogged;
        public static void LevelLoading()
        {
            if(!self)return;
            // A loading cut can start during a slow write. Settle the one
            // existing hold before arming another cut on the same timeline.
            if(self.queueHold)self.ResumeQueue(TimeBase.GetTimestamp());
            self.loadingScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            self.loadUntil=TimeBase.GetTimestamp()+TimeBase.Frequency*LoadingFrames/Hz;
            self.holdLogged=false;
            if(self.running && self.audioTrack!=null)
                self.audioTrack.clock=self.audioTrack.clock.Hold(self.loadUntil);
        }
        void SyncLoad(long now)
        {
            if(loadUntil==0)return;
            var current=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(current.handle==loadingScene || !current.isLoaded)
            {
                if(now>=loadUntil && !holdLogged)
                {
                    holdLogged=true;
                    Debug.Log($"[OZRec] loading paused at {Seconds:F3}s, writer stays open");
                }
                return;
            }
            var clock=audioTrack.clock;
            audioTrack.clock=clock.Resume(now);
            double removed=Math.Max(0L,now-clock.limit)/(double)TimeBase.Frequency;
            loadUntil=0;
            if(removed>0) pcmAt=sent;
            Debug.Log($"[OZRec] first rendered level frame {current.name} at {Seconds:F3}s, loading skipped={removed:F3}s");
        }

        sealed class Track
        {
            readonly float[] pcm=new float[RingFrames*Stereo];
            readonly float[] block=new float[Packet];
            public volatile MovieClock clock;
            long writeHead,head;
            public long padded,skipped;
            public Track(MovieClock start){clock=start;}
            public void Append(float[] data)
            {
                int n=data.Length;
                if(n<2 || n>=pcm.Length)return;
                var map=clock;
                long stamp=TimeBase.GetTimestamp();
                if(stamp>=map.limit)return;
                long end=map.Elapsed(stamp)*Samples/TimeBase.Frequency;
                long cut=map.limit==long.MaxValue ? long.MaxValue : map.Elapsed(map.limit)*Samples/TimeBase.Frequency;
                if(writeHead>=cut)return;
                long start=writeHead;
                // Resume on the real clock if a scene detached the listener.
                long gap=end-(start+n/Stereo);
                if(gap>Samples/12)
                {
                    int fill=(int)Math.Min(RingFrames,gap);
                    int idx=(int)(start%RingFrames)*Stereo;
                    int first=Math.Min(fill*Stereo,pcm.Length-idx);
                    Array.Clear(pcm,idx,first);
                    Array.Clear(pcm,0,fill*Stereo-first);
                    start+=gap;
                }
                else if(gap<-Samples/8)return;
                if(cut!=long.MaxValue)n=(int)Math.Min(n,Math.Max(0,cut-start)*Stereo);
                if(n==0)return;
                int at=(int)(start%RingFrames)*Stereo;
                int len=Math.Min(n,pcm.Length-at);
                Array.Copy(data,0,pcm,at,len);
                if(len<n)Array.Copy(data,len,pcm,0,n-len);
                // 5 ms fades at the splice only, never modify the live game mix.
                const int ramp=Samples/200;
                long after=start+n/Stereo;
                if((map.fadeIn>=0 && start<map.fadeIn+ramp && after>map.fadeIn) || after>cut-ramp)
                {
                    for(int i=0;i<n;i+=Stereo)
                    {
                        long t=start+i/Stereo;
                        float gain=t>=map.fadeIn && map.fadeIn>=0 ? Math.Min(1f,(t-map.fadeIn)/(float)ramp) : 1f;
                        if(t>cut-ramp)gain*=(cut-t)/(float)ramp;
                        int k=(at+i)%pcm.Length;
                        pcm[k]*=gain; pcm[k+1]*=gain;
                    }
                }
                Volatile.Write(ref writeHead,after);
            }
            public bool Through(long frames) => head >= frames*(Packet/Stereo);
            public bool Flush(long frames,bool end=false)
            {
                long target=frames*Packet/Stereo;
                if(!end)
                {
                    // A named pipe reader can wait for a full 32 KiB. Don't hold
                    // back sound just because its partner video queue filled first.
                    long complete=Volatile.Read(ref writeHead)/(Packet/Stereo)*(Packet/Stereo);
                    // A scene reload or disconnected output can suspend the mixer.
                    // Keep the movie clock alive with silence until the listener returns.
                    long safe=Math.Max(0,target-Samples/3);
                    target=Math.Min(Math.Min(target,Math.Max(complete,safe)),head+Packet*32/Stereo);
                }
                // Native queues are bounded. Resume on the next player update even
                // for a stop. A blocked audio pipe must never freeze the scene.
                target=Math.Min(target,head+Packet*32/Stereo);
                while(head<target)
                {
                    long available=Volatile.Read(ref writeHead)-head;
                    int n=(int)Math.Max(0,Math.Min(Packet,available*Stereo));
                    if(available>RingFrames) { n=0;skipped+=Packet/Stereo; }
                    int pos=(int)(head%RingFrames)*Stereo;
                    int part=Math.Min(n,pcm.Length-pos);
                    if(part>0)Array.Copy(pcm,pos,block,0,part);
                    if(n>part)Array.Copy(pcm,0,block,part,n-part);
                    if(n<Packet){Array.Clear(block,n,Packet-n);padded+=(Packet-n)/Stereo;}
                    int pushed=OzSound(block,Packet);
                    if(pushed==0)return true;
                    if(pushed!=1)return false;
                    head+=Packet/Stereo;
                }
                return true;
            }
        }

        ComputeShader converter;
        ComputeBuffer packed;
        RenderTexture frame;
        Track audioTrack;
        bool capable,running,draining,announced,oldBg;
        int kernel,generation,count,queuePeak,pressure,failures,readErrors;
        long lastPcm,pcmAt;
        long sent,issued,repeats,lastRead,diskCheck;
        // The helper has 60 image slots and three seconds of PCM. Track
        // their consumption separately: a slot can cover many CFR ticks and
        // its corresponding PCM can wait in the larger managed audio ring.
        const int MaxQueuedTicks = 10*Hz;
        bool closing,queueHold,slowing;
        int peakLag,thinned;
        double closeTime,skippedWall;
        long closeDeadline,nextWarning;
        string closingReason;
        readonly long[] ticksAtSubmission = new long[64];
        long Consumed(int queued)
        {
            long consumed=lastRead-queued;
            return consumed<=0 ? 0 : ticksAtSubmission[(int)(consumed&63)];
        }
        // Spread the SAME fixed-size buffer across a longer burst. The file
        // keeps its real clock, 60 Hz cadence and matching stereo soundtrack.
        // Leave capacity for GPU completions and the stop boundary.
        static int CaptureStride(int depth)
        {
            if(depth<22)return 1;
            if(depth<34)return 2;
            if(depth<42)return 4;
            if(depth<48)return 8;
            if(depth<53)return 14;
            if(depth<57)return 24;
            return 36;
        }
        void ResumeQueue(long now)
        {
            queueHold=false;
            if(audioTrack==null)return;
            var map=audioTrack.clock;
            double gap=Math.Max(0,now-map.limit)/(double)TimeBase.Frequency;
            audioTrack.clock=map.Resume(now);
            skippedWall+=gap;
            pcmAt=sent;
            Debug.Log($"[OZRec] writer resumed gap={gap:F3}s queued={OzQueued()} sent={sent}");
        }
        void PaceWriter(long now,int queued)
        {
            if(loadUntil!=0 || audioTrack==null)return;
            long front=Consumed(queued);
            long ticks=(long)(audioTrack.clock.Elapsed(now)*(double)Hz/TimeBase.Frequency+.5);
            int lag=(int)Math.Min(int.MaxValue,Math.Max(0L,ticks-front));
            peakLag=Math.Max(peakLag,lag);
            if(queueHold)
            {
                if(lag<MaxQueuedTicks-Hz && queued<54 && count<GpuLimit)ResumeQueue(now);
                return;
            }
            // No wait, retry counter or stop based on game FPS. As a last
            // resort, if the full ten-second buffer is saturated, suspend
            // BOTH clocks together. The writer continues draining. This
            // protects PCM and recovers in the same file when it catches up.
            if(issued>0 && lag>=MaxQueuedTicks && (queued!=0 || count!=0 || ticks-issued>=MaxQueuedTicks))
            {
                audioTrack.clock=audioTrack.clock.Hold(now);
                queueHold=true;
                Debug.LogWarning($"[OZRec] writer catch-up queued={queued} lag={lag/(double)Hz:F3}s sent={sent} pending={count}");
            }
            bool congested=queued+count>=34 || lag>Hz;
            if(congested && !slowing && now>=nextWarning)
            {
                Debug.Log($"[OZRec] writer pressure queued={queued} lag={lag/(double)Hz:F3}s queuedGpu={count} sent={sent} busy={pressure}");
                nextWarning=now+TimeBase.Frequency*10;
            }
            slowing=congested;
        }
        int TickRoom()
        {
            long frontier=Consumed(OzQueued());
            return (int)Math.Max(0,MaxQueuedTicks-(sent-frontier));
        }
        string path;
                                                                                 
                                                                                       
                                                                                    
        sealed class Pending : IDisposable
        {
            public NativeArray<byte> bytes;
            public long until;
            public bool checkDisplay;
            AsyncGPUReadbackRequest req;
            readonly Action<AsyncGPUReadbackRequest> onReady;
            bool pending;
            int state;
            public Pending()
            {
                onReady=Complete;
                bytes=new NativeArray<byte>(W*H*3/2,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            }
            public void Issue(ComputeBuffer src,long target,bool check)
            {
                until=target;
                checkDisplay=check;
                Volatile.Write(ref state,0);
                req=AsyncGPUReadback.RequestIntoNativeArray(ref bytes,src,onReady);
                pending=true;
            }
            void Complete(AsyncGPUReadbackRequest done)
            {
                Volatile.Write(ref state,done.hasError?-1:1);
            }
            public int Status(bool finish)
            {
                int status=Volatile.Read(ref state);
                if(finish && status==0 && pending)
                {
                    req.WaitForCompletion();
                    status=Volatile.Read(ref state);
                    if(status==0)status=req.hasError?-1:1;
                }
                if(status!=0)pending=false;
                return status;
            }
            public void Dispose()
            {
                if(pending)Status(true);
                if(bytes.IsCreated)bytes.Dispose();
            }
        }
        readonly Pending[] requests=new Pending[ReserveLimit];
        bool stopAfterFirst;
        int next;
        double Seconds=>audioTrack==null ? 0d : audioTrack.clock.Elapsed(TimeBase.GetTimestamp())/(double)TimeBase.Frequency;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if(self)return;
            var go=new GameObject("OpenZ game recording");
            DontDestroyOnLoad(go);
            self=go.AddComponent<OzGameRecorder>();
        }
        void Awake()
        {
            if(Application.isBatchMode || !SystemInfo.supportsComputeShaders || !SystemInfo.supportsAsyncGPUReadback)return;
            try
            {
                converter=Resources.Load<ComputeShader>("OpenZ/Record420");
                if(!converter)return;
                kernel=converter.FindKernel("Convert420");
                capable=OzState()==0;
            }
            catch(Exception e) {Debug.LogWarning("[OZRec] Recorder unavailable "+e.GetType().Name);return;}
            if(capable)Prepare();
        }
        // A minimized player may stop presenting entirely. Never use a desktop
        // or window capture API. If the swap chain isn't drawn, ask the game camera
        // for its own picture and include the same root canvases in the render.
        int lastDisplay=-1, manualCount, readBlack;
        bool fallback;
        Camera[] views=new Camera[16];
        RenderTexture internalFrame,backgroundWorld;
        Camera backgroundHud;
        Canvas backing;
        UnityEngine.UI.RawImage backgroundImage;
        void MakeHud()
        {
            if(backgroundHud)return;
            var go=new GameObject("Recorder HUD pass");
            go.transform.SetParent(transform,false);
            var view=go.AddComponent<Camera>(); backgroundHud=view;
            view.enabled=false;view.orthographic=true;view.orthographicSize=1;
            view.allowHDR=false;view.allowMSAA=false;view.useOcclusionCulling=false;
            view.nearClipPlane=.1f;view.farClipPlane=2;
            view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=Color.black;
            view.cullingMask=1<<5;
            view.transform.position=new Vector3(0,2000,0);
            var cameraOptions=go.AddComponent<UniversalAdditionalCameraData>();
            cameraOptions.renderShadows=false;cameraOptions.renderPostProcessing=false;
            cameraOptions.requiresDepthTexture=false;cameraOptions.requiresColorTexture=false;
            var surface=new GameObject("Recorder world underlay",typeof(RectTransform),typeof(Canvas));
            surface.layer=5;surface.transform.SetParent(go.transform,false);
            backing=surface.GetComponent<Canvas>(); backing.renderMode=RenderMode.ScreenSpaceCamera;
            backing.worldCamera=view;backing.planeDistance=1.5f;backing.sortingOrder=short.MinValue;
            var image=new GameObject("Game world",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));
            image.layer=5;image.transform.SetParent(surface.transform,false);
            backgroundImage=image.GetComponent<UnityEngine.UI.RawImage>();
            backgroundImage.raycastTarget=false;
            var rect=backgroundImage.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            backing.enabled=false;
        }
        struct CanvasInfo
        {
            public Canvas layer;
            public Camera cam;
            public float distance;
            public int order;
        }
        CanvasInfo[] canvases=new CanvasInfo[16];
        Canvas[] layers;
        int parked;
        void RestoreCanvases()
        {
            for(int i=0;i<parked;++i)
            {
                var entry=canvases[i];var c=entry.layer;canvases[i]=default;
                if(!c || (c.worldCamera && c.worldCamera!=backgroundHud))continue;
                c.worldCamera=entry.cam;c.planeDistance=entry.distance;
                c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=entry.order;
            }
            parked=0;
            if(backing)backing.enabled=false;
            if(backgroundHud){backgroundHud.targetTexture=null;backgroundHud.cullingMask=1<<5;}
        }
        void BeforeDisplay(ScriptableRenderContext ctx,Camera view)
        {
            if(parked>0 && view && view.cameraType==CameraType.Game && !view.targetTexture && view.targetDisplay==0)
                RestoreCanvases();
        }
        readonly System.Collections.Generic.List<ScriptableRendererFeature> hudFx=new System.Collections.Generic.List<ScriptableRendererFeature>();
        ScriptableRendererData[] rendererList;
        UniversalRenderPipelineAsset hudPipeline;
        static readonly int AtmosphereEnabled=Shader.PropertyToID("_AtmoEnabled");
        void RenderOverlay(Camera overlay)
        {
            // The game camera already applied atmosphere and AO. Reapplying them to
            // the 4K HUD would tint the UI and waste a full-resolution depth pass.
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(hudPipeline!=pipeline)
            {
                hudPipeline=pipeline;
                var field=typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                rendererList=pipeline && field!=null ? field.GetValue(pipeline) as ScriptableRendererData[] : null;
            }
            float haze=Shader.GetGlobalFloat(AtmosphereEnabled);
            try
            {
                Shader.SetGlobalFloat(AtmosphereEnabled,0);
                if(rendererList!=null)foreach(var data in rendererList)
                {
                    if(!data)continue;
                    foreach(var f in data.rendererFeatures)
                        if(f && f.isActive){hudFx.Add(f);f.SetActive(false);}
                }
                overlay.Render();
            }
            finally
            {
                Shader.SetGlobalFloat(AtmosphereEnabled,haze);
                foreach(var f in hudFx)if(f)f.SetActive(true);
                hudFx.Clear();
            }
        }
        int scanned=-1000;
        // A minimized player skips the render loop, including the cameras feeding
        // live portraits and briefings. Keep their depth order and never draw a
        // camera a second time if URP already rendered it in the current frame.
        readonly System.Collections.Generic.List<Camera> feeds=new System.Collections.Generic.List<Camera>(8);
        readonly System.Collections.Generic.HashSet<Camera> drawn=new System.Collections.Generic.HashSet<Camera>();
        int drawnAt=-1;
        static int CompareDepth(Camera a,Camera b)=>a.depth.CompareTo(b.depth);
        void Observe(ScriptableRenderContext ctx, Camera camera)
        {
            if(!camera || camera.cameraType!=CameraType.Game)return;
            if(!camera.targetTexture)
            {
                if(camera.targetDisplay==0)lastDisplay=Time.frameCount;
                return;
            }
            if(drawnAt!=Time.frameCount){drawnAt=Time.frameCount;drawn.Clear();}
            drawn.Add(camera);
        }
        void ChangedScene(UnityEngine.SceneManagement.Scene scene,UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            RestoreCanvases();
            scanned=-1000; fallback=false;readBlack=0;
        }
        bool RecordScreen(bool windowSized)
        {
            // The common case is a single GPU copy after all overlay UI has been drawn.
            if(Application.isFocused){fallback=false;readBlack=0;}
            if(windowSized && lastDisplay==Time.frameCount && !fallback)
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(frame);
                converter.SetVector("_Fit",fit);
                converter.SetTexture(kernel,"_Frame",frame);
                return true;
            }
            int width=frame.width,height=frame.height;
            if(!internalFrame || internalFrame.width!=width || internalFrame.height!=height)
            {
                if(internalFrame)Destroy(internalFrame);
                // This copy never goes to the display. Avoid a 4x multisample resolve
                // on the separate 4K game and UI target while Windows is minimized.
                internalFrame=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                {antiAliasing=1,name="OpenZ background eye"};
                if(!internalFrame.Create())throw new InvalidOperationException("Background render");
            }
            if(Camera.allCamerasCount>views.Length)Array.Resize(ref views,Camera.allCamerasCount+4);
            var n=Camera.GetAllCameras(views);
            Camera eye=null;
            feeds.Clear();
            for(int i=0;i<n;++i)
            {
                var c=views[i];
                if(!c || c==backgroundHud || !c.isActiveAndEnabled || c.cameraType!=CameraType.Game)continue;
                if(c.TryGetComponent<UniversalAdditionalCameraData>(out var options) &&
                    options.renderType==CameraRenderType.Overlay)continue;
                if(c.targetTexture)
                {
                    if(drawnAt!=Time.frameCount || !drawn.Contains(c))feeds.Add(c);
                }
                else if(c.targetDisplay==0 && (!eye || c.depth<eye.depth))eye=c;
            }
            if(feeds.Count>1)feeds.Sort(CompareDepth);
            var prev=RenderTexture.active;
            bool msaa=eye && eye.allowMSAA;
            int k=parked;
            bool retain=false;
            try
            {
                foreach(var feed in feeds)
                {
                    if(!feed || !feed.isActiveAndEnabled || !feed.targetTexture ||
                       (drawnAt==Time.frameCount && drawn.Contains(feed)))continue;
                    feed.Render();
                }
                // ScreenSpaceOverlay otherwise disappears along with the swap chain.
                if(layers==null || Time.frameCount-scanned>=8)
                {
                    layers=FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None);
                    scanned=Time.frameCount;
                    if(layers.Length>canvases.Length)Array.Resize(ref canvases,layers.Length+4);
                }
                // The HUD is always composited separately at window resolution.
                // Putting it on the perspective camera crops the edges and tints
                // the UI with world atmosphere even at full render scale.
                MakeHud();
                Camera overlay=backgroundHud;
                if(eye)
                {
                    eye.allowMSAA=false;
                    float worldScale=budget && appliedScale>0f ? appliedScale : 1f;
                    int sw=Mathf.Max(1,Mathf.RoundToInt(width*worldScale));
                    int sh=Mathf.Max(1,Mathf.RoundToInt(height*worldScale));
                    if(!backgroundWorld || backgroundWorld.width!=sw || backgroundWorld.height!=sh)
                    {
                        if(backgroundWorld)Destroy(backgroundWorld);
                        backgroundWorld=new RenderTexture(sw,sh,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                            {name="Recorder reduced world",filterMode=FilterMode.Bilinear};
                        if(!backgroundWorld.Create())throw new InvalidOperationException("World render");
                    }
                    eye.targetTexture=backgroundWorld;eye.Render();eye.targetTexture=null;
                    backgroundImage.texture=backgroundWorld;
                    backing.enabled=true;
                }
                else backing.enabled=false;
                overlay.targetTexture=internalFrame;
                foreach(var c in layers)
                {
                    if(!c || !c.isActiveAndEnabled || !c.isRootCanvas || c.renderMode!=RenderMode.ScreenSpaceOverlay || c.targetDisplay!=0)continue;
                    if(k==canvases.Length)Array.Resize(ref canvases,k+8);
                    canvases[k++]=new CanvasInfo{layer=c,cam=c.worldCamera,distance=c.planeDistance,order=c.sortingOrder};
                    overlay.cullingMask|=1<<c.gameObject.layer;
                    c.renderMode=RenderMode.ScreenSpaceCamera;
                    c.worldCamera=overlay; c.planeDistance=overlay.nearClipPlane+.05f;
                    c.sortingOrder=canvases[k-1].order;
                }
                if(k!=parked)Canvas.ForceUpdateCanvases();
                RenderOverlay(overlay);
                retain=true;
                manualCount++;
                var settings=fit;
                settings.z=1f;
                settings.w=QualitySettings.activeColorSpace==ColorSpace.Linear?1f:0f;
                converter.SetVector("_Fit",settings);
                converter.SetTexture(kernel,"_Frame",internalFrame);
            }
            finally
            {
                if(eye){eye.targetTexture=null;eye.allowMSAA=msaa;}
                parked=k;
                if(!retain)RestoreCanvases();
                RenderTexture.active=prev;
            }
            return false;
        }
        Vector4 fit;
        void SizeFrame()
        {
            int w=Screen.width,h=Screen.height;
            if(frame && frame.width==w && frame.height==h)return;
            if(frame)Destroy(frame);
            frame=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            frame.name="OpenZ recorder source";
            frame.useMipMap=false;
            if(!frame.Create())throw new InvalidOperationException("Screen target");
            float f=w/(float)h;
            fit=new Vector4(Mathf.Max(1f,(W/(float)H)/f),Mathf.Max(1f,f/(W/(float)H)),SystemInfo.graphicsUVStartsAtTop?0f:1f,0f);
            converter.SetTexture(kernel,"_Frame",frame);
        }
        // Frame-time budget applies only during recording, without modifying an option
        // or saving an asset. The URP render scale affects the world before the HUD.
        UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset budget;
        float originalScale,appliedScale,slowMean;
        int slowFrames,sampledFrames,headroomFrames,originalMsaa,recMsaa;
        double adjustAt;
        // Log only a distribution, never frame buffers or input. Do not mix
        // menus, loading, paused briefings and the end screen into play FPS.
        readonly int[] playMs = new int[4096];
        int playFrames, playSlow, playHitches;
        double playElapsed, playRuleMs, playWorst;
        long playStamp;
                                                                                                     
        struct RecorderCosts
        {
            public int frames,conversions,submits,background;
            public long bgTime,peakBg;
            public void Copied(long ticks)
            {
                ++background;bgTime+=ticks;peakBg=Math.Max(peakBg,ticks);
            }
            public long ready,copy,transfer,setup;
            public long peakSetup,peakCopy,peakTransfer;
            public void Draw(long start,long pixels)
            {
                long t=TimeBase.GetTimestamp();
                ++conversions;
                copy+=pixels-start; ready+=t-pixels;
                peakCopy=Math.Max(peakCopy,t-start);
            }
            public void Submit(long start)
            {
                long cost=TimeBase.GetTimestamp()-start;
                ++submits;transfer+=cost;peakTransfer=Math.Max(peakTransfer,cost);
            }
            public void Setup(long start)
            {
                long cost=TimeBase.GetTimestamp()-start;
                ++frames;setup+=cost;peakSetup=Math.Max(peakSetup,cost);
            }
            public void Print()
            {
                double k=1000.0/TimeBase.Frequency;
                Debug.Log($"[OZRec] main calls frames={frames} setupMs={k*setup/Math.Max(1,frames):F3} conversions={conversions} screenMs={k*copy/Math.Max(1,conversions):F3} queueMs={k*ready/Math.Max(1,conversions):F3} sends={submits} submitMs={k*transfer/Math.Max(1,submits):F3} worstSetupMs={k*peakSetup:F2} worstCaptureMs={k*peakCopy:F2} worstSubmitMs={k*peakTransfer:F2} workerCalls={background} workerMs={k*bgTime/Math.Max(1,background):F3} workerMaxMs={k*peakBg:F2}");
            }
        }
        RecorderCosts costs;
        void ObservePlay()
        {
            var game = ZGame.I;
            if (!game || game.World == null || game.paused || game.World.GameOver ||
                loadUntil != 0 || !Application.isFocused)
            {
                playStamp = 0;
                return;
            }
            long now = TimeBase.GetTimestamp();
            long previous = playStamp;
            playStamp = now;
            if (previous == 0) return;
            double ms = (now - previous) * 1000.0 / TimeBase.Frequency;
            playMs[Math.Min(playMs.Length-1,(int)Math.Min(4095.0,ms*10+.5))]++;
            playElapsed += ms;
            playRuleMs += ZGame.RuleMsLastFrame;
            playWorst = Math.Max(playWorst,ms);
            if (ms > 50) ++playSlow;
            if (ms > 100) ++playHitches;
            ++playFrames;
        }
        double PlayPercentile(double quantile)
        {
            int remain = (int)Math.Ceiling(quantile*playFrames);
            for (int i=0;i<playMs.Length;i++)
                if ((remain-=playMs[i])<=0) return i*.1;
            return playWorst;
        }
        void ReportPlay()
        {
            if (playFrames < 1 || playElapsed <= 0) return;
            Debug.Log($"[OZRec] play frames={playFrames} active={playElapsed/1000:F3}s fps={playFrames*1000/playElapsed:F2} ms50={PlayPercentile(.50):F1} ms95={PlayPercentile(.95):F1} ms99={PlayPercentile(.99):F1} maxMs={playWorst:F1} over50={playSlow} over100={playHitches} rulesMs={playRuleMs/playFrames:F2}");
        }
        void RestoreBudget()
        {
            if(budget && Mathf.Abs(budget.renderScale-appliedScale)<.001f)
            {
                budget.renderScale=originalScale;
                Debug.Log($"[OZRec] restored world scale {budget.renderScale:F3}");
            }
            if(budget && recMsaa>0 && budget.msaaSampleCount==recMsaa)
                budget.msaaSampleCount=originalMsaa;
            recMsaa=0;
            budget=null;
            sampledFrames=slowFrames=headroomFrames=0;
        }
        void FrameBudget(bool starting)
        {
            var a=GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if(budget && (a!=budget || Mathf.Abs(budget.renderScale-appliedScale)>.001f))
                RestoreBudget();
            if(!a || !ZGame.I || ZGame.I.World==null || Screen.height<1200 || Application.targetFrameRate==30)
            {
                if(budget)RestoreBudget();
                return;
            }
            double now=Time.realtimeSinceStartupAsDouble;
            float ms=Time.unscaledDeltaTime*1000f;
            if(starting){adjustAt=0;sampledFrames=slowFrames=headroomFrames=0;slowMean=0;}
            if(ms<1 || ms>130 || now<adjustAt)return;
            OzFrameTimes.Sample();
            float gpu=OzFrameTimes.Have?(float)OzFrameTimes.Gpu:0;
            // Keep native resolution when the machine has enough headroom.
            bool overloaded=(ms>17.15f && (gpu<.1f || gpu>13.0f)) || gpu>16.5f;
            if(!starting)
            {
                ++sampledFrames;
                if(overloaded)++slowFrames;
                if(gpu>1 && gpu<10.5f && ms<17.15f)++headroomFrames;else headroomFrames=0;
                slowMean+=ms;
                if(sampledFrames<24)return;
            }
            bool reduce=starting ? (ms>18.35f && Screen.height>=1800 && (gpu<.1f || gpu>=15.8f)) : slowFrames>=5;
            float avg=starting?ms:slowMean/Math.Max(1,sampledFrames);
            sampledFrames=slowFrames=0;slowMean=0;
            if(!reduce && (!budget || headroomFrames<300))return;
            float scale=a.renderScale;
            float floor=Mathf.Min(scale,Mathf.Max(.50f,1080f/Screen.height));
            float next;
            if(reduce)
            {
                // Leave enough GPU time for HUD compositing, conversion and readback.
                float factor=Mathf.Clamp(Mathf.Sqrt(13f/Mathf.Max(16.7f,avg)),.64f,.9f);
                if(!budget && Screen.height>=2000 && avg>20)factor=.5f;
                next=Mathf.Max(floor,Mathf.Floor(scale*factor*32f)/32f);
            }
            else next=Mathf.Min(originalScale,scale+1f/16f);
            if(Mathf.Abs(scale-next)<.01f)return;
            if(!budget){budget=a;originalScale=scale;originalMsaa=a.msaaSampleCount;}
            // Avoid 4x overdraw on a saturated GPU. Post AA and the 4K HUD remain intact.
            if(reduce && next<=.63f && originalMsaa>1 && a.msaaSampleCount==originalMsaa)
            {
                recMsaa=1;a.msaaSampleCount=recMsaa;
            }
            a.renderScale=next;appliedScale=a.renderScale;adjustAt=now+.65;
            headroomFrames=0;
            Debug.Log($"[OZRec] 3D only {scale:F3} to {appliedScale:F3} at {avg:F2}ms gpu={gpu:F1}ms");
        }
        bool StartSession()
        {
            requested=false;
            if(Screen.width<16 || Screen.height<16 || OzState()==2)return Reject("Recording needs an active game window");
            try
            {
                folder=OzRecordingPaths.Choose(roots,OzFree,out bool low);
                if(folder==null)return Reject(low ? "Recording needs 8 GB of free space" : "Cannot write to the video folder");
                Debug.Log($"[OZRec] selected destination {folder} priority={Array.IndexOf(roots,folder)+1}/{roots.Length}");
                path=MoviePath(folder);
                manualStop=false;recover=false;reasonForStop=null;
                slots=GpuLimit;refused=false;maxGap=0;
                int ram=SystemInfo.systemMemorySize;
                slotLimit=ram>=24000 ? ReserveLimit : ram>=15000 ? 24 : ram>=11000 ? 16 : 10;
                for(int i=0;i<slots;i++)requests[i]=new Pending();
                SizeFrame();
                packed=new ComputeBuffer(W*H*3/8,4);
                converter.SetBuffer(kernel,"_YUV",packed);
                if(OzStartMode(encoder.file,path,encoder.mode)!=1)
                {
                    Release();
                    Debug.LogWarning("[OZRec] Start refused "+OzError());
                    return Reject("Cannot open a recording file");
                }
                generation++;
                manualCount=readBlack=0; fallback=false; lastDisplay=-1;
                RenderPipelineManager.beginCameraRendering+=BeforeDisplay;
                RenderPipelineManager.endCameraRendering+=Observe;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded+=ChangedScene;
                oldBg=Application.runInBackground;Application.runInBackground=true;
                running=true;announced=stopAfterFirst=false;
                count=next=queuePeak=pressure=failures=readErrors=0;
                closing=queueHold=slowing=false;
                skippedWall=0; peakLag=thinned=0; nextWarning=0;
                costs=default;
#if UNITY_STANDALONE_WIN
                if(SystemInfo.processorCount>=6
                    )
                {
                    try {copier=new OzFrameTransfer.CopyWorker();}
                    catch(Exception ex){Debug.LogWarning("[OZRec] using inline copy "+ex.GetType().Name);}
                }
#endif
                playFrames=playSlow=playHitches=0; playStamp=0;
                playElapsed=playRuleMs=playWorst=0;
                Array.Clear(playMs,0,playMs.Length);
                lastPcm=pcmAt=0;
                sent=issued=repeats=lastRead=0;
                diskCheck=Hz*2;
                FrameBudget(true);
                OzRecorderAudio.Begin();
                Debug.Log($"[OZRec] requested {Path.GetFileName(path)} source={Screen.width}x{Screen.height} 2160p60 encoder={ModeName(encoder.mode)}");
                StartCoroutine(Frames(generation));
                return true;
            }
            catch(Exception e)
            {
                Debug.LogWarning("[OZRec] Start "+e.GetType().Name);
                if(running)CloseSession("failed");else Release();
                return Reject("Recording could not start");
            }
        }
        IEnumerator Frames(int token)
        {
            var end=new WaitForEndOfFrame();
            while(token==generation && running)
            {
                yield return end;
                if(!running || token!=generation)yield break;
                try { Capture(); }
                catch(Exception e){Debug.LogError("[OZRec] readback "+e.GetType().Name+" "+e.Message);CloseSession("exception");}
            }
        }
        // Grow only a full ring. Inserting a free slot immediately before
        // the oldest frame leaves the submission order and timestamps intact.
        bool ReservePicture()
        {
            if(count>=GpuLimit && requests[(next+count-GpuLimit)%slots].Status(false)==0)
                return false;
            if(count<slots)return true;
            if(slots>=slotLimit)return false;
            Pending extra;
            try {extra=new Pending();}
            catch(OutOfMemoryException){slotLimit=slots;return false;}
            Array.Copy(requests,next,requests,next+1,slots-next);
            requests[next++]=extra;
            slots++;
            return true;
        }
        void Capture()
        {
            // Some window managers send a zero size while the game is hidden.
            // Retain the last valid render size and feed the offscreen camera.
            bool windowSized=Screen.width>=16 && Screen.height>=16;
            if(!windowSized && !frame)return;
            if(audioTrack==null)
            {
                long stamp=TimeBase.GetTimestamp();
                var map=new MovieClock(stamp);
                if(loadUntil!=0)map=map.Hold(loadUntil);
                audioTrack=new Track(map);
                activeAudio=audioTrack;
            }
            long now=TimeBase.GetTimestamp();
            if(loadUntil!=0)SyncLoad(now);
            int queued=OzQueued();
            PaceWriter(now,queued);
            var clock=audioTrack.clock;
            double phase=clock.Elapsed(now)*(double)Hz/TimeBase.Frequency;
            // While held, finish at the boundary, leaving its next slot for gameplay.
            long target=(now>=clock.limit ? 0L : 1L)+(long)(phase+.5);
            // Reject sub-frame scheduling noise at the normal 60 Hz frame limit.
            // No cumulative drift: use the real clock as soon as the difference
            // exceeds one frame. At faster display rates sample directly at 60 Hz.
            if(now<clock.limit && issued>0 && Application.targetFrameRate==Hz && Math.Abs(phase-issued)<.94)
                target=issued+1;
            if(target<=issued)return;
            // The encoder can owe several seconds of work even at a
            // modest picture depth. When it cannot accept ANY picture,
            // keep sampling the game on the same timeline rather than
            // freezing one image while the audio continues.
            int stride=CaptureStride(queued+count);
            if(refused || queued>=59 || count>=GpuLimit)
            {
                int left=Math.Max(1,slotLimit-count);
                long remaining=Math.Max(1L,MaxQueuedTicks-(issued-Consumed(queued)));
                stride=(int)Math.Max(2L,(remaining+left-1)/left);
            }
            if(issued>0 && now<clock.limit && target-issued<stride)
            { ++thinned; return; }
            if(!ReservePicture()){++pressure;return;}
            long begin=TimeBase.GetTimestamp();
            if(windowSized)SizeFrame();
            bool displayed=RecordScreen(windowSized);
            long pixels=TimeBase.GetTimestamp();
            PackPointer();
            converter.Dispatch(kernel,60,135,1);
            requests[(next+count)%slots].Issue(packed,target,displayed && !Application.isFocused);
            issued=target;
            count++;
            costs.Draw(begin,pixels);
        }
        void IncludeTail()
        {
            if(audioTrack==null || (count==0 && sent==0))return;
            long end=(long)(closeTime*Hz+.5);
            if(end<=issued)return;
            int tail=(next+count+slots-1)%slots;
            var last=requests[tail];
            if(count==0 && last.Status(false)<=0)return;
            last.until=end; issued=end;
            if(count==0){next=tail;count=1;}
        }
#if UNITY_STANDALONE_WIN
        OzFrameTransfer.CopyWorker copier;
        bool CopyPending=>copier!=null && copier.Pending;
        void EndCopy()
        {
            copier?.Dispose();
            copier=null;
        }
#else
        bool CopyPending=>false;
        void EndCopy(){}
#endif
        bool Collect(bool final)
        {
            // Cap copy-in bursts when the writer recovers. At 4K one
            // picture is ~12 MB. Never copy an entire backlog in one update.
            int copies=quitting ? int.MaxValue : 3;
            while(count>0 && copies>0)
            {
                var p=requests[next];
                int status=p.Status(quitting);
                if(status==0)break;
                if(status<0)
                {
                    next=(next+1)%slots;count--;
                    ++failures;
                    if(++readErrors>2)return false;
                    continue;
                }
                readErrors=0;
                long delta=p.until-sent;

                var data=p.bytes;
                // Completion can be several frames after the display callback.
                // Check the source of this exact image once, not the current frame.
                if(!CopyPending && p.checkDisplay && !Application.isFocused)
                {
                    p.checkDisplay=false;
                    bool blank=true;
                    for(int i=14529;i<W*H;i+=18973)if(data[i]>28){blank=false;break;}
                    readBlack=blank?readBlack+1:0;
                    if(!fallback && readBlack>=2){fallback=true;Debug.Log("[OZRec] background game camera");}
                    if(blank && !final)
                    {
                        next=(next+1)%slots;count--;
                        continue;
                    }
                }
                while(delta>0 && copies>0)
                {
                    int emit,result;
#if UNITY_STANDALONE_WIN
                    if(CopyPending)
                    {
                        // Only the acknowledgement advances this slot and audio.
                        // IncludeTail may have extended the slot since Begin.
                        if(!copier.Finish(out emit,out result,out long elapsed))break;
                        costs.Copied(elapsed);
                    }
                    else
#endif
                    {
                        emit=(int)Math.Min(delta,Math.Min(Hz,TickRoom()));
#if UNITY_STANDALONE_WIN
                        // Drain batches immediately. Offload the last ready frame
                        // only in steady state, never on a retry or at shutdown.
                        if(copier!=null && announced && !final && !refused && emit==delta &&
                            count<GpuLimit && OzQueued()<22 &&
                            (count==1 || requests[(next+1)%slots].Status(false)==0))
                        {
                            copier.Begin(data,emit);
                            break;
                        }
#endif
                        long captureSend=TimeBase.GetTimestamp();
                        result=emit>0 ? OzFrameTransfer.Send(data,emit) : 0;
                        if(emit>0)costs.Submit(captureSend);
                    }
                    if(result<0)return false;
                    if(result==0)
                    {
                        refused=true;
                        ++pressure;
                        break;
                    }
                    refused=false;
                    copies--;
                    maxGap=Math.Max(maxGap,(int)Math.Min(int.MaxValue,delta));
                    repeats+=emit-1;
                    sent+=emit;delta-=emit;
                    lastRead++;
                    ticksAtSubmission[(int)(lastRead&63)]=sent;
                    if(!announced && !final)
                    {
                        announced=true;
                        OzRecordControls.Started();
                        Debug.Log("[OZRec] first frame");
                    }
                }
                if(delta>0)break;
                next=(next+1)%slots;count--;
                queuePeak=Math.Max(queuePeak,OzQueued());
            }
            if(audioTrack==null)return true;
            long fill=sent;
            if(!final && OzQueued()>=53)fill=Math.Max(fill,Math.Min(sent+12,(long)(Seconds*Hz)));
            return audioTrack.Flush(fill,final);
        }
        Vector2 pressAt;
        float pressTime=-1f;
        bool pressRight;
        static readonly int PointerArt=Shader.PropertyToID("_PointerArt"),
            PointerBox=Shader.PropertyToID("_PointerBox"), Press=Shader.PropertyToID("_Press");
        bool ReadPointer(out Vector2 p)
        {
            p=default;
            var mouse=UnityEngine.InputSystem.Mouse.current;
            bool focus=Application.isFocused;
            if(mouse==null || !focus || !Cursor.visible ||
                Cursor.lockState==CursorLockMode.Locked || OzTouch.SoftPointer) return false;
            p=mouse.position.ReadValue();
            if(p.x<0 || p.y<0 || p.x>=Screen.width || p.y>=Screen.height) return false;
            p.y=Screen.height-1-p.y;
            return true;
        }

        void SamplePress()
        {
            var mouse=UnityEngine.InputSystem.Mouse.current;
            if(!running || !ReadPointer(out var at)) { pressTime=-1f; return; }
            if(!mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.wasPressedThisFrame) return;
            pressRight=mouse.rightButton.wasPressedThisFrame;
            if(!pressRight && OzUePressAt.ThisFrame(out var origin))
                at=new Vector2(origin.x,Screen.height-1-origin.y);
            pressAt=new Vector2((at.x+.5f)/Screen.width,(at.y+.5f)/Screen.height);
            pressTime=Time.unscaledTime;
        }

        // Coordinates in the final 4K frame, before the screen texture's
        // platform-specific flip. UI cursors are already in the frame.
        void PackPointer()
        {
            Vector4 box=Vector4.zero, pulse=Vector4.zero;
            Texture2D tile=null;
            if(ReadPointer(out var at))
            {
                var size=new Vector2(W/fit.x,H/fit.y);
                var edge=new Vector2((W-size.x)*.5f,(H-size.y)*.5f);
                if(!OzSoftCursor.Showing && OzKit.CursorTile && OzKit.CursorTile.width>=8)
                {
                    tile=OzKit.CursorTile;
                    float h=Mathf.Max(Screen.height,OzSettings.DisplayHeight);
                    float k=size.y/h;
                    Vector2 top=edge+new Vector2((at.x+.5f)*size.x/Screen.width,(at.y+.5f)*size.y/Screen.height)-OzKit.CursorHot*k;
                    box=new Vector4(Mathf.Round(top.x),Mathf.Round(top.y),tile.width*k,
                        QualitySettings.activeColorSpace==ColorSpace.Linear ? 1f : 0f);
                }
                float t=(Time.unscaledTime-pressTime)/.315f;
                if(pressTime>=0 && t>=0 && t<1f)
                {
                    var p=edge+Vector2.Scale(pressAt,size);
                    pulse=new Vector4(p.x,p.y,25f+38f*(1-(1-t)*(1-t)),(pressRight?-1f:1f)*(1-t*t));
                }
            }
            converter.SetVector(PointerBox,box);
            converter.SetVector(Press,pulse);
            converter.SetTexture(kernel,PointerArt,tile ? tile : Texture2D.blackTexture);
        }

        void Update()
        {
            SamplePress();
            if(closing)
            {
                PumpStop();
                if(closing)return;
            }
            if(draining)
            {
                int state=OzState();
                if(state==2 || state==1)return;
                draining=false;
                bool success=state==0 && OzError()==0 && sent>0;
                try {success=success && new FileInfo(path).Length>128;}
                catch(Exception){success=false;}
                Debug.Log($"[OZRec] closed state={state} error={OzError()} name={Path.GetFileName(path)}");
#if UNITY_STANDALONE_WIN
                Debug.Log($"[OZRec] writtenPictures={OzPictures()} timelineTicks={sent} writerHold={skippedWall:F3}s");
#endif
                if(recover && !manualStop && !quitting)
                {
                    // A device can become busy between the startup check and F1.
                    // Never overwrite the first file. Probe the remaining modes.
                    skipModes|=1<<encoder.mode;
                    recover=false;requested=true;Prepare(skipModes);
                }
                else if(!success || reasonForStop=="incomplete" || skippedWall>.05)
                    OzRecordControls.Notice(success && reasonForStop!="incomplete" ? "Encoder overloaded. Your clip has gaps" : "Recorder stopped early. Check your last clip");
                else if(reasonForStop=="disk reserve")
                    OzRecordControls.Notice("Clip saved. Recording stopped for low disk space");
                else if(!manualStop)
                    OzRecordControls.Notice("Clip saved. Recording stopped early");
            }
            if(requested && !checking && !running && !draining)
            {
                if(encoder==null){Reject(checkError??"No usable video encoder");return;}
                StartSession();
            }
            if(!running)
            {
                if(loadUntil!=0 && UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle!=loadingScene)loadUntil=0;
                return;
            }
            long beforeSetup=TimeBase.GetTimestamp();
            ObservePlay();
            FrameBudget(false);
            OzRecorderAudio.UpdateTap();
            costs.Setup(beforeSetup);
            if(OzState()!=1 || !string.IsNullOrEmpty(OzRecorderAudio.Error))
            {
                CloseSession("device "+OzError()+" "+OzRecorderAudio.Error);return;
            }
            if(!Collect(false)){CloseSession("writer pressure or device loss");return;}
            if(stopAfterFirst && announced){CloseSession("stop");return;}
            if(sent>=diskCheck)
            {
                diskCheck=sent+2*Hz;
                bool room=HaveRoom();
                if(!room){CloseSession("disk reserve");return;}
                long mix=OzRecorderAudio.Frames;
                if(mix!=lastPcm){lastPcm=mix;pcmAt=sent;}
                else if(sent-pcmAt>=2*Hz)
                {
                    pcmAt=sent;
                    OzRecorderAudio.BeforeRigChange();OzRecorderAudio.UpdateTap();
                }
            }
        }
        void CloseSession(string reason)
        {
            if(!running)return;
            closeTime=audioTrack==null ? 0 : Seconds;
            closingReason=reason;
            running=false;
            activeAudio=null;
            reasonForStop=reason;
            manualStop=reason=="stop" || reason=="exit";
            int code=OzError();
            recover=!manualStop && encoder!=null && encoder.mode!=0 && (sent<Hz*3 || code==1460) &&
                (code==109 || code==32 || code==1460 || (code&0x20000000)!=0);
            draining=closing=true;
            closeDeadline=TimeBase.GetTimestamp()+TimeBase.Frequency*16;
            // Cut input immediately. Release the camera and settings before
            // a menu, replay or new scene begins. Only readbacks and PCM
            // for the original cutoff are allowed to drain afterwards.
            OzRecorderAudio.End();
            RestoreBudget();
            DetachView();
            IncludeTail();
            PumpStop();
        }
        void PumpStop()
        {
            if(!closing)return;
            bool ok=false;
            try
            {
                ok=OzState()==1 && Collect(true);
                if(ok && (count>0 || (audioTrack!=null && !audioTrack.Through(sent))))
                {
                    if(TimeBase.GetTimestamp()<closeDeadline)return;
                    ok=false;
                }
            }
            catch(Exception e){Debug.LogWarning("[OZRec] saving "+e.GetType().Name);}
            closing=false;
            try
            {
                ReportPlay();
                costs.Print();
                string reason=closingReason;
                if(!ok || failures!=0)reasonForStop="incomplete";
                Debug.Log($"[OZRec] {reason} sent={sent} images={lastRead} manual={manualCount} repeated={repeats} pending={count} high={queuePeak} busy={pressure} errors={failures} audio={OzRecorderAudio.Frames} pad={audioTrack?.padded} clock={closeTime:F3} thinned={thinned} slots={slots} longestStep={maxGap} peakLag={peakLag/(double)Hz:F3}s held={skippedWall:F3}s ok={ok}");
            }
            finally
            {
                EndCopy();
                OzStop();
                Application.runInBackground=oldBg;
                Release();
            }
        }
        void DetachView()
        {
            RenderPipelineManager.beginCameraRendering-=BeforeDisplay;
            RestoreCanvases();
            RenderPipelineManager.endCameraRendering-=Observe;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded-=ChangedScene;
            if(internalFrame){Destroy(internalFrame);internalFrame=null;}
            if(backgroundWorld){Destroy(backgroundWorld);backgroundWorld=null;}
            if(backgroundHud){Destroy(backgroundHud.gameObject);backgroundHud=null;backing=null;backgroundImage=null;}
            layers=null;Array.Clear(views,0,views.Length);
            feeds.Clear();drawn.Clear();drawnAt=-1;scanned=-1000;
        }
        void Release()
        {
            EndCopy();
            DetachView();
            audioTrack=null;
            for(int i=0;i<requests.Length;i++)
            {
                requests[i]?.Dispose();requests[i]=null;
            }
            count=next=0;
            if(packed!=null){packed.Release();packed=null;}
            if(frame){Destroy(frame);frame=null;}
        }
        void OnApplicationQuit()
        {
            quitting=true;
            requested=false;
            if(running)CloseSession("exit");
            if(!draining)return;
            // The application is shutting down and will get no more Updates.
            // OzQuit grants the recorder 26 s in total, including native drain.
            var end=TimeBase.GetTimestamp()+TimeBase.Frequency*23;
            while(closing)
            {
                PumpStop();
                if(closing)Thread.Sleep(2);
            }
            while(TimeBase.GetTimestamp()<end && OzState()>0)Thread.Sleep(10);
            Debug.Log("[OZRec] exit drain state="+OzState());
        }
    }
}
#else
namespace OpenZ
{
    // Standalone desktop builds own the recorder. Editor and other targets use this no-op.
    public static class OzGameRecorder
    {
        public static bool Recording=>false;
        public static void LevelLoading(){}
        public static void PushAudio(float[] data,int channels){}
    }
}
#endif

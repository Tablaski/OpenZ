using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public sealed partial class ZodFlyover
    {
        internal Camera HolidayCamera => camC;
    }

    public sealed partial class FlybySky
    {
        // The adventure sky is submitted only to Camera.main. Reuse its exact
        // live material and mesh for the close-up, without retagging cameras.
        internal void DrawCampSky(Camera camera)
        {
            if (!camera || !tex || !mat || Weight <= 0f) return;
            var draw = new RenderParams(mat)
            {
                camera = camera, layer = 0, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
                worldBounds = new Bounds(camera.transform.position, Vector3.one * (DomeRadius * 2.2f))
            };
            Graphics.RenderMesh(draw, Dome(), 0, Matrix4x4.TRS(camera.transform.position, Quaternion.identity, Vector3.one * DomeRadius));
        }
    }

    public sealed partial class OzL01Film
    {
        public RenderTexture CampFeed { get; private set; }
        public float CampOpacity { get; private set; }

        Camera campCamera;
        RenderPipeline.StandardRequest campRequest;
        DepthOfField redFocus;
        bool campFault, campPrepared;
        float landscapeFocus, landscapeAperture, flagRoom;
        Vignette insetEdges;
        Transform foregroundCactus;

        // Only the visible parts of the local desert kit. No gameplay plant,
        // physics, shadow or audio source is registered in the world.
        void SetCampForeground(bool show)
        {
            if (show && !foregroundCactus)
            {
                var asset = Resources.Load<GameObject>("OpenZ/DetailsV2/DV2_SD1_CactusA");
                if (!asset) return;
                foregroundCactus = new GameObject("Camp cactus").transform;
                foregroundCactus.SetParent(transform,false);
                foreach(var mf in asset.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh || !(mf.name.StartsWith("BODY_") || mf.name.StartsWith("LOOSE_"))) continue;
                    var src = mf.GetComponent<MeshRenderer>();
                    if (!src) continue;
                    var piece = new GameObject(mf.name);
                    piece.transform.SetParent(foregroundCactus,false);
                    piece.transform.SetLocalPositionAndRotation(mf.transform.position,mf.transform.rotation);
                    piece.transform.localScale=mf.transform.lossyScale;
                    piece.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                    var rd=piece.AddComponent<MeshRenderer>();
                    rd.sharedMaterials=src.sharedMaterials;
                    rd.shadowCastingMode=ShadowCastingMode.Off;
                }
                foregroundCactus.SetPositionAndRotation(chairs+new Vector3(.66f,0f,-1.84f),Quaternion.Euler(0,-32,0));
                var bounds=new Bounds(foregroundCactus.position,Vector3.zero);
                foreach (var r in foregroundCactus.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                foregroundCactus.localScale=Vector3.one*(1.43f/Mathf.Max(.1f,bounds.size.y));
            }
            if (foregroundCactus) foregroundCactus.gameObject.SetActive(show);
        }

        void BuildRedTour()
        {
            var main = shot.HolidayCamera;
            if (!main) return;
            flagRoom = Mathf.InverseLerp(100f, 250f, OzFlagSizeOption.Saved);
            var host = new GameObject("L01 camp close-up");
            host.transform.SetParent(transform, false);
            campCamera = host.AddComponent<Camera>();
            campCamera.CopyFrom(main);
            campCamera.enabled = false;
            campCamera.targetTexture = null;
            campCamera.rect = new Rect(0, 0, 1, 1);
            campCamera.aspect = 16f / 9f;
            campCamera.allowMSAA = false;
            campCamera.allowDynamicResolution = false;
            campCamera.useOcclusionCulling = false;
            campCamera.stereoTargetEye = StereoTargetEyeMask.None;
            var src = main.GetUniversalAdditionalCameraData();
            var data = campCamera.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = src.renderPostProcessing;
            data.volumeLayerMask = src.volumeLayerMask;
            data.volumeTrigger = campCamera.transform;
            data.renderShadows = src.renderShadows;
            data.requiresColorOption = src.requiresColorOption;
            data.requiresDepthOption = src.requiresDepthOption;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.stopNaN = true;
            data.dithering = true;

            CampFeed = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
            {
                name = "L01 live camp", hideFlags = HideFlags.DontSave,
                useMipMap = false, autoGenerateMips = false, antiAliasing = 1,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            campRequest = new RenderPipeline.StandardRequest { destination = CampFeed };
        }

        // Direct the inset alone. FrameShot still owns the fallback lens and
        // RedLandscape owns the entire world view during this exchange.
        const float CampReprimand = 26.24f; // 37.49 seconds on the unbroken soundtrack
        void CampLens(Vector3 eye, Vector3 subject, float lens, float bank = 0f)
        {
            var look = Quaternion.LookRotation(subject-eye, Vector3.up);
            if (!OzMotion.Reduced && bank != 0f) look *= Quaternion.AngleAxis(bank,Vector3.forward);
            campCamera.transform.SetPositionAndRotation(eye,look);
            campCamera.fieldOfView = lens;
        }

        // The camp animation slows during the double take. Keep the edit and
        // facial push on the voice clock, including on a low frame rate.
        const float ImpactAt = Prologue + Burst, ReactionAt = ImpactAt + .284f;
        const float PushAt = ImpactAt + .628f, FaceAt = PushAt + .31f, ReverseAt = 31.23f;
        void DirectCampReveal()
        {
            // FrameShot supplies the same composition to the inset and fallback.
            // Profile, with the prop reading against open space, then both reactions.
            if (Clock < ReactionAt)
            {
                float approach = OzMotion.Reduced ? 1f : Ease(Signal, Burst, now);
                float kick = Jolts(Burst, 1.16f);
                float rumble = OzMotion.Reduced ? 0f : Ease(ImpactAt, ImpactAt + .052f, Clock)
                    * (1f - Ease(ImpactAt + .052f, ReactionAt, Clock));
                var eye = GeneralPosition + Vector3.Lerp(
                    new Vector3(-3.48f, 1.65f, -.94f), new Vector3(-3.28f, 1.56f, -1.02f), approach);
                var target = GeneralPosition + new Vector3(-.42f, 1.63f + kick * .094f, -.67f + .032f * rumble);
                shot.HolidayPose("camp_reveal", eye, target, 34.6f - 1.26f * rumble, kick * 1.56f, 0f);
                return;
            }

            // Hold the chair reaction until the puff and both hands are legible.
            // The reduced motion option cuts to the same face without the whip.
            float fly = OzMotion.Reduced ? (Clock < FaceAt ? 0f : 1f) : Ease(PushAt, FaceAt, Clock);
            float settle = OzMotion.Reduced ? 1f : Ease(FaceAt, FaceAt + .16f, Clock);
            float drift = OzMotion.Reduced ? 0f : Ease(ReactionAt, PushAt, Clock);
            float jolt = Jolts(Burst, .42f);
            var from = chairs + new Vector3(.21f - .10f * drift, 3.80f + .096f * jolt, -6.85f);
            var wide = chairs + new Vector3(.045f, 1.30f, .20f);
            var closeEye = GeneralPosition + new Vector3(-.25f, 2.025f, -2.14f);
            var focus = GeneralPosition + new Vector3(-.016f, 2.302f, -.155f);
            float twist = -1.76f * 4f * fly * (1f - fly) + .75f * fly * (1f - settle);
            shot.HolidayPose("memory_refresh", Vector3.Lerp(from, closeEye, fly),
                Vector3.Lerp(wide, focus, Mathf.Pow(fly, .77f)),
                Mathf.Lerp(36.2f, 16.45f + 1.35f * settle, fly), twist + jolt, 0f);
        }

        void DirectGeneralInset()
        {
            // The reveal and Alan's reverse are already framed by FrameShot.
            if (now < 22.835f || now >= PullBack) return;
            if (now < CampReprimand)
            {
                float u = Ease(22.84f,Order,now);
                var eye = GeneralPosition + Vector3.Lerp(new Vector3(-.23f,1.42f,-4.65f),new Vector3(-.18f,1.50f,-4.02f),u);
                CampLens(eye,GeneralPosition+new Vector3(-.08f,2.01f+.07f*u,-.05f),25.8f-1.42f*u);
            }
            else if (now >= CampReprimand && now < Order-.06f)
            {
                                                                          
                                                                               
                float u = Ease(CampReprimand,Order-.06f,now);
                var eye = GeneralPosition + Vector3.Lerp(new Vector3(.84f,1.86f,-2.04f),new Vector3(.58f,1.89f,-1.92f),u);
                var at = GeneralPosition + Vector3.Lerp(new Vector3(-.06f,2.185f,-.16f),new Vector3(-.055f,2.228f,-.16f),u);
                CampLens(eye,at,39.4f-.45f*u);
            }
            else if (now >= Order-.06f)
            {
                // Reveal both throws before the windup. Hold the full arc,
                // the two impacts and the roll-out through the last syllable.
                float u = Ease(Order-.06f,PullBack-.28f,now);
                var eye = chairs + Vector3.Lerp(new Vector3(-.48f,4.72f,-8.25f),new Vector3(.43f,4.53f,-8.65f),u);
                CampLens(eye,chairs+new Vector3(0,1.185f,0),32.7f-.35f*u);
            }
        }

        // Preserve the actor lens as soon as its pose is known, then switch
        // the main lens before FlagView's LateUpdate (120) samples the view.
        // The camp camera still draws after the final wrist poses at 220.
        void PrepareRedTour()
        {
            campPrepared = false;
            if (now < Door || now >= PullBack || released || campFault || !campCamera || !CampFeed) return;
            var main = shot.HolidayCamera;
            if (!main) return;
            campCamera.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            campCamera.cullingMask = main.cullingMask;
            campCamera.fieldOfView = main.fieldOfView;
            DirectGeneralInset();
            campCamera.nearClipPlane = Mathf.Min(.095f, main.nearClipPlane);
            campCamera.farClipPlane = main.farClipPlane;
            campCamera.backgroundColor = main.backgroundColor;
            campCamera.ResetWorldToCameraMatrix();
            campCamera.ResetProjectionMatrix();
            campCamera.ResetCullingMatrix();
            landscapeFocus = 0f;
            RedLandscape(now + CampExtra);
            campPrepared = true;
        }

        void RenderRedTour()
        {
            CampOpacity = 0f;
            if (now < Door || released || campFault || !campCamera || !CampFeed) return;
            if (now >= PullBack)
            {
                // Hold the final performance frame through the cut to the
                // actual squads. FrameShot already owns the return to play.
                if (CampFeed.IsCreated()) CampOpacity = 1f - Ease(PullBack, PullBack + .25f, now);
                if (redFocus) redFocus.active = false;
                if (flightVolume) flightVolume.weight = 1f - Ease(PullBack, PullBack + .3f, now);
                if (tourBrush && tourBrush.gameObject.activeSelf) tourBrush.gameObject.SetActive(false);
                return;
            }
            if (!campPrepared) PrepareRedTour();
            if (!campPrepared) return;
            campPrepared = false;
            if (!redFocus && flightProfile)
            {
                if (!flightProfile.TryGet(out redFocus)) redFocus = flightProfile.Add<DepthOfField>(false);
                redFocus.aperture.Override(1.7f);
                redFocus.focalLength.Override(125f);
                redFocus.bladeCount.Override(6);
                if (!flightProfile.TryGet<Vignette>(out _))
                {
                    insetEdges = flightProfile.Add<Vignette>(false);
                    insetEdges.intensity.Override(.16f);
                    insetEdges.smoothness.Override(.45f);
                }
            }
            if (flightVolume) flightVolume.weight = 1f;
            bool conversation = now >= Lounge && now < Signal;
            bool question = now >= 16.13f && now < 19.27f;
            bool snap=Clock>=FaceAt-.09f && Clock<ReverseAt && (!OzMotion.Reduced || Clock>=FaceAt);
            bool close = snap || now >= 22.835f && now < Order-.06f;
            bool alarm = Clock >= ReverseAt && now < 22.835f;
            bool profile = now >= Signal && Clock < ReactionAt;
            if (redFocus)
            {
                bool focus = conversation || close || alarm || profile;
                if (focus)
                {
                    bool scold = close && now >= CampReprimand;
                    var subject = profile ? GeneralPosition + new Vector3(-.32f, 1.74f, -.82f)
                        : snap ? GeneralPosition+new Vector3(0,2.29f,-.215f) : close ? GeneralPosition + new Vector3(0,2.18f,-.14f)
                        : chairs + (alarm ? new Vector3(-1f,1.48f,-.07f)
                        : question ? new Vector3(-1.04f,1.36f,-.26f)
                        : now < 16.13f ? new Vector3(0,1.12f,-.11f) : new Vector3(1.04f,1.16f,.1f));
                    redFocus.focusDistance.Override(Mathf.Max(.5f,Vector3.Dot(subject-campCamera.transform.position,campCamera.transform.forward)));
                    redFocus.focalLength.Override(profile ? 72f : snap ? 62f : scold ? 52f : question ? 80f : close ? 75f : alarm ? 46f : 61f);
                    redFocus.aperture.Override(profile ? 3.2f : snap ? 5.6f : scold ? 3.2f : question ? 1.6f : 2.4f);
                }
                redFocus.mode.Override(focus ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Off);
            }
            SetCampForeground(question);
            if (insetEdges) insetEdges.active = true;
            // The profile looks across the canyon shadow. Bring the two existing
            // stage lamps around with the lens so the coat and dark metal separate.
            // This changes only the inset draw. Keep the world and reverse intact.
            bool relight = profile && general && bounceKey && skyEdge;
            Vector3 savedSand = relight ? bounceKey.transform.position : default;
            Vector3 savedSky = relight ? skyEdge.transform.position : default;
            float sand = relight ? bounceKey.intensity : 0f, sky = relight ? skyEdge.intensity : 0f;
            var old = RenderTexture.active;
            try
            {
                if (relight)
                {
                    bounceKey.transform.position = GeneralPosition + new Vector3(-2.96f, 2.88f, -1.89f);
                    bounceKey.intensity = 16.2f;
                    skyEdge.transform.position = GeneralPosition + new Vector3(1.37f, 3.61f, -.18f);
                    skyEdge.intensity = 13.25f;
                }
                if (!CampFeed.IsCreated() && !CampFeed.Create()) throw new System.InvalidOperationException("Camp feed allocation failed");
                if (FlybySky.I) FlybySky.I.DrawCampSky(campCamera);
                // URP's StandardRequest updates volumes for this camera. Its
                // SingleCameraRequest would inherit the previous view's bokeh.
                if (RenderPipeline.SupportsRenderRequest(campCamera, campRequest))
                    RenderPipeline.SubmitRenderRequest(campCamera, campRequest);
                else
                {
                    campCamera.targetTexture = CampFeed;
                    campCamera.Render();
                }
            }
            catch (System.Exception ex)
            {
                // Keep the original close-up full frame when no RT can be drawn.
                campFault = true;
                FrameShot();
                if (flightVolume) flightVolume.weight = 0f;
                if (tourBrush) tourBrush.gameObject.SetActive(false);
                Debug.LogException(ex);
                return;
            }
            finally
            {
                if (relight)
                {
                    bounceKey.transform.position = savedSand;
                    bounceKey.intensity = sand;
                    skyEdge.transform.position = savedSky;
                    skyEdge.intensity = sky;
                }
                SetCampForeground(false);
                if (redFocus)
                {
                    redFocus.mode.Override(DepthOfFieldMode.Off);
                    redFocus.focalLength.Override(125f);
                    redFocus.aperture.Override(1.7f);
                }
                if (insetEdges) insetEdges.active = false;
                campCamera.targetTexture = null;
                RenderTexture.active = old;
            }

            CampOpacity = Ease(Door, Door + .16f, now);
            if (redFocus && landscapeFocus > 0f)
            {
                // Render the world after the inset has released its own lens.
                redFocus.focusDistance.Override(landscapeFocus);
                redFocus.aperture.Override(landscapeAperture);
                redFocus.mode.Override(DepthOfFieldMode.Bokeh);
            }
        }

        void RedFocusAt(float metres, float aperture = 1.7f)
        {
            landscapeFocus = Mathf.Max(1f, metres);
            landscapeAperture = aperture;
        }

        void RedLandscape(float clock)
        {
            const float relay = 12.22f, works = 15.37f, spring = works + 3.85f;
            const float shore = 23.55f, road = 23.26f + ReplyDelay, north = Order + ReplyDelay, end = PullBack + ReplyDelay;

            if (clock < relay)
            {
                float u = U(Door, relay, clock);
                var light = RenderSettings.sun;
                Vector3 sun = FlybySky.VisualSun(light ? -light.transform.forward : new Vector3(.94f,.16f,-.3f).normalized);
                float yaw = Mathf.Atan2(sun.x, sun.z)*Mathf.Rad2Deg - 12f + 3f*u;
                var eye = Vector3.Lerp(new Vector3(20,22,-116), new Vector3(32,24,-117), u);
                var ray = Quaternion.Euler(10f + 2f*u, yaw, 0) * Vector3.forward;
                shot.HolidayPose("red_daybreak",eye,eye + ray*65f,47f + 2f*u,-.5f + .95f*u,0f);
            }
            else if (clock < works)
            {
                // Skim the lamp line to reveal the dish over the east road.
                float u = U(relay, works, clock);
                var eye = Vector3.Lerp(new Vector3(69,3.5f,-127.65f), new Vector3(73.8f,4.8f,-129.1f), u);
                var ray = Quaternion.Euler(-1f,53f - 7f*u,0) * Vector3.forward;
                RedFocusAt(Vector3.Dot(ray, new Vector3(91,4,-119) - eye));
                shot.HolidayPose("red_relay",eye,eye + ray*21f,45f + u,0f,0f);
            }
            else if (clock < spring)
            {
                // Alan asks what they are here for. Pass the cactus at the west
                // works and hold the available jeep and factory gate in one shot.
                float u = U(works,spring,clock);
                u -= .026f*Mathf.Sin(u*2f*Mathf.PI);
                var eye = Vector3.Lerp(new Vector3(17.8f,6.45f,-142.4f),new Vector3(10.9f,3.8f,-135.4f),u);
                var at = Vector3.Lerp(new Vector3(16.65f,3.5f,-119.5f),new Vector3(17.8f,2.4f,-119.6f),u);
                RedFocusAt(Vector3.Dot((at-eye).normalized,new Vector3(18,3,-121)-eye));
                shot.HolidayPose("red_west_works",eye,at,42f+u,.65f-1.1f*u,0f);
            }
            else if (clock < shore)
            {
                // Skim over the huts and descend between the two near palms.
                // Keep the entire stream and the blue water in the same frame.
                float u = U(spring,shore,clock);
                var eye = Vector3.Lerp(new Vector3(80.6f,13.2f,-32.8f),new Vector3(86.8f,8.35f,-35.8f),u);
                var at = Vector3.Lerp(new Vector3(103,6.8f,-16.1f),new Vector3(105,6.2f,-18.5f),u);
                RedFocusAt(Vector3.Dot((at-eye).normalized,new Vector3(105,3,-20)-eye),4.6f);
                shot.HolidayPose("red_spring",eye,at,53f+4f*u,.3f-.65f*u,0f);
            }
            else if (clock < road)
            {
                // Cross behind the palm crown at the southern rim. This move
                // carries on through the longer reaction in the live insert.
                float u = U(shore, road, clock);
                var eye = Vector3.Lerp(new Vector3(12.1f,5.37f,-158.5f), new Vector3(14.5f,5.66f,-160.9f), u);
                var at = Vector3.Lerp(new Vector3(40,4,-144), new Vector3(42,4,-142), u);
                RedFocusAt(Vector3.Distance(eye,new Vector3(64,6,-142)));
                shot.HolidayPose("red_grove",eye,at,49f + 2f*u,0f,0f);
            }
            else if (clock < north)
            {
                // The northwestern flag has a jeep only seven metres away.
                // Keep both in full view as the lens passes the roadside.
                float u = U(road,north,clock);
                u -= .026f*Mathf.Sin(u*2f*Mathf.PI);
                var eye = Vector3.Lerp(new Vector3(48.9f,8.35f,-43.1f),new Vector3(41.45f,5.55f,-35.35f),u);
                eye += flagRoom * Vector3.Lerp(new Vector3(5.4f,1.35f,1.1f),new Vector3(4.3f,1.4f,3.8f),u);
                var at = Vector3.Lerp(new Vector3(26,2.4f,-42.55f),new Vector3(26.5f,2.1f,-43.05f),u);
                at.y += 1.9f*flagRoom;
                var focus = Vector3.Lerp(new Vector3(30,1,-44),new Vector3(25,2+3f*flagRoom,-39),.25f+.53f*Ease(.08f,.9f,u));
                RedFocusAt(Vector3.Dot((at-eye).normalized,focus-eye),4.8f);
                shot.HolidayPose("red_flag_lane",eye,at,43.5f-1.25f*u+2f*flagRoom,.24f-.6f*u,0f);
            }
            else
            {
                float u = U(north, end, clock);
                var eye = Vector3.Lerp(new Vector3(110,34,-75), new Vector3(90,28,-64), u);
                var at = Vector3.Lerp(new Vector3(54,3,-30), new Vector3(56,4,-29), u);
                shot.HolidayPose("red_north",eye,at,44f + 2f*u,-.45f*(1f-u),0f);
            }
        }

        void ReleaseRedTour()
        {
            CampOpacity = 0f;
            if (campCamera)
            {
                campCamera.enabled = false;
                campCamera.targetTexture = null;
                Destroy(campCamera.gameObject);
                campCamera = null;
            }
            if (foregroundCactus) Destroy(foregroundCactus.gameObject);
            campRequest = null;
            if (CampFeed)
            {
                CampFeed.Release();
                Destroy(CampFeed);
                CampFeed = null;
            }
            // The common ReleaseOrbit owns the profile, focus component and D12.
            redFocus = null;
            insetEdges = null;
        }
    }
}

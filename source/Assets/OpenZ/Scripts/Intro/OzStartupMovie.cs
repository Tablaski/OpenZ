using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace OpenZ.Intro
{
    /// <summary>Good Holiday plays once before MainMenu starts loading its own videos, audio and input.</summary>
    [DefaultExecutionOrder(-500)]
    public sealed class OzStartupMovie : MonoBehaviour
    {
        public const string Full = "GoodHoliday_4k.mp4", Light = "GoodHoliday_1080.mp4", Linux = "GoodHoliday_vp8.webm";
        public const string SourceFolder = "StartupMovies", PlayerFolder = "Intro";
        const string Remember = "oz_intro_light_gpu_17";
        const float PrepareLimit = 6f, FirstFrameLimit = 2.5f, StallLimit = 2.5f;
        const float Duration = 1126f / 30f;

        OpenZMainMenu menu;
        AudioDirector director;
        OzMenuPerf menuPerf;
        ZodBriefing cameo;
        bool heldWarmup, priorWarmup;
        AudioSource sound;
        float[] proofMix;
        float proofPeak;
        VideoPlayer video;
        RawImage image;
        RectTransform hint;
        string folder, file, gpu;
        bool saveOutcome, cursorWasVisible, error, ended, firstReady, paused, leaving;
        int leaveFrame;
        float requested, primed, started, first, pauseAt;
        readonly Pacing pace = new Pacing();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (OzIntro.PlayedThisLaunch || SceneManager.GetActiveScene().name != OzIntro.MenuScene) return;
            OzIntro.PlayedThisLaunch = true;
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ||
                OzSettings.TakeArg || OzIntro.CommandLineOff || !OzIntro.Enabled) return;
            var menu = FindFirstObjectByType<OpenZMainMenu>();
            if (!menu || !menu.isActiveAndEnabled) return;
            var movie = new GameObject("OpenZ_GoodHoliday").AddComponent<OzStartupMovie>();
            try { movie.Begin(menu); }
            catch (Exception e) { movie.Finish("initialization error (" + e.GetType().Name + ")"); }
        }

        void Begin(OpenZMainMenu target)
        {
            cursorWasVisible = Cursor.visible;
            menu = target;
            OzIntro.Running = true;
            priorWarmup = OzShaderWarm.MenuHold;
            heldWarmup = true;
            HoldMenu();
            Cursor.visible = false;
            folder = Application.isEditor
                ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", SourceFolder))
                : Path.Combine(Application.streamingAssetsPath, PlayerFolder);
            gpu = SystemInfo.graphicsDeviceName + "|" + SystemInfo.graphicsDeviceVersion;
            bool testFull = GameBoot.DevArg("-ozintro4k"), testLight = GameBoot.DevArg("-ozintro1080");
            saveOutcome = !Application.isEditor && !Debug.isDebugBuild && !testFull && !testLight &&
                !Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, "-ozintrocheck", StringComparison.OrdinalIgnoreCase));
            bool preferFull = testFull || (!testLight && !OzMenuVideo.UseLight && PlayerPrefs.GetString(Remember, "") != gpu &&
                (Screen.width >= 3840 || Screen.height >= 2160) && SystemInfo.maxTextureSize >= 4096 &&
                SystemInfo.graphicsMemorySize >= 4096 && SystemInfo.systemMemorySize >= 8192 && SystemInfo.processorCount >= 8);
            string choice = Choose(OzMenuVideo.LinuxSet, preferFull, Exists(Full), Exists(Light), Exists(Linux));
            if (choice == null) { Finish("no compatible movie file"); return; }
            BuildOverlay();
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false; sound.spatialBlend = 0f; sound.priority = 0;
            // The movie has one mixed track. Follow the player's overall mix without muting the whole
            // soundtrack when just the announcer or one other channel has been turned down.
            float music = PlayerPrefs.GetInt("oz_music", 1) == 1 ? PlayerPrefs.GetFloat("oz_vol_music", 1f) : 0f;
            sound.volume = Mathf.Clamp01((music + PlayerPrefs.GetFloat("oz_vol_effects", 1f) +
                PlayerPrefs.GetFloat("oz_vol_voice", 1f) + PlayerPrefs.GetFloat("oz_vol_robots", 1f)) * 0.25f);
            if (Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, "-ozintrocheck", StringComparison.OrdinalIgnoreCase))) proofMix = new float[1024];
            file = choice;
        }

        // RuntimeInitialize callbacks can install the director, the menu profiler and the
        // standalone cameo in either order. Hold their Start methods as well as the menu's.
        // Leave the listener/DSP clock alone, so the movie owns the only playing source.
        void Start() => HoldMenu();

        void HoldMenu()
        {
            if (!menu) return;
            if (menu.enabled) menu.enabled = false;
            if (AudioDirector.I && AudioDirector.I.isActiveAndEnabled)
            {
                director = AudioDirector.I;
                director.enabled = false;
            }
            if (ZodBriefing.I && ZodBriefing.I.isActiveAndEnabled && ZodBriefing.I.gameObject.scene == menu.gameObject.scene)
            {
                cameo = ZodBriefing.I;
                cameo.enabled = false;
            }
            if (OzMenuPerf.I && OzMenuPerf.I.isActiveAndEnabled)
            {
                menuPerf = OzMenuPerf.I;
                menuPerf.enabled = false;
            }
            OzShaderWarm.MenuHold = true;
        }


        bool Exists(string name) => File.Exists(Path.Combine(folder, name));
        internal static string Choose(bool linux, bool full, bool hasFull, bool hasLight, bool hasVp8)
        {
            if (linux) return hasVp8 ? Linux : null;
            if (full && hasFull) return Full;
            return hasLight ? Light : hasFull ? Full : null;
        }

        void BuildOverlay()
        {
            var root = Hud.Node("Intro", transform);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
            Hud.Img(root, "Black", Color.black).rectTransform.Fill();
            var screen = Hud.Node("Film", root);
            image = screen.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false; image.enabled = false;
            var fit = screen.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 16f / 9f;

            // Small, fixed lower-right hint. Keep the text readable against white snow and black frames alike.
            hint = Hud.Img(root, "Skip", new Color32(14, 17, 18, 210)).rectTransform;
            hint.Anchor(Vector2.right, Vector2.right, new Vector2(-36, 32), new Vector2(141, 34));
            Hud.Img(hint, "Accent", OzUi.Amber).rectTransform.TL(0, 0, 3, 34);
            Hud.Img(hint, "Key", new Color32(245, 180, 62, 255)).rectTransform.TL(11, 6, 65, 22);
            Hud.Label(hint, "Space", "SPACE", 13, new Color32(22, 23, 24, 255), 0.07f, OzStyle.Plain).At(43.5f, 17, OzH.C, true, 64);
            Hud.Label(hint, "Action", "SKIP", 14, OzUi.Ink, 0.09f, OzStyle.Plain).At(108, 17, OzH.C, true, 53);
        }

        void Prepare(string name)
        {
            file = name;
            requested = Time.unscaledTime; primed = started = first = -1f;
            error = ended = firstReady = false;
            sound.mute = true;
            // A replacement may be needed on the same frame the old decoder was queued for destruction.
            var decoder = new GameObject("MovieDecoder");
            decoder.transform.SetParent(transform, false);
            var v = video = decoder.AddComponent<VideoPlayer>();
            v.playOnAwake = false; v.isLooping = false; v.waitForFirstFrame = true;
            v.source = VideoSource.Url; v.url = new Uri(Path.Combine(folder, file)).AbsoluteUri;
            v.renderMode = VideoRenderMode.APIOnly;
            v.audioOutputMode = VideoAudioOutputMode.AudioSource;
            v.controlledAudioTrackCount = 1;
            v.EnableAudioTrack(0, true); v.SetTargetAudioSource(0, sound);
            v.errorReceived += Error;
            v.loopPointReached += End;
            v.frameReady += Frame;
            v.sendFrameReadyEvents = true;
            v.Prepare();
            Debug.Log($"[OpenZ Intro] preparing {file} at {Screen.width}x{Screen.height}");
        }

        // Do not tear down the native decoder inside a callback. Events from an old decoder cannot
        // change a replacement's state if an unsupported full-resolution stream falls back to HD.
        void Error(VideoPlayer v, string message) { if (v == video) error = true; }
        void End(VideoPlayer v) { if (v == video) ended = true; }
        void Frame(VideoPlayer v, long frame) { if (v == video && frame >= 0) firstReady = true; }

        static bool Skip()
        {
            var kb = Keyboard.current; var pad = Gamepad.current;
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) ||
                   (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) ||
                   (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
        }

        void Update()
        {
            // Catch components attached late, before the menu's first input or audio tick.
            HoldMenu();
            if (leaving)
            {
                // Consume the entire skip frame before the menu is allowed to see any new key-down event.
                if (Time.frameCount > leaveFrame) { Restore(); Destroy(gameObject); }
                return;
            }
            try
            {
                if (Skip()) { Finish("skip"); return; }
                if (paused && OzRecorderAudio.Active) OnApplicationFocus(true);
                if (!paused)
                {
                    if (!video) { Prepare(file); return; }
                    Tick(Time.unscaledTime);
                    if (proofMix != null && first >= 0f && !leaving)
                    {
                        AudioListener.GetOutputData(proofMix, 0);
                        foreach (float sample in proofMix) proofPeak = Mathf.Max(proofPeak, Mathf.Abs(sample));
                    }
                }
            }
            catch (Exception e) { Finish("playback error (" + e.GetType().Name + ")"); }
        }

        void Tick(float now)
        {
            if (error || !video) { Failed("decoder error"); return; }
            if (ended) { Finish("end"); return; }
            if (primed < 0f)
            {
                if (!video.isPrepared) { if (now - requested > PrepareLimit) Failed("prepare timeout"); return; }
                if (video.audioTrackCount == 0) { Failed("missing soundtrack"); return; }
                if (video.canSetTimeUpdateMode) video.timeUpdateMode = VideoTimeUpdateMode.DSPTime;
                if (video.canSetSkipOnDrop) video.skipOnDrop = true;
                primed = now;
                // Prime a single picture with the soundtrack stopped. No trial playback or restart.
                if (video.frame >= 0 && video.texture) firstReady = true;
                else if (!firstReady && video.canStep) video.StepForward();
            }
            if (started < 0f)
            {
                // Decoders without paused first-frame delivery start normally after a short bounded wait.
                if (!firstReady && video.canStep && now - primed < 0.2f) return;
                video.Play(); started = now;
            }
            if (first < 0f)
            {
                if (!firstReady || !video.texture)
                {
                    if (now - started > FirstFrameLimit) Failed("first picture timeout");
                    return;
                }
                video.sendFrameReadyEvents = false;
                image.texture = video.texture; image.enabled = true;
                sound.mute = false;
                first = now;
                pace.Begin(now, video.frame);
                Debug.Log($"[OpenZ Intro] {file}, {video.width}x{video.height} at {video.frameRate:0.0}, first picture after {(now - requested) * 1000f:0} ms");
                return;
            }
            var texture = video.texture;
            if (texture && image.texture != texture) image.texture = texture;
            pace.Tick(now, video.frame);
            if (video.frame >= 1125 && !video.isPlaying) { Finish("end"); return; }
            if (now - pace.Changed > StallLimit || now - first > Duration + 4f) Failed("playback stalled");
        }

        void OnApplicationFocus(bool focused)
        {
            bool shouldPause = !focused && !OzRecorderAudio.Active;
            if (leaving || !video || paused == shouldPause) return;
            paused = shouldPause;
            if (paused)
            {
                pauseAt = Time.unscaledTime;
                if (started >= 0f) video.Pause();
                return;
            }
            float elapsed = Time.unscaledTime - pauseAt;
            requested += elapsed;
            if (primed >= 0f) primed += elapsed;
            if (first >= 0f) { first += elapsed; pace.Resume(Time.unscaledTime); }
            if (started >= 0f) { started += elapsed; video.Play(); }
        }

        void Failed(string reason)
        {
            if (file == Full && Exists(Light))
            {
                RememberLight(reason);
                if (first < 0f) { ReleasePlayer(); Prepare(Light); return; }
            }
            Finish(reason);
        }

        void RememberLight(string reason)
        {
            if (!saveOutcome || PlayerPrefs.GetString(Remember, "") == gpu) return;
            PlayerPrefs.SetString(Remember, gpu);
            Debug.Log($"[OpenZ Intro] HD on this graphics device next launch ({reason})");
        }

        void Finish(string reason)
        {
            if (leaving) return;
            leaving = true; leaveFrame = Time.frameCount;
            if (hint) hint.gameObject.SetActive(false);
            ReleasePlayer();
            if (file == Full && pace.Slow) RememberLight("two slow playback intervals");
            string message = $"[OpenZ Intro] {file} {reason}, pictures {pace.Shown}, missed {pace.Missed}, longest hold {pace.Longest * 1000f:0} ms";
            if (proofMix != null) Debug.Log($"[OpenZ Intro] output peak {proofPeak:F6}");
            if (reason == "skip" || reason == "end") Debug.Log(message); else Debug.LogWarning(message);
        }

        void ReleasePlayer()
        {
            if (sound) { sound.mute = true; sound.Stop(); }
            if (image) { image.enabled = false; image.texture = null; }
            if (!video) return;
            var v = video; video = null;
            v.errorReceived -= Error; v.loopPointReached -= End; v.frameReady -= Frame;
            v.Stop(); Destroy(v.gameObject);
        }

        void Restore()
        {
            Cursor.visible = cursorWasVisible;
            OzIntro.Running = false;
            if (heldWarmup)
            {
                OzShaderWarm.MenuHold = priorWarmup;
                if (menuPerf) menuPerf.enabled = true;
                heldWarmup = false;
            }
            if (director) director.enabled = true;
            if (menu) menu.enabled = true;
            if (cameo) cameo.enabled = true;
            menu = null; director = null; cameo = null; menuPerf = null;
        }

        void OnDestroy()
        {
            if (!leaving) ReleasePlayer();
            if (menu || director || heldWarmup || OzIntro.Running) Restore();
        }

        // Count actual picture changes, not Update calls. Ignore interrupted samples after an alt-tab.
        internal sealed class Pacing
        {
            public float Changed, Longest;
            public int Shown, Missed;
            public bool Slow;
            int samples, strikes;
            long previous;
            float since;
            public void Begin(float now, long frame)
            {
                Shown = 1; previous = frame;
                Resume(now);
            }
            public void Resume(float now)
            {
                since = Changed = now; samples = strikes = 0;
            }
            public void Tick(float now, long frame)
            {
                Longest = Mathf.Max(Longest, now - Changed);
                if (frame >= 0 && frame != previous)
                {
                    if (previous >= 0 && frame > previous + 1) Missed += (int)(frame - previous - 1);
                    Changed = now;
                    previous = frame; samples++; Shown++;
                }
                if (now - since < 1.5f) return;
                strikes = samples < 25.5f * (now - since) ? strikes + 1 : 0;
                if (strikes >= 2) Slow = true;
                since = now; samples = 0;
            }
        }
    }
}

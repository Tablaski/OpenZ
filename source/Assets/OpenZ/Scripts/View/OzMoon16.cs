                                                                                                                                            
                                                                                                                                          
                                                                                                                                       
                                                                                                                                        
                                                                                                                                           
                                                                                  
                                                                                                                                      
                                                                                                                                           
                                                                                                                               
                                                               
                                                                                                                                        
                                                                                      
                                                                                                                                      
                                                                                                                                          
                                                                                                                                         
                                                                                                                                    
                                                                                                                           
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    [DefaultExecutionOrder(32100)]                                                                   // after DayNight (sun), the weathers, FlybySky (5000) and OzFpsView (31900: the eye's pose)
    public sealed class OzMoon16 : MonoBehaviour
    {
        /// <summary>The one switch (read every frame; false = no moon anywhere, exactly the game before this kit).</summary>
        public static bool On = true;
        /// <summary>The disc's diameter (deg; the real moon is 0.52: a game moon reads better a few times larger) and the quad's full
        /// width (deg) that holds the halo.</summary>
        public static float DiameterDeg = 2.4f, QuadDeg = 14.4f;
        /// <summary>The disc's light (linear, x the albedo map: highlands about 0.7 - 0.95, seas about 0.2 - 0.3) and the limb's lift.</summary>
        public static float Gain = 1.15f, LimbLift = 0.08f;
        public static Color Tint = new Color(0.93f, 0.95f, 1.0f);
        /// <summary>The halo (linear, additive): a tight ring at the limb and a wide faint glow; falls in disc radii.</summary>
        public static Color HaloTint = new Color(0.62f, 0.74f, 1.0f);
        public static float HaloTight = 0.16f, HaloTightRadii = 0.22f, HaloWide = 0.035f, HaloWideRadii = 1.6f;
        /// <summary>DayNight's clock (0 noon, 0.32 dusk, 0.42 blue hour, 0.49 moonrise, 0.56 - 0.80 night, 0.86 pre-dawn, 0.90 dawn): the moon
        /// eases in over In0 .. In1 and out over Out0 .. Out1 (the sun disc of the first-person view is gone by 0.41 and back from 0.885).</summary>
        public static float In0 = 0.45f, In1 = 0.52f, Out0 = 0.83f, Out1 = 0.885f;
        /// <summary>Weather: level 10's snowfall takes this share at full snow (the storm takes all of it at full storm); rain takes this share.</summary>
        public static float SnowDim = 0.55f, RainDim = 0.95f;
        /// <summary>NIGHT &amp; RAIN switched off during a night: the moon goes in this many seconds (the clock travels back to day in 4 s).</summary>
        public static float OptionFadeSeconds = 2f;
        /// <summary>Level 10: its northern lights drawn again over the disc (they pass in front of the moon).</summary>
        public static bool AuroraOver = true;

        /// <summary>Checks (look hook `get`): this frame's visibility (0..1), the moon's elevation and heading (deg; heading 0 = +z, the map's
        /// top, 90 = +x), frames drawn, the cameras drawn for last frame, and why nothing was drawn (empty when drawn).</summary>
        public static float VisibleNow, ClockK, WeatherK, ElevationDeg, HeadingDeg;
        public static int DrawFrames, CamerasLast;
        public static string Why = "not started";

        public static OzMoon16 I { get; private set; }

        static readonly int IdTex = Shader.PropertyToID("_MoonTex"), IdDir = Shader.PropertyToID("_OzMoonDir"), IdShape = Shader.PropertyToID("_OzMoonShape"),
            IdLight = Shader.PropertyToID("_OzMoonLight"), IdHalo = Shader.PropertyToID("_OzMoonHalo"), IdGlow = Shader.PropertyToID("_OzMoonGlow"),
            IdWx = Shader.PropertyToID("_OzL10Wx");
        public const string ShaderPath = "OpenZ/Sky/OzMoon16", ShaderName = "OpenZ/SkyMoon16", TexturePath = "OpenZ/Sky/oz_moon16";

        Material mat; Texture2D tex; Mesh quad; bool failed;
        DayNight dayNight; int sceneSeen = int.MinValue; string levelLogged; float option = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { I = null; VisibleNow = ClockK = WeatherK = 0f; DrawFrames = CamerasLast = 0; Why = "not started"; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I) return;
            var go = new GameObject("OzMoon16"); DontDestroyOnLoad(go); I = go.AddComponent<OzMoon16>();
        }

        void OnDestroy()
        {
            if (mat) Destroy(mat);
            if (quad) Destroy(quad);
            if (I == this) I = null;
        }

        /// <summary>The moon's share on the clock: 0 by day, 1 through the night, eased at both ends.</summary>
        public static float MoonUpK(float t)
        {
            t = Mathf.Repeat(t, 1f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(In0, In1, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Out0, Out1, t)));
        }

        /// <summary>The level's weather over the moon: 1 clear .. 0 hidden.</summary>
        public static float WeatherNow()
        {
            float k = 1f;
            if (OzWinter.HasWeather && OzL10Weather.I)
            {
                float snow = Mathf.Clamp01(Shader.GetGlobalVector(IdWx).y);                        // OzL10Weather.LateUpdate wrote it this frame
                k *= Mathf.Clamp01(1f - OzL10Weather.WCalm) * (1f - Mathf.Clamp01(SnowDim) * snow);   // the storm without its gusts (no flicker)
            }
            var city = OzWeather.I; if (city) k *= 1f - Mathf.Clamp01(RainDim) * Mathf.Clamp01(city.Rain);
            var jungle = OzJungleWeather.I; if (jungle) k *= 1f - Mathf.Clamp01(RainDim) * Mathf.Clamp01(jungle.Rain);
            return Mathf.Clamp01(k);
        }

        void LateUpdate()
        {
            VisibleNow = 0f; CamerasLast = 0;
            float dt = Time.captureFramerate > 0 ? 1f / Time.captureFramerate : Time.unscaledDeltaTime;
            option = Mathf.MoveTowards(option, OzWeather.Enabled ? 1f : 0f, dt / Mathf.Max(0.05f, OptionFadeSeconds));
            if (!On) { Why = "switch OzMoon16.On is false"; return; }
            var g = ZGame.I;
            if (!g || string.IsNullOrEmpty(g.level)) { Why = "no level"; return; }
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scene != sceneSeen)
            {                                                                                                                           
                sceneSeen = scene; dayNight = FindAnyObjectByType<DayNight>(); option = OzWeather.Enabled ? 1f : 0f;
            }
            else if (!dayNight && Time.frameCount % 30 == 0) dayNight = FindAnyObjectByType<DayNight>();                                                                                                                     
            Light sun = dayNight && dayNight.sun ? dayNight.sun : RenderSettings.sun;
            if (!dayNight || !sun) { Why = "no DayNight or no key light"; return; }

            float t = dayNight.timeOfDay;
            ClockK = MoonUpK(t); WeatherK = WeatherNow();
            float k = ClockK * WeatherK * option;
            Vector3 dir = -sun.transform.forward;
            ElevationDeg = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            HeadingDeg = Mathf.Repeat(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 360f);
            if (levelLogged != g.level) { levelLogged = g.level; Debug.Log($"[OpenZ] moon (kit sky16_moon): level {g.level}, disc {DiameterDeg:0.0} deg, night window {In0:0.000}-{In1:0.000} in, {Out0:0.000}-{Out1:0.000} out, clock now {t:0.000}"); }
            if (k <= 0.001f) { Why = ClockK <= 0.001f ? "day" : option <= 0.001f ? "NIGHT & RAIN off" : "weather hides it"; return; }                                                                                                 
            if (dir.y < -0.05f) { Why = "under the horizon"; return; }
            if (!Ready()) return;
            VisibleNow = k;

            var main = Camera.main;
            var fps = OzFpsView.On && OzFpsView.I ? OzFpsView.I.Cam : null;
            float far = float.MaxValue, near = 0f;
            if (main && main.isActiveAndEnabled) { far = Mathf.Min(far, main.farClipPlane); near = Mathf.Max(near, main.nearClipPlane); }
            if (fps && fps != main && fps.isActiveAndEnabled) { far = Mathf.Min(far, fps.farClipPlane); near = Mathf.Max(near, fps.nearClipPlane); }
            if (far == float.MaxValue) { Why = "no game camera"; return; }
            float D = Mathf.Max(0.5f * far, near * 20f + 1f);                                           // inside near .. far; the shader puts it on the far plane
            float R = Mathf.Max(0.05f, DiameterDeg) * 0.5f, half = Mathf.Max(QuadDeg * 0.5f, R * 1.5f);

            mat.SetVector(IdDir, new Vector4(dir.x, dir.y, dir.z, D));
            mat.SetVector(IdShape, new Vector4(Mathf.Tan(half * Mathf.Deg2Rad), half / R, LimbLift, AuroraOver ? 1f : 0f));
            mat.SetVector(IdLight, new Vector4(Tint.r * Gain, Tint.g * Gain, Tint.b * Gain, k));
            mat.SetVector(IdHalo, new Vector4(HaloTint.r, HaloTint.g, HaloTint.b, 0f));
            mat.SetVector(IdGlow, new Vector4(HaloTight, HaloTightRadii, HaloWide, HaloWideRadii));

            float size = 2f * D * Mathf.Tan(half * Mathf.Deg2Rad) * 2f + 10f;                            // generous: the eye may still move after this
            if (main && main.isActiveAndEnabled) Draw(main, dir, D, size);
            if (fps && fps != main && fps.isActiveAndEnabled) Draw(fps, dir, D, size);
            if (CamerasLast > 0) { DrawFrames++; Why = ""; }
        }

        void Draw(Camera cam, Vector3 dir, float D, float size)
        {
            var rp = new RenderParams(mat)
            {
                camera = cam, layer = 0, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
                worldBounds = new Bounds(cam.transform.position + dir * D, Vector3.one * size),
            };
            Graphics.RenderMesh(rp, quad, 0, Matrix4x4.identity);
            CamerasLast++;
        }

        bool Ready()
        {
            if (mat && quad) return true;
            if (failed) { Why = "shader or texture missing (logged once)"; return false; }
            var sh = Resources.Load<Shader>(ShaderPath); if (!sh) sh = Shader.Find(ShaderName);
            tex = Resources.Load<Texture2D>(TexturePath);
            if (!sh || !sh.isSupported || !tex)
            {
                failed = true; Why = "shader or texture missing (logged once)";
                Debug.LogWarning("[OpenZ] moon (kit sky16_moon): " + (!sh ? "shader Resources/" + ShaderPath + " missing" : !sh.isSupported ? "shader " + ShaderName + " not supported here" : "texture Resources/" + TexturePath + " missing") + ": no moon is drawn");
                return false;
            }
            mat = new Material(sh) { name = "OzMoon16_Run", hideFlags = HideFlags.DontSave };
            mat.SetTexture(IdTex, tex);
            quad = new Mesh { name = "OzMoon16Quad", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return true;
        }

                                                        
        public static string Status() =>
            $"OzMoon16: on {On}, visible {VisibleNow:0.00} (clock {ClockK:0.00}, weather {WeatherK:0.00}), elevation {ElevationDeg:0.0} deg, heading {HeadingDeg:0.0} deg, cameras {CamerasLast}, frames drawn {DrawFrames}{(string.IsNullOrEmpty(Why) ? "" : ", not drawn: " + Why)}";
    }
}

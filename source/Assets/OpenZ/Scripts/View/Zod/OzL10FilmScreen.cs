                                                                                                                
                                                                                                                                           
                                                                                                 
                                                                                                                                        
                                                                                                                               
                                                                                                                                      
                                                                                                                           
using UnityEngine;

namespace OpenZ
{
    public sealed class OzL10FilmScreen : MonoBehaviour
    {
        public static bool On = true;
        /// <summary>The lines' opacity at the screen edge and their share left in the middle; the vignette's opacity in the corners.</summary>
        public static float ScanAlpha = 0.13f, ScanCentre = 0.22f, VignetteAlpha = 0.24f;
        /// <summary>Seconds to come in at the film's start (0 = there from the film's first frame) and to go at the whoosh to the fort; a
        /// line pair's height on a 1080 screen (px). EndLead: the look starts to go this long before the cut into the crane to our fort
        /// (where the game fires the whoosh).</summary>
        public static float FadeIn = 0f, FadeOut = 0.9f, LinePx = 3f, EndLead = 0.10f;
                                                                                                  
        public static float Level; public static int Frames;

        static OzL10FilmScreen live; static int seenFrame = -100;
        Texture2D tex; int texH; float level;

        /// <summary>A film shot shows in this frame.</summary>
        public static void Seen()
        {
            if (!On || !Application.isPlaying) return;
            seenFrame = Time.frameCount;
            if (!live) { var go = new GameObject("OzL10FilmScreen") { hideFlags = HideFlags.DontSave }; live = go.AddComponent<OzL10FilmScreen>(); if (FadeIn <= 0f) { live.level = 1f; Level = 1f; } }
        }

        void Update()
        {
            bool on = On && Time.frameCount - seenFrame <= 2;
            float dt = Mathf.Min(Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime, 0.05f);   // a frame-locked take runs on its own step
            level = on && FadeIn <= 0f ? 1f : Mathf.MoveTowards(level, on ? 1f : 0f, dt / Mathf.Max(0.05f, on ? FadeIn : FadeOut));
            Level = level;
            if (!on && level <= 0f) { live = null; Destroy(gameObject); }
        }

        void OnDestroy() { if (tex) Destroy(tex); if (live == this) live = null; Level = 0f; }

        void Build(int h)
        {
            if (tex) Destroy(tex);
            const int W = 256; texH = h;
            tex = new Texture2D(W, h, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[W * h];
            int period = Mathf.Max(2, Mathf.RoundToInt(LinePx * h / 1080f)), dark = Mathf.Max(1, period / 3);
            for (int y = 0; y < h; y++)
            {
                float dy = (y + 0.5f) / h * 2f - 1f; bool line = y % period < dark;
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + 0.5f) / W * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.41421f;                                  // 0 the middle of the screen, 1 a corner
                    float ease = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.80f, r));           // the lines ease away toward the middle
                    float a = line ? ScanAlpha * Mathf.Lerp(ScanCentre, 1f, ease) : 0f;
                    float v = VignetteAlpha * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.0f, r));
                    a = 1f - (1f - a) * (1f - v);
                    px[y * W + x] = new Color32(0, 0, 0, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
                }
            }
            tex.SetPixels32(px); tex.Apply(false, false);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || level <= 0.001f) return;
            int h = Mathf.Clamp(Screen.height, 240, 4320);
            if (!tex || texH != h) Build(h);
            var c = GUI.color; GUI.depth = 50;
            GUI.color = new Color(1f, 1f, 1f, level);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), tex, ScaleMode.StretchToFill, true);
            GUI.color = c; Frames++;
        }
    }
}

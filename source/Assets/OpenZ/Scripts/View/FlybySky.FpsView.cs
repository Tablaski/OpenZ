                                                                                                                                           
                                                                                                                                               
                                                                                                                                             
                                                                                                                                               
                                                                                                                                              
                                                                                         
                                                                                                                                          
                                                                                                                                           
                                                                                   
                                                                                                                                              
                                                                                                       
                                                                                                                                              
                                                                                                                                            
                                                                                                                                               
                                                                                                      
using UnityEngine;

namespace OpenZ
{
    public sealed partial class FlybySky
    {
        /// <summary>Fade in when the view goes in (s, after the panorama is resident); the fade out is LateFadeSeconds as after every flyby.</summary>
        public static float FpsFadeSeconds = 0.4f;
        /// <summary>The disc's and the glow's strength in the view by day (the flybys' tuned low sun is 0.63).</summary>
        public static float FpsSunGain = 0.7f;
        /// <summary>DayNight's clock (0 noon, 0.3 golden sunset, 0.42 blue hour, 0.56 - 0.80 night, 0.9 dawn): the sun's disc eases in over
        /// DawnIn0 .. DawnIn1 and out over DuskOut0 .. DuskOut1 (the key light is the moon from the 0.49 key to the 0.86 key).</summary>
        public const float DawnIn0 = 0.885f, DawnIn1 = 0.905f, DuskOut0 = 0.37f, DuskOut1 = 0.41f;

        /// <summary>The sky is on for the first-person view this frame (LateUpdate; false whenever a flyby, a cine recording or ForceOn has it).</summary>
        public bool FpsMode { get; private set; }
        /// <summary>The view's sky is the plain gradient (a level with no painted sky).</summary>
        public bool PlainSky => plainTex && tex;
        /// <summary>Check: frames the view's sky was drawn (Drive in FpsMode).</summary>
        public static int FpsDrawFrames { get; private set; }
        bool plainTex;

        static bool FpsWanted(bool flying, bool cine) => OzFpsView.On && !flying && !cine && !ForceOn;

        /// <summary>The sun's share of the day on DayNight's clock: 1 by day, 0 at night, eased at dawn and dusk.</summary>
        public static float SunUpK(float t)
        {
            t = Mathf.Repeat(t, 1f);
            if (t >= DawnIn0) return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DawnIn0, DawnIn1, t));
            if (t <= DuskOut0) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DuskOut0, DuskOut1, t));
        }

        /// <summary>The view's sun: the key light's own direction (toward it), the flybys' default when a level has no sun.</summary>
        static Vector3 FpsSun(Light sun) => sun ? -sun.transform.forward : new Vector3(0.94f, 0.16f, -0.3f).normalized;

        /// <summary>The view's disc and glow strength: FpsSunGain by day, 0 at night and under the horizon.</summary>
        public static float FpsSunK(float t, float elevDeg) => FpsSunGain * SunUpK(t) * Mathf.Clamp01((elevDeg + 0.5f) / 3f);

        /// <summary>EnsureLoaded in FpsMode: a level with no usable painted sky gets the plain map (true: nothing else to load).</summary>
        bool FpsPlain(string lv)
        {
            if (!FpsMode) return false;
            var e = Entry(lv);
            if (e != null && !string.IsNullOrEmpty(e.textureHi) && failedLevel != lv) return false;
            if (tex && plainTex) return true;
            if (tex || req != null) Unload();
            var w = new Texture2D(8, 4, TextureFormat.RGBA32, false) { name = "OzFpsPlainSky", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[32]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            w.SetPixels32(px); w.Apply(false, true);
            tex = w; plainTex = true;
            Debug.Log("[OpenZ FlybySky] " + lv + ": first-person view: no painted sky (" + (e == null ? "no entry in " + JsonPath : "its panorama failed to load") + "): the gradient sky with the sun");
            return true;
        }

        /// <summary>What the view shows on a level: its painted sky or the gradient with the sun (README, check).</summary>
        public static string FpsSkyChoice(string level)
        {
            var e = Entry(level);
            if (e == null || string.IsNullOrEmpty(e.textureHi)) return level + ": no sky entry: the gradient sky (DayNight's horizon and sky colours) with the sun disc and glow";
            string own = OzDesert.Is(level) || level == "L17" ? "its own" : level == "L16" ? "its entry (the desert sunrise painting)" : "the desert sunrise painting (the flybys' rule for level 7)";
            return level + ": " + own + " painted sky " + e.textureHi + ", graded to DayNight's colours away from sunrise, with the sun disc and glow";
        }

        /// <summary>The resident map's size (MB; 0 when none): the panorama (or the plain map) the view's sky holds.</summary>
        public float ResidentMB => tex ? SizeMB(tex) : 0f;
    }
}

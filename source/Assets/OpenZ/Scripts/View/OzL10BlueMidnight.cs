                                                                                                                                          
                                                                                                                                          
                                                                             
                                                                                                                                             
                                                                                                                                              
                                                                                                                                               
                                                                                                                                            
                                                           
                                                                                                                                               
                                                                                                                                          
                                                                                                                                      
                                                                                                                                             
                                                                                                                                             
                                      
                                                                                                                                               
                                                                                            
                                                                                                                       
                                                                                                                                 
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public static class OzL10BlueMidnight
    {
        /// <summary>The kit's one switch (read when the level loads).</summary>
        public static bool On = true;
        /// <summary>The day clock at the start of a blue level 10 (0 noon, 0.32 dusk, 0.56-0.80 moonlit night, 0.90 dawn).</summary>
        public static float StartTod = 0.62f;
        /// <summary>Seconds of play after the start film (or after the level start, with no film) the sky is held clear.</summary>
        public static float ClearAfter = 45f;
        /// <summary>Checks (look hook 'get'): the clock the level got (-1 = this level did not start at midnight), the clock it had before
        /// (the sunrise), and the weather hold's state (0 none, 1 holding, 2 released).</summary>
        public static float AppliedTod = -1f, SunriseTodBefore = -1f;
        public static int HoldState;
        /// <summary>Game seconds (Time.time) the clear-sky hold was released at (-1 = not yet).</summary>
        public static float ReleasedAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot()
        {
            AppliedTod = -1f; SunriseTodBefore = -1f; HoldState = 0; ReleasedAt = -1f;
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
        }

        /// <summary>A blue level 10 with the night allowed (the switch, PLAY AS BLUE, the human blue, NIGHT &amp; RAIN on).</summary>
        public static bool Wanted(ZGame g, out string why)
        {
            why = null;
            if (!g || !OzWinter.Is(g.level)) { why = "not level 10"; return false; }
            if (!OzPlayBlue.Active || g.player != Team.Blue) { why = "red side"; return false; }
            if (!On) { why = "switch OzL10BlueMidnight.On off"; return false; }
            if (!OzWeather.Enabled) { why = "NIGHT & RAIN off"; return false; }
            return true;
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            var g = ZGame.I;
            if (!g || g.gameObject.scene != scene) return;                                 // a scene without a level (the menu, an additive part)
            AppliedTod = -1f; SunriseTodBefore = -1f; HoldState = 0; ReleasedAt = -1f;
            if (!OzWinter.Is(g.level) || !OzPlayBlue.Active || g.player != Team.Blue) return;   // red on level 10, every other level: as before, no line
            var dn = Object.FindFirstObjectByType<DayNight>();
            if (!Wanted(g, out var why) || !dn)
            {
                Debug.Log($"[OpenZ] level 10 blue: sunrise start as on every level (t {(dn ? dn.timeOfDay : DayNight.SunriseStart):F3}): {(dn ? why : "no day clock")}");
                return;
            }
            SunriseTodBefore = dn.timeOfDay;
            dn.timeOfDay = StartTod; DayNight.LevelStartTod = StartTod; AppliedTod = StartTod;
            if (!g.GetComponent<OzL10BlueMidnightHold>()) g.gameObject.AddComponent<OzL10BlueMidnightHold>();
            Debug.Log($"[OpenZ] level 10 blue: midnight start (clock t {StartTod:F3}, was the sunrise {SunriseTodBefore:F3}; full night until 0.840, dawn 0.900); "
                      + $"the sky held clear with the northern lights through the start film and {ClearAfter:0} s of play{(OzL10Weather.On ? "" : " (level 10 weather off: nothing to hold)")}, then the level's own weather");
        }
    }

    /// <summary>
    /// The clear-sky hold of a blue level 10 midnight start (added by OzL10BlueMidnight on ZGame's object). Every frame until it ends:
    /// OzL10Weather.Force(calm, no snowfall) for the seconds left, eased (never a jump). It ends ClearAfter s after the last frame of the start
    /// film (ZodFlyover.Live active) or after the level start when no film flies; then the weather's own schedule takes over where it stands
    /// and eases in (snowfall over 20 s). View only; no allocation per frame.
    /// </summary>
    public sealed class OzL10BlueMidnightHold : MonoBehaviour
    {
        float holdUntil = -1f, born; bool begun;

        void Start() { born = Time.unscaledTime; }

        void Update()
        {
            var w = OzL10Weather.I;
            if (!w)
            {
                if (Time.unscaledTime - born > 60f) { OzL10BlueMidnight.HoldState = 2; Destroy(this); }   // level 10 weather off: nothing to hold
                return;
            }
            bool film = ZodFlyover.Live != null && ZodFlyover.Live.Active;
            if (!begun || film) holdUntil = Mathf.Max(holdUntil, Time.time + OzL10BlueMidnight.ClearAfter);
            begun = true;
            float left = holdUntil - Time.time;
            if (left <= 0f)
            {
                OzL10BlueMidnight.HoldState = 2; OzL10BlueMidnight.ReleasedAt = Time.time;
                var dn = FindFirstObjectByType<DayNight>();
                Debug.Log($"[OpenZ] level 10 blue: clear-sky hold released at clock t {(dn ? dn.timeOfDay : -1f):F3}; the level's weather schedule goes on");
                Destroy(this);
                return;
            }
            OzL10BlueMidnight.HoldState = 1;
            OzL10Weather.Force(0f, 0f, left, false);
        }
    }
}

using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit audio16_ui_volume (GitHub issue 14, a player's idea): an INTERFACE volume row in OPTIONS > MAIN beside MUSIC, EFFECTS,
    /// ANNOUNCER and ROBOT VOICES, in the main menu and in the pause menu. It is the same slider as the others (0 to 100 %, 0 = off),
    /// saved in PlayerPrefs oz_vol_ui, default 100 % = the interface's loudness of 1.5 exactly (the "UI" bus of the sound table at its own
    /// level, no offset). It sets AudioDirector's "UI" bus through OzAudio.Set("UI", v), like the other sliders: at the start
    /// (AudioDirector.ApplyUserVolumes, the pause menu's ApplySaved) and live while it is dragged.
    /// The "UI" bus carries every interface sound of the sound table (81 events: HUD and menu clicks, hover, tabs, toggles, slider ticks,
    /// toasts, messages, order confirmations, alerts, the briefing papers). Two sounds that play outside the bus follow the row too:
    /// the main menu's fallback clicks (no audio director, OpenZMainMenu.Sfx) and the intro's skip click (OzIntroPlayer.HandleSkip).
    /// Switch: On (default true). Off = 1.5's code paths exactly (four sliders in the old places, no UI bus offset, the old fallbacks).
    /// </summary>
    public static class OzUiVolume
    {
        /// <summary>The kit's switch: true = the INTERFACE row and its volume; false = 1.5 exactly.</summary>
        public static bool On = true;
        public const string Pref = "oz_vol_ui";
        /// <summary>100 %: the UI bus at the sound table's own level, the loudness of 1.5.</summary>
        public const float Default = 1f;
        public const string Label = "INTERFACE";
        public const string Bus = "UI";
        public const string Tip = "INTERFACE VOLUME|Volume of the interface sounds: button clicks, menu and message sounds.|";

        /// <summary>The saved slider position, 0 .. 1.</summary>
        public static float Value => Mathf.Clamp01(PlayerPrefs.GetFloat(Pref, Default));

        /// <summary>Linear gain for a sound that plays outside the UI bus (OzAudio.Apply turns v into 20 log10 v dB on the bus, the
        /// same curve; 0 = off).</summary>
        public static float Gain => Value <= 0.001f ? 0f : Value;

        /// <summary>The saved value onto the UI bus (AudioDirector.ApplyUserVolumes at every director start). One log line per change
        /// of the value (Player.log proof).</summary>
        public static void ApplySaved()
        {
            if (!On) return;
            float v = Value;
            OzAudio.Set(Bus, v);
            if (Mathf.Abs(v - lastLogged) > 0.0005f)
            {
                lastLogged = v;
                Debug.Log($"[OpenZ Audio] interface volume {Mathf.RoundToInt(v * 100)} % ({Pref}{(PlayerPrefs.HasKey(Pref) ? "" : ", default")}) on the UI bus: "
                          + (v <= 0.001f ? "off (-80 dB)" : $"{20f * Mathf.Log10(v):+0.0;-0.0;0.0} dB"));
            }
        }
        static float lastLogged = -1f;

        // ---- the slider rows of OPTIONS > MAIN (both menus): with the row, three rows a little closer, so the third ends above MAIN's
        //      first toggle row (OzLayout.OptToggleY0 + OptTabShift = 328 in the panel; the page itself sits OptTabShift lower)
        /// <summary>Row 0 label y on the MAIN page with the row (1.5: OzLayout.OptSliderY0 = 166).</summary>
        public const float RowY0 = 162f;
        /// <summary>Row step with the row (1.5: OzLayout.OptSliderStep = 72): rows at 162 / 207 / 252, the third row's track ends at
        /// 280 (308 in the panel), its hot area at 292 (320 in the panel), above the first toggle row at 328.</summary>
        public const float RowStep = 45f;

        /// <summary>The y of a slider row's label on the MAIN page: 1.5's places when the switch is off.</summary>
        public static float SliderY(int row) => On ? RowY0 + RowStep * row : OzLayout.OptSliderY0 + OzLayout.OptSliderStep * row;

        /// <summary>OpenZMainMenu.Sfx without an audio director: the interface volume (switch off: 1.5's EFFECTS scale).</summary>
        public static float MenuFallbackGain(float effectsLin) => On ? Gain : effectsLin;
    }
}

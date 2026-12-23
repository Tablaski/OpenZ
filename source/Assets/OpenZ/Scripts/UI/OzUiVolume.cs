using UnityEngine;

namespace OpenZ
{
    /// <summary>OpenZ 1.6's independent volume for interface sounds.</summary>
    public static class OzUiVolume
    {
        public const string Pref = "oz_vol_ui";
        public const string Bus = "UI";
        public const string Label = "INTERFACE";
        public const string Tip = "INTERFACE VOLUME|Volume of button clicks, menu and message sounds.|";

        public static float Saved => Mathf.Clamp01(PlayerPrefs.GetFloat(Pref, 1f));

        public static float SliderY(int row) => OzLayout.OptSliderY0 + 44f * row;
    }
}

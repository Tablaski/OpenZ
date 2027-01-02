using UnityEngine;

namespace OpenZ
{
    /// <summary>Visual scale of sector flags. Both GAME rows stop at the ends, like VEHICLE SIZE.</summary>
    public static class OzFlagSizeOption
    {
        public const string Label = "FLAG SIZE", Pref = "oz_flag_size";
        public const string Tip = "FLAG SIZE|Change how large sector flags appear on the map. The capture area stays the same. Fort flags keep their size. Default 1×.|";
        public const int DefaultPercent = 100;
        static readonly int[] sizes = { 75, 85, DefaultPercent, 125, 150, 175, 200, 250, 300 };
        static readonly string[] names = { "0.75×", "0.85×", "1×", "1.25×", "1.5×", "1.75×", "2×", "2.5×", "3×" };

        static int Index(int p)
        {
            int i = System.Array.IndexOf(sizes, p);
            return i < 0 ? System.Array.IndexOf(sizes, DefaultPercent) : i;
        }
        public static int Valid(int p) => sizes[Index(p)];
        // OpenZ stores a percentage. Early VK builds stored an integer multiplier
        // in the same slot, then switched to a separate floating-point key.
        internal static int ReadScale(int stored, float previous)
        {
            if (System.Array.IndexOf(sizes, stored) >= 0) return stored;
            if (previous <= 0f) previous = stored >= 1 && stored <= 4 ? stored : 1f;
            return Valid(Mathf.Min(sizes[sizes.Length - 1], Mathf.RoundToInt(previous * 100f)));
        }
        public static int Saved => ReadScale(PlayerPrefs.GetInt(Pref, 0), PlayerPrefs.GetFloat("oz_vk_flag_scale", 0f));
        public static string Name => names[Index(Saved)];
        public static void Step(int dir)
        {
            int old = Index(Saved);
            int next = Mathf.Clamp(old + System.Math.Sign(dir), 0, sizes.Length - 1);
            if (next == old) return;
            PlayerPrefs.SetInt(Pref, sizes[next]);
            PlayerPrefs.Save();
            if (FlagView.I) FlagView.I.SetSectorSize(sizes[next]);
        }
    }
}

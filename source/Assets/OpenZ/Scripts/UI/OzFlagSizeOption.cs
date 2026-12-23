using UnityEngine;

namespace OpenZ
{
    /// <summary>Visual scale of sector flags. Both GAME rows stop at the ends, like VEHICLE SIZE.</summary>
    public static class OzFlagSizeOption
    {
        public const string Label = "FLAG SIZE", Pref = "oz_flag_size";
        public const string Tip = "FLAG SIZE|Change how large sector flags appear on the map. The capture area stays the same. Fort flags keep their size. Default 1×.|";
        public const int DefaultPercent = 100;
        static readonly int[] sizes = { 75, 85, DefaultPercent, 125, 150, 175, 200, 250 };
        static readonly string[] names = { "0.75×", "0.85×", "1×", "1.25×", "1.5×", "1.75×", "2×", "2.5×" };

        static int Index(int p)
        {
            int i = System.Array.IndexOf(sizes, p);
            return i < 0 ? System.Array.IndexOf(sizes, DefaultPercent) : i;
        }
        public static int Valid(int p) => sizes[Index(p)];
        public static int Saved => Valid(PlayerPrefs.GetInt(Pref, DefaultPercent));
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

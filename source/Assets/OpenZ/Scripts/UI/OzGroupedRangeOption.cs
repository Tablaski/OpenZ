using UnityEngine;

namespace OpenZ
{
    public static class OzGroupedRangeOption
    {
        public const string Label = "GROUPED RANGE", Pref = "oz_grouped_range";
        public const string Tip = "GROUPED RANGE|Show one range outline for the selected units on each team. Gun ranges have their own outlines.|";

        static bool? cached;
        public static bool On
        {
            get => cached ??= PlayerPrefs.GetInt(Pref, 1) == 1;
            set
            {
                cached = value;
                PlayerPrefs.SetInt(Pref, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => cached = null;
    }
}

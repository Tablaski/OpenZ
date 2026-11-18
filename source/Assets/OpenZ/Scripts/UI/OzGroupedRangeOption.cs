using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit ui16_grouped_range: OPTIONS > GAME > GROUPED RANGE, an ON / OFF row directly under RANGE RINGS ON SELECTED UNITS, saved as
    /// oz_grouped_range (default ON = 1), live, in the main menu and the pause menu.
    ///  * ON (default): the range rings of all the selected units of one team join into one outline round the group, whatever their type or
    ///    range (View/AttackRangeRings.GroupedRange.cs, View/OzRingUnion.cs). A gun's ring keeps its own rule (it joins only rings of its own
    ///    gun type, with its blind sectors and grey dots as before); the gun being placed keeps its own ring; one ring alone is the ring as before.
    ///  * OFF: every ring is drawn exactly as before this row existed (only rings of the same unit type hide each other's dots, through the
    ///    old per-dot test AttackRangeRings.Covered).
    /// Only the drawing changes, never the rules (no Sim file reads this).
    /// </summary>
    public static class OzGroupedRangeOption
    {
        public const string Label = "GROUPED RANGE", Pref = "oz_grouped_range";
        public const string Tip = "GROUPED RANGE|On (default): a selected group shows one range outline round all its units. Off: each unit type shows its own rings, as before. Guns always keep their own rings.|";

        static int cached = -1;                                                                              // read every frame by the rings: PlayerPrefs once

        /// <summary>ON (oz_grouped_range 1, the default, also when nothing is saved); OFF (0, also any other saved value).</summary>
        public static bool On
        {
            get { if (cached < 0) cached = PlayerPrefs.GetInt(Pref, 1) == 1 ? 1 : 0; return cached == 1; }
            set
            {
                cached = value ? 1 : 0; PlayerPrefs.SetInt(Pref, cached); PlayerPrefs.Save();
                Debug.Log($"[OpenZ Options] grouped range: {(value ? "ON (one outline round a selected group)" : "OFF (each unit type's rings as before)")} ({Pref} {cached}, saved, live)");
            }
        }

        /// <summary>The check's hook: forget the cached value, so the next read is the saved one again.</summary>
        public static void Reload() => cached = -1;
    }
}

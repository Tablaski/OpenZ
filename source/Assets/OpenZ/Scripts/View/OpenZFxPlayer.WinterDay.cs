// OpenZ (GPL-3.0)
// Circled a snow-capped wall block; his "centre map flashing" of 30 Nov).
// MEASURED in Play (standing take at the centre wall by clear day, a light logger every frame): the one-frame white glare is the BLAST
// LIGHT of OpenZFxPlayer (the LEG blast's pooled point light, OpenZFxPlayer.cs at the AddLight after "float life = hero ?"): intensity up
// to 116 in its white-hot first 60 ms (OpenZFxCatalog.WhiteHotGain, near-white colour), range many metres, at every rocket / shell burst
// on or beside the wall blocks. On the snow level by day it lights the white snow caps and the snow round them far over the bloom
// threshold: a big white blob for a frame, again at every burst (the fighting at the wall gap: periodic, and it stops when the blocks
// are gone and nobody shoots there any more).
// CURE: on the winter level by clear or stormy DAY the blast light has no white-hot start and WinterDayBlastPower of its intensity; it
// keeps its orange colour, range and life, so the burst still lights its place. Night (NightGrade weight over a third) and every other
// level exactly as before. Switch WinterDayBlastSoft (false = as before).
using UnityEngine;

namespace OpenZ
{
    public partial class OpenZFxPlayer
    {
        /// <summary>Kit l10_polish_life (DAY 2 Dec). LIVE.</summary>
        public static bool WinterDayBlastSoft = false;   // FLASH ROUND 2 (2 Dec): OFF = the blasts exactly as accepted (the owner never asked for weaker blasts; his flash was a NaN pixel, see OzL10StopNaN.cs)
        /// <summary>Share of the blast light's intensity kept on the snow level by full day. LIVE.</summary>
        public static float WinterDayBlastPower = 0.35f;
        /// <summary>Share of the blast's ADDITIVE glow clouds (leg_cloud, 3-4 big orange billboards) kept on the snow level by full day:
        /// added onto white snow they saturate to a white blob that blooms (bisected in Play: legGlow off = no white spike). LIVE.</summary>
        public static float WinterDayCloudGain = 0.3f;
        /// <summary>Share of the M12 GROUND LIGHT (GroundLight: an additive warm Gaussian disc on the ground at every blast and shot) kept
        /// switches off the round white glare over his circled block is gone; it is this disc added onto the white snow cap. LIVE.</summary>
        public static float WinterDayGroundGain = 0.3f;

        /// <summary>0 = as before; 1 = full day on the snow level (no white-hot start, WinterDayBlastPower of the intensity).</summary>
        static float WinterDayBlastK()
        {
            if (!WinterDayBlastSoft || !ZGame.I || !OzWinter.Is(ZGame.I.level)) return 0f;
            return Mathf.Clamp01(1f - NightGrade.NightK * 3f);
        }
    }
}

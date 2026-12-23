                                                                                                                                               
// The shot table, the event seconds (voice clock) and the map spots of the baked flight Resources/OpenZ/L10Cut/l10_flight.json.
using UnityEngine;

namespace OpenZ
{
    public static class OzL10RedoData
    {
        public static readonly string[] Shots = { "r_open", "r_cans", "r_pullup", "r_penguins", "r_rock", "slow_orbit", "red_home" };
        public static readonly float[] ShotStarts = { -0.9f, 2.87f, 5.73f, 7.54f, 10.03f, 14.1f, 20.41f };
        public static readonly float[] ShotEnds = { 2.87f, 5.73f, 7.54f, 10.03f, 14.1f, 20.41f, 21.71f };
        public const float Gust1 = 1.9f, Gust2 = 4.89f, Can1 = 3.3f, Can2 = 3.65f, Yank = 6.95f, Can3 = 7.17f, Crest = 7.3f, Pass = 8.735f, Rock = 11.923f, LegsOut = 11.953f, LegsDown = 12.353f, Touch = 12.332f, Belly = 12.435f, LegGives = 12.44f, Touch2 = 12.757f, Stop = 13.603f;
        public static readonly Vector3 Boulder = new Vector3(102.676f, 0f, -196.02f), LensPenguins = new Vector3(62.4f, 0.5f, -141.4f), LensRock = new Vector3(97.273f, 0.6f, -206.979f);
        public const float BoulderTop = 2.244f, WallTopAssumed = 5f, PenTopAssumed = 1f, BellyLowAssumed = 0.6f, PassClear = 1.3f, RestHeading = 157.88f;
    }
}

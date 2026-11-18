// OpenZ (GPL-3.0) - version 1.6 task 1, kit perf16_simfast: the switch of the bit-for-bit faster rule tick (Sim/ZWorld.OzFastTick.cs).
// Default: see Default below. Test player only: -ozsimfast 0|1; -ozperfold = off. One boot line says the state.
using System;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public static class OzSimFastArgs
    {
        /// <summary>The switch's value at every start (the rules file itself never reads a setting).</summary>
        public const bool Default = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            bool on = Default;
            if (!OzRelease.IsRelease)
            {
                try
                {
                    var a = Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length; i++)
                    {
                        if (string.Equals(a[i], "-ozperfold", StringComparison.OrdinalIgnoreCase)) on = false;
                        if (string.Equals(a[i], "-ozsimfast", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) on = a[i + 1].Trim() != "0";
                    }
                }
                catch { }
            }
            ZWorld.OzFastTick = on;
            Debug.Log("[OpenZ Perf] fast rule tick " + (on ? "on (bit for bit: the same match)" : "off (as 1.5)"));
        }
    }
}

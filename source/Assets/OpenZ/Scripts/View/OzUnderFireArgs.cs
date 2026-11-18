// OpenZ (GPL-3.0) - version 1.6, kit rules16_underfire_sprint (tracker N97): the switch of the rule "fast robots hurry for a moment under
// fire" (Sim/ZObject.UnderFireSprint.cs). Default: on. Test player only: -ozunderfire 0|1 (a release exe ignores it). View/ZGame.cs sets the
// rules' switch at every start from Wanted, off in 'Zod exact'. One boot line says the state. Nothing here is read by the rules during a match.
using System;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public static class OzUnderFireArgs
    {
        /// <summary>The switch's value at every start (the rules file itself never reads a setting).</summary>
        public const bool Default = true;
        /// <summary>What this run wants (Default, or the test player's -ozunderfire); ZGame applies it at every start.</summary>
        public static bool Wanted = Default;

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
                        if (string.Equals(a[i], "-ozunderfire", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) on = a[i + 1].Trim() != "0";
                }
                catch { }
            }
            Wanted = on; ZWorld.UnderFireSprint = on;
            Debug.Log("[OpenZ] under-fire hurry of grunts, lasers and snipers (N97): " + (on ? "on (x" + (ZWorld.UnderFireSprintPct / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ", 2 s pool)" : "off (as before)"));
        }
    }
}

                                                                                                                                          
                                                                                                                                             
                                                                                                                                                
using System;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public static class OzUnderFireArgs
    {
        /// <summary>The switch's value at every start (the rules file itself never reads a setting).</summary>
        public const bool Default = true;
                                                                                                                                 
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

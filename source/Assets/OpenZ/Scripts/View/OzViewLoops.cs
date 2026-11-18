// OpenZ (GPL-3.0) - version 1.6 task 1 (deep optimisation), kit perf16_viewloops (handout C10; the ideas come from a player who
// analysed the code): four per-frame loop cuts of the view that pay off with many units (the coming 4-player matches, about 280 units).
// Each cut draws the same picture as before; false = the 1.5 code path exactly.
// Test builds only: -ozviewloops 0|1 sets all four; -ozperfold = all off.
using System;
using UnityEngine;

namespace OpenZ
{
    public static class OzViewLoops
    {
        /// <summary>PlayerInput.Cam: the RtsCamera's Camera component kept instead of GetComponent on every read (many reads per hover pass).</summary>
        public static bool CamCache = true;
        /// <summary>UnitView.Sync: the drawn position and rotation written in one SetPositionAndRotation call (same values).</summary>
        public static bool SetPosRot = true;
        /// <summary>OpenZMinimap: the unit dots walk ZWorld.UnitObjects (the units of Objects, same order) instead of every object.</summary>
        public static bool MinimapUnits = true;
        /// <summary>UnitView.SolveSeparation: a grid of cells instead of every pair when at least SepGridMin views are live; each view's
        /// candidates are sorted by index, so every push is summed in exactly the old order (bit-identical). Under SepGridMin the pair
        /// loop is the faster one (measured in the sister game: the grid loses at 120 to 480 views with 4 m cells, wins from 200 with
        /// cells of the touch distance).</summary>
        public static bool SepGrid = true;
        public static int SepGridMin = 200;
        /// <summary>Count of frames the separation grid solved (status / proof).</summary>
        public static int SepGridFrames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            CamCache = SetPosRot = MinimapUnits = SepGrid = true; SepGridFrames = 0;
            if (!OzRelease.IsRelease)
            {
                try
                {
                    var a = Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length; i++)
                    {
                        bool old = string.Equals(a[i], "-ozperfold", StringComparison.OrdinalIgnoreCase);
                        if (old || (string.Equals(a[i], "-ozviewloops", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length))
                        { bool on = !old && a[i + 1].Trim() != "0"; CamCache = SetPosRot = MinimapUnits = SepGrid = on; }
                    }
                }
                catch { }
            }
            Debug.Log("[OpenZ Perf] view loops " + (SepGrid ? "on" : "OFF (as 1.5)") + " (camera kept, one position-and-rotation write, minimap unit list, spacing grid from " + SepGridMin + " units)");
        }
    }
}

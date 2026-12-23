                                                                                                                                
                                                                                                                                        
                                                                                
                                                                          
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
                                                                                                                                         
                                                                                       
                                                                                                        
        public static bool SepGrid = true;
        public static int SepGridMin = 32;
                                                                                           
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

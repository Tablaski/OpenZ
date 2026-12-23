// OpenZ (GPL-3.0) - 1.6, kit fx16_gun_head_solid_fix3 (tracker N93 round 4: heads removed while on screen with the free / first-person camera).
// View only: nothing under Scripts/Sim.
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                                  
                                                                                                                                            
                                                                                                                                     
                                                                                                 
                                                                                                                                                  
                                                                                                                                       
                                                                                                                                       
                                                                                                                              
                                                                                                                                                    
                  
    public static partial class WreckSinkGate
    {
        public static bool AllViewCameras = true, CapBySize = false;                                                                                                      
        static readonly List<Camera> viewCams = new List<Camera>(4);
        static readonly Dictionary<int, float> groupSize = new Dictionary<int, float>();
        static Camera[] camBuf = new Camera[8];

        /// <summary>The cameras that draw the game view now (see the class notes); Camera.main alone when AllViewCameras is off.</summary>
        public static List<Camera> ViewCameras()
        {
            viewCams.Clear();
            if (!AllViewCameras) { var m = Camera.main; if (m) viewCams.Add(m); return viewCams; }
            int n = Camera.allCamerasCount;
            if (camBuf.Length < n) camBuf = new Camera[Mathf.NextPowerOfTwo(n)];
            n = Camera.GetAllCameras(camBuf);
            for (int i = 0; i < n; i++)
            {
                var c = camBuf[i];
                if (!c || !c.isActiveAndEnabled || c.targetTexture || c.cameraType != CameraType.Game) continue;
                viewCams.Add(c);
            }
            return viewCams;
        }

        /// <summary>Seen by one of the cameras (whose culling mask draws `layer`).</summary>
        public static bool SeenByAny(List<Camera> cams, Vector3 at, float radius, int layer)
        {
            foreach (var c in cams) if (c && (layer < 0 || (c.cullingMask & (1 << layer)) != 0) && Seen(c, at, radius)) return true;
            return false;
        }

        /// <summary>The same with the cameras of this moment.</summary>
        public static bool SeenByAny(Vector3 at, float radius, int layer) => SeenByAny(ViewCameras(), at, radius, layer);

        static bool SeenByAny(List<Camera> cams, Ticket h) => SeenByAny(cams, h.at, h.radius, h.owner ? h.owner.layer : -1);

        /// <summary>The names of the game-view cameras now (the log).</summary>
        public static string CameraNames()
        {
            var cams = ViewCameras(); if (cams.Count == 0) return "none";
            var s = new System.Text.StringBuilder();
            foreach (var c in cams) { if (s.Length > 0) s.Append(", "); s.Append(c.name); if (c == Camera.main) s.Append(" (main)"); }
            return s.ToString();
        }

        /// <summary>CapBySize: the groups in `order` sorted by their largest size on screen (any camera), smallest first.</summary>
        static void SortGroupsBySize(List<Camera> cams)
        {
            groupSize.Clear();
            foreach (var h in held)
            {
                if (h.release) continue;
                float best = 0f;
                foreach (var c in cams)
                {
                    if (!c) continue;
                    float z = Vector3.Dot(h.at - c.transform.position, c.transform.forward);
                    float H = c.orthographic ? 2f * c.orthographicSize : 2f * Mathf.Max(0.1f, z) * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    best = Mathf.Max(best, h.radius / Mathf.Max(1e-3f, H));
                }
                groupSize[h.group] = groupSize.TryGetValue(h.group, out float g0) ? Mathf.Max(g0, best) : best;
            }
            order.Sort((a, b) => (groupSize.TryGetValue(a, out float sa) ? sa : 0f).CompareTo(groupSize.TryGetValue(b, out float sb) ? sb : 0f));
        }
    }
}

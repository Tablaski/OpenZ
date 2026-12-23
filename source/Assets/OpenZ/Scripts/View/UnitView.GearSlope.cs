using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                  
                                                    
                                                                                                                                    
                                                                                                                                            
                                                                                                                                                 
                                                                                                                                            
                                                                                                                                            
                           
                                                                                                                                              
                                                                                                                                                 
                                                                                                                                             
                                                                                                                                              
                                                                 
                  
    public static class TrackGroundSlope
    {
        /// <summary>N8: a continuous slope keeps its own ground under a belt station (on).</summary>
        public static bool On = true;
        /// <summary>N8: the probes' spacing (m) and the largest step between two probes that is still a slope (m: about 52 deg).</summary>
        public static float SlopeProbeM = 0.35f, SlopeStepM = 0.45f;
                                                                                                                                      
        public static int Kept;
    }

    public partial class UnitView
    {
        /// <summary>The ground from the tank's centre (p0, its ground gc) to the station w (x, z) runs as one continuous slope: no step between two
        /// probes SlopeProbeM apart rises or falls more than SlopeStepM (a bank, not a deck edge or a wall).</summary>
        bool GearSlopeRun(Vector3 p0, Vector3 w, float gc)
        {
            if (!TrackGroundSlope.On || game == null) return false;
            float dx = w.x - p0.x, dz = w.z - p0.z, len = Mathf.Sqrt(dx * dx + dz * dz);
            int n = Mathf.Clamp(Mathf.CeilToInt(len / Mathf.Max(0.05f, TrackGroundSlope.SlopeProbeM)), 1, 40);
            float prev = gc;
            for (int k = 1; k <= n; k++)
            {
                float t = (float)k / n;
                float h = game.GroundY(p0.x + dx * t, p0.z + dz * t);
                if (Mathf.Abs(h - prev) > TrackGroundSlope.SlopeStepM) return false;                     // a jump: a deck edge, a wall, a cliff
                prev = h;
            }
            TrackGroundSlope.Kept++;
            return true;
        }
    }
}

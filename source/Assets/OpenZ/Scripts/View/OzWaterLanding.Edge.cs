                                                                                                                                               
                                                            
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                                
                                                                                                                               
                                                                                                                                             
                                                                                                                                               
                                                                                                                                              
                                                                                                                                             
                                                                                               
                  
    public sealed partial class OzWaterLanding
    {
                                                                          
        public static bool EdgeOn = true;
        /// <summary>Points of the footprint that must be over open water.</summary>
        public static int EdgeWetMin = 3;
                                                                                             
        public static int EdgeEntries { get; private set; }

        static readonly Vector2[] edgePts = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), new Vector2(0f, 1f), new Vector2(-1f, 0f), new Vector2(1f, 0f) };

        /// <summary>Enter, when its middle and its pivot are dry: enough of its footprint over open water? over = the middle of the wet points,
        /// wy = their water.</summary>
        static bool EdgeWater(Bounds b, out Vector3 over, out float wy)
        {
            over = b.center; wy = 0f;
            if (!EdgeOn || !ZGame.I) return false;
            Vector3 sum = Vector3.zero; float wsum = 0f; int wet = 0;
            for (int k = 0; k < edgePts.Length; k++)
            {
                var q = new Vector3(b.center.x + edgePts[k].x * b.extents.x * 0.85f, b.min.y, b.center.z + edgePts[k].y * b.extents.z * 0.85f);
                if (!OpenWaterAt(q, out float w)) continue;
                if (OzLava.SurfaceAt(q, out _)) return false;                                       // lava: its own melt rule
                sum += q; wsum += w; wet++;
            }
            if (wet < EdgeWetMin) return false;
            over = sum / wet; wy = wsum / wet; EdgeEntries++;
            return true;
        }

        /// <summary>The box the rule takes the piece in with: its own size, its middle over the water (the splash, the rings and the room it
        /// needs are measured from there).</summary>
        static Bounds EdgeBox(Bounds b, Vector3 over) => new Bounds(new Vector3(over.x, b.center.y, over.z), b.size);
    }
}

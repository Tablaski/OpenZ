using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                  
                                                                                                                                          
                                                                                                                                           
                                                                                                                                         
                                                                                                                                      
                                                                                                                      
                                                                                                        
                  
    public static class OzL10IceWalk
    {
        public static bool On = true;
        /// <summary>Robots whose feet were below the ice top are lifted onto it (0 = none needed: the walk surface is the ice top).</summary>
        public static bool LiftRobots = true;
                                                                                                                                     
        public static int RobotFrames, Lifted, VehicleSamples, IceSteps;
        public static float LastLift;

        /// <summary>The map tile under world p (tile tx covers x 2tx..2tx+2, ty covers z -2ty-2..-2ty).</summary>
        static void Tile(Vector3 p, out int tx, out int ty) { tx = Mathf.FloorToInt(p.x * 0.5f); ty = Mathf.FloorToInt(-p.z * 0.5f); }

        /// <summary>True: p is over level 10 ice that holds (see the class notes).</summary>
        public static bool Solid(Vector3 p)
        {
            if (!On) return false;
            Tile(p, out int tx, out int ty);
            return Holds(tx, ty, p, true);
        }

        /// <summary>The same for a whole tile (a broken slab's tile counts as open while its hole is open).</summary>
        public static bool SolidTile(int tx, int ty) => On && Holds(tx, ty, Vector3.zero, false);

        static bool Holds(int tx, int ty, Vector3 p, bool exact)
        {
            var g = ZGame.I; if (!g || g.World == null) return false;
            var w = g.World; var m = w.Map; if (m == null || !m.HasIce) return false;
            int k = m.IceKind(tx, ty);
            if (k == 2) return true;
            if (k != 3) return false;
            int si = w.IceSlabIndex(tx, ty);
            if (si < 0 || si >= w.IceSlabs.Count) return true;                     // rule DV213 off: the crossings are ice like the sheet
            var s = w.IceSlabs[si];
            if (!s.Broken) return true;
            return !OzL10IceView.Open(si, p, exact);
        }
    }
}

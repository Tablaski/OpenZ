using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                              
                                                                                                                                          
                                                                                                                                           
                                                                                                                                            
                                                                                                                                      
                                                                                                                                           
                                                                                                                 
                  
    public sealed partial class OzStaticSolid
    {
        /// <summary>The gun `simId` breaks apart now: its colliders go at once, as on its death event (what rested on it wakes). False: not
        /// listed, or already gone.</summary>
        public static bool DropForBreak(int simId)
        {
            if (simId == 0 || !bySim.TryGetValue(simId, out var st) || st == null || st.dead) return false;
            Lost(st);
            return true;
        }

        /// <summary>Takes every concave MeshCollider under `part` off (a static's collider holder goes with its collider; any other only loses
        /// the component), before the part becomes a moving body. Returns how many.</summary>
        public static int ConcaveOff(Transform part)
        {
            if (!part) return 0;
            int n = 0;
            foreach (var mc in part.GetComponentsInChildren<MeshCollider>(true))
            {
                if (!mc || mc.convex) continue;
                mc.enabled = false;
                if (mc.gameObject.name == "OZ_StaticSolid" && mc.transform != part) { mc.gameObject.SetActive(false); mc.transform.SetParent(null, false); Destroy(mc.gameObject); }
                else Destroy(mc);
                n++;
            }
            return n;
        }
    }
}

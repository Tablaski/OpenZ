using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                      
                                                                                                                                      
                                                                              
                  
    public static class OzShuttleOverlay
    {
                                                                                                                     
        public static int LastHoverId = -1, HoverFrames;
        static PlayerInput input;

        /// <summary>The pointer `mp` (screen px) is on the drawn ship; sd = the squared distance to its frame's middle.</summary>
        public static bool Hovered(ZObject o, Vector2 mp, out float sd)
        {
            sd = float.MaxValue;
            if (o == null || !o.IsShuttle) return false;
            if (!input) input = Object.FindFirstObjectByType<PlayerInput>();
            if (!input || !input.MeshRect(o, out var r) || !r.Contains(mp)) return false;
            sd = (r.center - mp).sqrMagnitude;
            LastHoverId = o.Id; HoverFrames++;
            return true;
        }
    }
}

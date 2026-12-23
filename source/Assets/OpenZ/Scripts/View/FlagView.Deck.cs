using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                             
                                                                                              
                            
                                                                                                                                         
                                                                                                                                              
                                                                                                                
                                                                                                                                              
                                                                                                                                        
                                                                                                                                                
                                                                                                           
               
                                                                                                                                              
                  
    public partial class FlagView
    {
        /// <summary>Checks: capture rings draped on a platform, flags brought down to the floor by a platform's fall.</summary>
        public static int DeckRings, FloorDrops;

        /// <summary>The flag stands on a ramp platform (its deck or its ramp). False in every level.</summary>
        public static bool OnPlatform(ZObject o)
        {
            var w = o != null ? o.World : null;
            return w != null && w.PlatformTablesMade && w.PlatformAtTile(o.CenterX >> 4, o.CenterY >> 4) != 0;
        }

        /// <summary>AddZoneFlag: on a platform the pole's foot is the platform's height at the flag (the rules' number), not a ray's answer.</summary>
        static void DeckFoot(ZObject o, ref Vector3 basePos)
        {
            if (!OnPlatform(o)) return;
            basePos.y = (float)o.World.PlatformHeightM(o.CenterX, o.CenterY);
        }

                                                                                                                                                     
        void DeckRing(Flag f, Draped d)
        {
            if (f == null || f.fort || d == null || !OnPlatform(f.obj)) return;
            d.off = new bool[d.v.Length];
            d.footY = (float)f.obj.World.PlatformHeightM(f.obj.CenterX, f.obj.CenterY);
            DeckRings++;
        }

        /// <summary>Fill, a ring on a platform: the surface under the point (the deck, the slope, or the floor beside the walls); a point more than
        /// StepMax off the flag's level is left out (its quads are not drawn).</summary>
        float DeckY(Draped d, Vector3 p)
        {
            float y = OzNeutralFlagWaves.Ground(p.x, p.z, out _);
            d.off[d.filled] = Mathf.Abs(y - d.footY) > OzNeutralFlagWaves.StepMax;
            return y;
        }

        /// <summary>A ramp platform was destroyed (its walk surface is already off, the rules' tiles open): every flag whose centre stood on it
        /// is built again where it is now, on the floor (pole, cloth, ring, looks), and its wave forgets the deck. Returns the flags brought down.</summary>
        public static int PlatformGone(ZObject platform)
        {
            var v = I;
            if (!v || platform == null) return 0;
            var on = new List<ZObject>();
            foreach (var f in v.flags) if (!f.fort && f.obj != null && !f.obj.Destroyed && platform.Contains(f.obj.CenterX, f.obj.CenterY)) on.Add(f.obj);
            foreach (var o in on)
            {
                RemoveRuntimeFlag(o);
                AddRuntimeFlag(o);
                OzNeutralFlagWaves.Forget(o.Id);
            }
            FloorDrops += on.Count;
            if (on.Count > 0) Debug.Log($"[OpenZ] FlagView: {on.Count} flag(s) of platform #{platform.Id} brought down to the floor");
            return on.Count;
        }
    }
}

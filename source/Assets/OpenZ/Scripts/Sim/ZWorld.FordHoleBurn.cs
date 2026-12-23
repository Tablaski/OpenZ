using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                            
                                               
       
                                                                                                                                                
                                                                                                                                             
                             
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                                                
                                                                                                                                            
                                                                                                                                           
                                                                                                            
                                                                                                                                              
                                                                                                                                                                                         
                                                                                                                                       
                                                                                                                                             
                                                                                                                                             
                                                                                                                                      
                                                                                                                                                 
                                                                                                             
                                                                                                                                              
                                                                                                                                             
                                                             
       
                                                                                                                                                   
                                                                           
                                                                                                                                   
                                                                                                                                        
                                                                                                                                                
                                                                                                                                              
                                                                                                                                            
                                                                                                                                           
                          
                                                                                                                                               
                                                                                                                                                     
                  
    public sealed partial class ZWorld
    {
        // ------------------------------------------------------------------ N99
        /// <summary>N99 switch: sustained Pyro Ctrl fire breaks a ford slab (floor 0). Off = the flame stops at IceFordBurnFloorKept.</summary>
        public static bool IceFordBurnBreaks = true;

                                                                                                                                                        
        public static int IceFordBurnFloor => IceFordBurnBreaks ? 0 : IceFordBurnFloorKept;

        // ------------------------------------------------------------------ N98
        /// <summary>N98 switch: a critical slab of a ford with an open hole is closed for vehicles while the hole is open.</summary>
        public static bool IceHoleShun = true;

        /// <summary>Counters (checks only, never read by the rules): slabs closed / opened again by the rule.</summary>
        public int IceHoleShunCloses, IceHoleShunOpens;

        /// <summary>How near (tiles, any tile of one slab to any tile of the other, also diagonally) a slab must lie to an open hole to be shunned.</summary>
        public const int IceHoleShunTiles = 3;

        bool[] iceNearHole;        // [i * n + j]: slabs i and j lie within IceHoleShunTiles of each other (i != j), made once per slab layout

        bool IceSlabsNear(int i, int j)
        {
            int n = iceSlabs.Count;
            if (iceNearHole == null || iceNearHole.Length != n * n)
            {
                var near = new bool[n * n]; int w = Map.width;
                for (int a = 0; a < n; a++)
                    for (int b = a + 1; b < n; b++)
                    {
                        bool hit = false;
                        foreach (int ta in iceSlabs[a].Tiles)
                        {
                            int ax = ta % w, ay = ta / w;
                            foreach (int tb in iceSlabs[b].Tiles)
                                if (Math.Abs(tb % w - ax) <= IceHoleShunTiles && Math.Abs(tb / w - ay) <= IceHoleShunTiles) { hit = true; break; }
                            if (hit) break;
                        }
                        near[a * n + b] = near[b * n + a] = hit;
                    }
                iceNearHole = near;
            }
            return iceNearHole[i * n + j];
        }

        /// <summary>A broken slab lies within IceHoleShunTiles of slab sl.</summary>
        bool IceHoleNear(IceSlab sl)
        {
            for (int i = 0; i < iceSlabs.Count; i++) if (i != sl.Index && iceSlabs[i].Broken && IceSlabsNear(sl.Index, i)) return true;
            return false;
        }

        /// <summary>A vehicle's box (1 px in, as the ice rules see it) touches slab sl now. A slab is never closed under a vehicle: closed tiles
        /// under it would stop its moves and leave it standing on the ice (the standing wear then sinks it).</summary>
        bool IceHoleShunOccupied(IceSlab sl)
        {
            int n = Objects.Count;
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (o.Kind != ZKind.Vehicle || o.Destroyed || o.KillAt >= 0 || o.ShuttleAirborne) continue;
                if (o.LocX + o.WidthPix <= sl.TX0 * 16 || o.LocX >= (sl.TX1 + 1) * 16 || o.LocY + o.HeightPix <= sl.TY0 * 16 || o.LocY >= (sl.TY1 + 1) * 16) continue;
                if (IceTouches(o, sl)) return true;
            }
            return false;
        }

                                                                                                                                         
                                                                                                                                
        int IceHoleShunState(IceSlab sl, int state)
        {
            if (IceHoleFordState(sl, state, out int fs)) return fs;   /* fix1 kit rules16_ford_hole_and_burn_fix1 (N98): Sim/ZWorld.FordHoleClosed.cs */
            if (!IceHoleShun || state != 2 || sl.Broken || sl.Stage < 3 || !IceHoleNear(sl) || IceHoleShunOccupied(sl)) return state;
            return 3;
        }

                                                                                                                                              
                                                                                                                                               
        void IceHoleShunTick()
        {
            if (!IceHoleShun && !IceHoleFordClosed) return;   /* fix1 kit rules16_ford_hole_and_burn_fix1 (N98): Sim/ZWorld.FordHoleClosed.cs */
            bool any = false;
            for (int k = 0; k < iceSlabs.Count && !any; k++) if (iceSlabs[k].Broken || iceSlabs[k].PathState == 3) any = true;
            if (!any) return;
            for (int k = 0; k < iceSlabs.Count; k++)
            {
                var sl = iceSlabs[k];
                if (sl.Broken) continue;
                int want = IceHoleShunState(sl, sl.Stage >= 2 ? 2 : 1);
                if (want == sl.PathState) continue;
                bool close = want == 3;
                IceSlabPath(sl, sl.Stage >= 2 ? 2 : 1);
                if (close && sl.PathState == 3) IceHoleShunCloses++; else if (!close && sl.PathState != 3) IceHoleShunOpens++;
            }
        }

        /// <summary>Slab k is closed for vehicles by this rule now (critical, not broken, an open hole near it): read by the player's move goal.</summary>
        public bool IceHoleShunned(int k) => (IceHoleShun || IceHoleFordClosed) /* fix1 */ && k >= 0 && k < iceSlabs.Count && !iceSlabs[k].Broken && iceSlabs[k].PathState == 3;

        /// <summary>The rules fingerprint (ZWorld.Ice.cs IceFingerprint): the slabs closed by this rule (nothing while none is: today's value).</summary>
        ulong IceHoleShunFingerprint(ulong h)
        {
            if (!IceHoleShun && !IceHoleFordClosed) return h;   /* fix1 kit rules16_ford_hole_and_burn_fix1 (N98): Sim/ZWorld.FordHoleClosed.cs */
            for (int i = 0; i < iceSlabs.Count; i++) if (!iceSlabs[i].Broken && iceSlabs[i].PathState == 3) h = PerfMix(h, 1000 + i);
            return h;
        }
    }
}

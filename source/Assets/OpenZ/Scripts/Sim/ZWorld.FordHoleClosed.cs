using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                           
                                                                                                                                                
                                                                                                                                   
                                                                                                                                             
                                                                                                                                                   
                                                                                                                
                                                                                                                                              
                                                                                                                                            
                                                                                                                                              
                                                                                                                                             
                                                                                                                
                                                                                                                                                   
                                                                                                                                             
                                                                                                                                              
                                                                                                                                                                         
                                                                
                                                                                                                                            
                                                                                                                                              
                                                                                                                         
                  
    public sealed partial class ZWorld
    {
        /// <summary>fix1 switch: a ford with an open hole is closed to vehicles as a whole, and a vehicle on it drives to the nearest land.</summary>
        public static bool IceHoleFordClosed = true;

        /// <summary>refId of the MOVE to land this rule puts in front of a vehicle's orders (never player-given).</summary>
        public const int RefIceEscape = -213;

        /// <summary>How far (tiles, breadth-first) the nearest land is looked for.</summary>
        public const int IceEscapeTiles = 16;

        /// <summary>Counter (checks only, never read by the rules): moves to land given.</summary>
        public int IceHoleEscapes;

        int[] iceFordId;           // slab index -> its ford (lowest slab index of the chain), made once per slab layout

        int IceFordId(int k)
        {
            int n = iceSlabs.Count;
            if (iceFordId == null || iceFordId.Length != n)
            {
                var f = new int[n]; for (int i = 0; i < n; i++) f[i] = i;
                int w = Map.width; bool changed = true;
                while (changed)
                {
                    changed = false;
                    for (int i = 0; i < n; i++)
                        foreach (int t in iceSlabs[i].Tiles)
                        {
                            int tx = t % w, ty = t / w;
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    int j = IceSlabIndex(tx + dx, ty + dy);
                                    if (j < 0 || f[j] == f[i]) continue;
                                    int m = Math.Min(f[i], f[j]); f[i] = m; f[j] = m; changed = true;
                                }
                        }
                }
                iceFordId = f;
            }
            return iceFordId[k];
        }

        /// <summary>Another slab of slab sl's ford is broken now.</summary>
        bool IceHoleInFord(IceSlab sl)
        {
            int f = IceFordId(sl.Index);
            for (int i = 0; i < iceSlabs.Count; i++) if (i != sl.Index && iceSlabs[i].Broken && IceFordId(i) == f) return true;
            return false;
        }

                                                                                                                                           
                                                                                                                
        bool IceHoleFordState(IceSlab sl, int state, out int fs)
        {
            fs = state;
            if (!IceHoleFordClosed || sl.Broken || state == 3 || !IceHoleInFord(sl)) return false;
            fs = IceHoleShunOccupied(sl) ? state : 3;
            return true;
        }

        static readonly int[] iceEscDx = { 0, 1, 0, -1 }, iceEscDy = { -1, 0, 1, 0 };
        readonly List<int> iceEscQ = new List<int>();
        int[] iceEscSeen; int iceEscMark;

        /// <summary>IceTick (after IceHoleShunTick): every vehicle on an unbroken slab of a ford with an open hole gets its move to land.</summary>
        void IceHoleEscapeTick()
        {
            if (!IceHoleFordClosed) return;
            bool any = false;
            for (int k = 0; k < iceSlabs.Count && !any; k++) if (iceSlabs[k].Broken) any = true;
            if (!any) return;
            int n = Objects.Count;
            for (int i = 0; i < n && i < Objects.Count; i++)
            {
                var o = Objects[i];
                if (o.Kind != ZKind.Vehicle || o.Destroyed || o.KillAt >= 0 || o.ShuttleAirborne || o.IsShuttle || o.IsHovercraft || o.Type == ZBigTanks.Bizon || o.Owner == Team.Neutral || o.MoveSpeed <= 0) continue;
                if (o.Waypoints.Count > 0 && (o.Waypoints[0].refId == RefIceEscape || !o.CanOverwriteWP())) continue;
                if (!IceOnHoleFord(o)) continue;
                if (!IceEscapeLand(o, out int x, out int y)) continue;
                o.Waypoints.Insert(0, ZWaypoint.Move(x, y, false, RefIceEscape));
                IceHoleEscapes++;
            }
        }

        /// <summary>The vehicle's box (1 px in) is on an unbroken slab whose ford has an open hole.</summary>
        bool IceOnHoleFord(ZObject o)
        {
            int x0 = (o.LocX + 1) >> 4, y0 = (o.LocY + 1) >> 4, x1 = (o.LocX + o.WidthPix - 2) >> 4, y1 = (o.LocY + o.HeightPix - 2) >> 4;
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                {
                    int s = IceSlabIndex(tx, ty);
                    if (s < 0 || iceSlabs[s].Broken) continue;
                    if (IceHoleInFord(iceSlabs[s])) return true;
                }
            return false;
        }

        /// <summary>The nearest land footprint (2 x 2 tiles, none of them a slab tile, all open on Zod's vehicle grid) reached from the vehicle's
        /// tiles over tiles open on Zod's vehicle grid: land, and tiles of the slab(s) under its own box (a broken or closed slab never), 4 neighbours in a fixed order,
        /// within IceEscapeTiles steps. (x, y): the footprint's centre in pixels.</summary>
        bool IceEscapeLand(ZObject o, out int x, out int y)
        {
            x = y = 0;
            int W = Map.width, H = Map.height;
            if (iceEscSeen == null || iceEscSeen.Length != W * H) { iceEscSeen = new int[W * H]; iceEscMark = 0; }
            if (++iceEscMark == int.MaxValue) { Array.Clear(iceEscSeen, 0, iceEscSeen.Length); iceEscMark = 1; }
            iceEscQ.Clear();
            int x0 = (o.LocX + 1) >> 4, y0 = (o.LocY + 1) >> 4, x1 = (o.LocX + o.WidthPix - 2) >> 4, y1 = (o.LocY + o.HeightPix - 2) >> 4;
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                    if (tx >= 0 && ty >= 0 && tx < W && ty < H && iceEscSeen[ty * W + tx] != iceEscMark) { iceEscSeen[ty * W + tx] = iceEscMark; iceEscQ.Add(ty * W + tx); }
            int own0 = -1, own1 = -1;   // the slabs under its box (entry hit already paid: no new hit on them)
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                {
                    int k = IceSlabIndex(tx, ty);
                    if (k < 0 || k == own0 || k == own1) continue;
                    if (own0 < 0) own0 = k; else if (own1 < 0) own1 = k;
                }
            int head = 0, ring = 0, ringEnd = iceEscQ.Count;
            while (head < iceEscQ.Count)
            {
                if (head == ringEnd) { ring++; ringEnd = iceEscQ.Count; if (ring > IceEscapeTiles) break; }
                int c = iceEscQ[head++], cx = c % W, cy = c / W;
                if (IceEscapeFoot(cx, cy)) { x = cx * 16 + 16; y = cy * 16 + 16; return true; }
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + iceEscDx[d], ny = cy + iceEscDy[d];
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H || iceEscSeen[ny * W + nx] == iceEscMark) continue;
                    iceEscSeen[ny * W + nx] = iceEscMark;
                    if (!Path.TilePassableKind(nx, ny, ZPathFinder.GridZod)) continue;
                    int ns = IceSlabIndex(nx, ny);
                    if (ns >= 0 && ns != own0 && ns != own1) continue;   // never over another slab (it would take a new entry hit; a critical one breaks)
                    iceEscQ.Add(ny * W + nx);
                }
            }
            return false;
        }

        bool IceEscapeFoot(int tx, int ty)
        {
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                    if (!Path.TilePassableKind(tx + i, ty + j, ZPathFinder.GridZod) || IceSlabIndex(tx + i, ty + j) >= 0) return false;
            return true;
        }
    }
}

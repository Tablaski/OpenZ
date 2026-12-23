using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{

    /// <summary>
    /// Version 1.6, kit rules16_ford_hole_and_burn_fix1 (on top of kit rules16_ford_hole_and_burn; owner N98 7 Dec 2026;
    /// lead's decision 7/8 Dec after the editor check).
    /// <para>Seen in the editor with the first kit: after a Pyro burn broke slab 19 of ford D1, a mech ordered across walked onto the ford's
    /// OTHER slab (20, whole: no rule closed it), stopped at the edge of the hole standing on that slab, and the N14 standing wear sank it.</para>
    /// <para>The rule (switch <see cref="IceHoleFordClosed"/>, default on; off = the first kit exactly):</para>
    /// <para>(1) While ANY slab of a ford is broken, EVERY other slab of that ford (slabs whose tiles touch, also corner to corner, chained),
    /// whatever its stage, is closed ground on the vehicle grids (IceSlabPath state 3, as the hole: Zod's vehicle grid, the heavy grid, the
    /// player-order grids, the computer's ice grids): no path, end-of-path approach, player order, computer order, push or step aside takes a
    /// vehicle onto it. A player's own move onto it stops at the near edge on LAND (kit l10_ice_orders_fix1's rule, through IceHoleShunned).
    /// The ford opens again the tick the hole has refrozen. Never closed under a vehicle (kit 1's rule).</para>
    /// <para>(2) A vehicle (every kind but the Bizon; not a shuttle, not an empty one) whose box is on an unbroken slab of such a ford gets a MOVE
    /// to the nearest land in front of its orders (<see cref="RefIceEscape"/>, never player-given): the nearest 2 x 2 footprint with no slab
    /// tile in it, reached over open ground (land and the slab(s) under its own box, never another slab, never the hole: a breadth-first walk
    /// over the open tiles of Zod's vehicle grid, fixed order, at most <see cref="IceEscapeTiles"/> tiles). Its own orders resume on land, planned with the ford closed.
    /// So it never stops on the ice to wait at the edge.</para>
    /// <para>Kit 1's 3-tile rule for critical slabs of neighbouring fords / patches is unchanged. A ford with no open hole: unchanged (N36:
    /// a player's order over cracked or critical ice is obeyed). Robots and the Bizon: unchanged. The ice rules (hits, wear, breaks, sinking,
    /// heal, refreeze): unchanged. Whole numbers, object and slab order, no random draw, no clock, no dictionary.</para>
    /// </summary>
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

        /// <summary>IceHoleShunState hook (first line): the whole-ford closure. True with <paramref name="fs"/> = the state (3 closed; the
        /// asked state while a vehicle is on it) when the rule decides; false = kit 1's rule decides.</summary>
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

using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                   
                                                                                                                                    
                                                                                                                              
                                                                                                                                  
                                                                                                                                      
                                                                                   
                                                                                                                                     
                                                                    
                                                                                                                                
                                                                                                                                  
                                                                                                                                
                                                                                                                                   
                                                                                                                                   
                                                                                     
                                                                                                                                     
                                                                                                                                      
                                                                                                                                           
                                                                                                                                     
                                               
                  
    public sealed partial class ZPathing
    {
                                                                                                                                          
                                                                                                                                           
                                                                                                                    
        internal static int TestOwner = 0x3F;
        internal static bool OwnerFix(int bit) => (TestOwner & bit) != 0;
        /// <summary>A group spot whose walk from the clicked point (8-way tile steps, no corner cutting) is longer than its straight
        /// (Chebyshev) tile distance + max(GroupWalkSlack, half of it), or that the walk does not reach within GroupWalkWindow tiles,
        /// is a spot of last resort.</summary>
        public const int GroupWalkSlack = 3, GroupWalkWindow = 14;

        int[] walkDist, walkQueue;

                                                                                                                                                     
        internal void GroupWalkPenalty(List<(int x, int y, long d)> list, int px, int py, bool robot, bool nr, int comp)
        {
            if (!OwnerFix(1 | 2) || list.Count == 0) return;
            const int R = GroupWalkWindow, N = 2 * R + 1;
            if (walkDist == null) { walkDist = new int[N * N]; walkQueue = new int[N * N]; }
            var (ox, oy) = ZReach.FootTileAt(px, py, robot);
            int sx = ox, sy = oy;
            if (Reach.Comp(sx, sy, robot, nr) != comp) (sx, sy) = ZReach.FootTileAt(list[0].x, list[0].y, robot);   // (clicked on a building / water: from the nearest spot)
            bool walkOk = OwnerFix(1) && Math.Abs(sx - ox) <= R && Math.Abs(sy - oy) <= R && Reach.Comp(sx, sy, robot, nr) == comp;
            if (walkOk)
            {                                                                            // breadth-first walk over the unit's own component
                for (int i = 0; i < walkDist.Length; i++) walkDist[i] = -1;
                int head = 0, tail = 0, c0 = (sy - oy + R) * N + (sx - ox + R);
                walkDist[c0] = 0; walkQueue[tail++] = c0;
                while (head < tail)
                {
                    int cell = walkQueue[head++], cx = cell % N, cy = cell / N, cd = walkDist[cell];
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= N || ny >= N || walkDist[ny * N + nx] >= 0) continue;
                            int tx = ox - R + nx, ty = oy - R + ny;
                            if (Reach.Comp(tx, ty, robot, nr) != comp) continue;
                            if (dx != 0 && dy != 0 && (Reach.Comp(tx - dx, ty, robot, nr) != comp || Reach.Comp(tx, ty - dy, robot, nr) != comp)) continue;   // (no corner cutting)
                            walkDist[ny * N + nx] = cd + 1; walkQueue[tail++] = ny * N + nx;
                        }
                }
            }
            bool changed = false;
            for (int i = 0; i < list.Count; i++)
            {
                var (x, y, d) = list[i];
                if (d >= (1L << 40)) continue;
                bool far = false;
                if (walkOk)
                {
                    var (tx, ty) = ZReach.FootTileAt(x, y, robot);
                    int ix = tx - ox + R, iy = ty - oy + R;
                    int walk = ix < 0 || iy < 0 || ix >= N || iy >= N ? -1 : walkDist[iy * N + ix];
                    int cheb = Math.Max(Math.Abs(tx - sx), Math.Abs(ty - sy));
                    far = walk < 0 || walk > cheb + Math.Max(GroupWalkSlack, cheb / 2);
                }
                bool lane = OwnerFix(2) && SpotOnLane(x, y, robot);
                if (!far && !lane) continue;
                list[i] = (x, y, d + (1L << 40)); changed = true;
                if (far) GroupWalkFar++; else GroupLaneSpots++;
            }
            if (changed) list.Sort((a, b) => a.d != b.d ? a.d.CompareTo(b.d) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        }

                                                                                                                                                  
                                                                                                                                           
                                                                                 
        internal bool MateWaitsFor(ZObject a, ZObject b, double ncx, double ncy)
        {
            if (!OwnerFix(8) || !b.IsMinion || !b.PC.standing || b.PC.predId != a.Id) return false;
            double min = MinSpacing(a, b) * MateWaitClose, bx = CX(b), by = CY(b), dn2 = (ncx - bx) * (ncx - bx) + (ncy - by) * (ncy - by);
            return dn2 >= min * min;
        }
        public const double MateWaitClose = 0.66;

                                                                                                             
        bool SpotOnLane(int x, int y, bool robot)
        {
            int h = robot ? 8 : 16;
            foreach (var L in LanesNear(x, y)) if (BoxInZone(L, x - h, y - h, 2 * h, 2 * h)) return true;
            return false;
        }

                                                                                                                                         
                                                                                                                                 
        public int GroupWalkFar, GroupLaneSpots, FollowSlides, FollowLoops, HelperReplans;

        /// <summary>Round 2 fix 16: a gate hold this long (DeadlockDelay) on a following minion by the mate that waits for it is a waiting loop.</summary>
        public const int FollowLoopTicks = 60;

                                                                                                                                              
                                                                                                                                          
                                                                                                                                         
                                                                                                                                              
                                                                                                                                        
                                                                                                                                                    
        void ResolveFollowLoops()
        {
            if (!CommitOn || !OwnerFix(16)) return;
            double now = W.Time;
            foreach (var b in units)                                                          // (fixed order: the world's object order)
            {
                var s = b.PS; var m = s.heldBy;
                if (s.wait != ZPathWait.Held || m == null || s.heldTicks < FollowLoopTicks || !b.IsMinion || !Separable(m) || !m.IsMinion) continue;
                var l = m.Leader;
                if (l == null || l.Destroyed || b.Leader != l || !FollowsSquad(m) || !FollowsSquad(b)) continue;
                var mc = m.PC;
                if (mc.followMode == 4 || mc.standing || mc.vCmd > 0 || Walking(m)) continue;    // m is held at 0 by its own follow (MateCap), not standing in its place
                if (now < m.PS.yieldUntil || now < s.yieldUntil) continue;
                if (!SquadAhead(m, l).Contains(b)) continue;                                  // m does not wait for b: not a loop
                m.PS.yieldUntil = now + 2.0; m.PS.Yields++; FollowLoops++;
                Log(m, $"waiting loop of 2 in the follow ({m.Type}#{m.Id} waits for {b.Type}#{b.Id}, held by it): backs up");
                if (!BackUp(m, b) && !StepAsideFor(b, m)) Log(m, "follow loop: no room to back up or step aside (the guard takes over)");
            }
        }

                                                                                                                                             
                                                                                                                                     
                                                                                                                                             
                                                                                                                                              
                                                                                                                                     
                                                                                                                                           
                                                                       
        readonly Dictionary<int, (int n, double since)> helperReplans = new Dictionary<int, (int, double)>();
        public const double HelperReplanWindow = 10;
        internal bool ReplanHelper(ZObject o, ZWaypoint wp)
        {
            if (!CommitOn || !OwnerFix(32)) return false;
            double now = W.Time; var s = o.PS;
            if (!helperReplans.TryGetValue(o.Id, out var e) || now - e.since > HelperReplanWindow) e = (0, now);
            if (e.n == 0)
            {
                helperReplans[o.Id] = (1, e.since);
                s.reissue = true; s.Repaths++; s.nextShove = now + 3; HelperReplans++;
                Log(o, "helper move stuck: re-planned from here");
                return true;
            }
            if (e.n == 1 && wp.refId == RefStepAside && o.Waypoints.Count == 1)
            {
                helperReplans[o.Id] = (2, e.since);
                var lane = LaneAt(o.CenterX, o.CenterY);
                if (lane == null) { s.arrive = true; s.nextShove = now + 3; HelperReplans++; Log(o, "helper move stuck out of the lane zone: it has left the lane, ends here"); return true; }
                double hx = CX(o) - wp.x, hy = CY(o) - wp.y;                                  // (the other end of the lane first)
                o.Waypoints.RemoveAt(0);
                if (EvacuateLane(o, o, lane, hx, hy)) { s.nextShove = now + 3; HelperReplans++; Log(o, "helper move stuck in the lane: re-planned to a new spot out of it"); return true; }
                o.Waypoints.Insert(0, wp);                                                    // (no spot: dropped as before)
            }
            return false;
        }
    }

    public partial class ZObject
    {
                                                                                                                                         
                                                                                                                                          
                                       
        bool FollowSlide(double dt)
        {
            var P = World.Pathing;
            if (P == null || !P.CommitOn || !ZPathing.OwnerFix(4)) return false;
            float dx = Dx, dy = Dy; bool ok = false;
            bool xFirst = Math.Abs(dx) >= Math.Abs(dy);
            for (int k = 0; k < 2 && !ok; k++)
            {
                bool useX = (k == 0) == xFirst;
                if (useX ? IsZ(dx) : IsZ(dy)) continue;
                Dx = useX ? dx : 0f; Dy = useX ? 0f : dy;
                ok = ProcessMove(dt, true, out _, out _);
            }
            Dx = dx; Dy = dy;
            if (ok) P.FollowSlides++;
            return ok;
        }
    }
}

// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenZ.Sim
{
    internal static partial class OzPortfolioGenerator
    {
        sealed partial class Layout
        {
            // Search the dry approaches, pairing each possible breach with the prize it protects.
            // A single plan owns both rotated copies. Nothing is committed until the final checks pass.
            bool PlaceTacticalRocks()
            {
                if (rockCount == 0) return true;
                int dry = map.classes.Count(c => c <= (int)ZClass.Road);
                int floor = rockCount switch
                {
                    1 => RockDensityFloor / 3,
                    2 => RockDensityFloor,
                    3 => RockDensityTarget,
                    _ => RockDensityTarget * 6 / 5
                };
                int minimum = Math.Max(32, (dry * floor + 19999) / 20000);
                int desired = Math.Max(minimum, dry * (rockCount switch
                {
                    1 => RockDensityFloor / 2,
                    2 => (RockDensityFloor + RockDensityTarget) / 2,
                    3 => RockDensityTarget * 6 / 5,
                    _ => RockDensityTarget * 3 / 2
                }) / 20000);
                // A short, two-row ribbon disappears entirely in the erosion test.
                // Keep enough material for a core even on sparse Jungle openings.
                desired = Math.Max(rockCount == 1 ? 64 : 82, desired);
                bool expand = settings.automaticRocks && map.planet != "arctic";
                if (expand)
                {
                    minimum = Math.Max(minimum, dry * (map.planet == "jungle" ? 340 : 480) / 20000);
                    desired = Math.Max(minimum + 48, desired * 8 / 5);
                }
                var plans = breaches;
                if (!TryPlaceWall(plans, minimum, desired)) return false;
                if (expand || rockCount >= 3 && map.planet != "arctic")
                    TryPlaceWall(plans, Math.Clamp(minimum / 3, 44, 90), Math.Max(100, desired / 2));
                return true;
            }

            bool TryPlaceWall(List<(HashSet<int> Cells, Footprint Prize)> plans, int minimum, int desired)
            {
                var blocked = OpeningObstacles();
                var previous = new int[w * h];
                Array.Fill(previous, -1);
                var drive = RushField(blocked, false, previous);
                var walk = RushField(blocked, true);
                var free = RockSpace(blocked);
                var occupied = PlacedRocks();
                bool branch = settings.automaticRocks && map.planet != "arctic";
                var sites = new List<(Footprint Prize, int Score, bool Existing)>();
                foreach (var o in OpeningPrizes().Where(o => o != centralFlag && (o.y < cy || o.ot == 7 && o.y <= cy + 10)))
                {
                    var box = Bounds(o);
                    if (!Eligible(box)) continue;
                    bool flag = o.kind == "map_item:flag";
                    int score = (flag ? 800 : 500) + random.Next(100) - Math.Abs(cy - o.y);
                    sites.Add((box, score, true));
                    // A second line farther up the approach can leave room for a
                    // capture apron or a factory that interrupts the nearest wall.
                    if (flag) sites.Add((box, score - 150, true));
                }
                // A new reserve is useful only where there is room to manoeuvre on its far side.
                // Sample a staggered lattice, scoring frontage and the intended territorial border.
                for (int y = 10 + random.Next(3); y < cy - 4; y += 3)
                for (int x = 10 + random.Next(3); x < w - 11; x += 3)
                {
                    var prize = new Footprint(x, y, 2, 2);
                    if (!free[Index(x, y)] || !free[Index(x + 1, y)] || !free[Index(x, y + 1)] || !free[Index(x + 1, y + 1)] ||
                        !Eligible(prize)) continue;
                    var zone = map.zones.First(z => Inside(z, x, y));
                    if (!Inside(zone, x + 1, y + 1) || Inside(zone, fortX, fortY)) continue;
                    int space = 0;
                    for (int j = -8; j <= 8; j += 2)
                    for (int i = -8; i <= 8; i += 2)
                        if (free[Index(x + i, y + j)]) space++;
                    if (space < 32 || !HasDryGround(x - 1, y - 1, 4, 4) ||
                        !KeepsObjectClearance(prize.Inflate(1), 4)) continue;
                    int edge = Math.Min(Math.Min(x - zone.x, zone.x + zone.w - x), Math.Min(y - zone.y, zone.y + zone.h - y));
                    int front = Math.Max(0, h / 4 - (cy - y));
                    int border = rockLayout == RockLayout.Boundaries ? Math.Abs(edge - 6) * 3 : 0;
                    sites.Add((prize, space + front * 3 + random.Next(32) - border, false));
                }

                bool Eligible(Footprint box)
                {
                    if (plans.Any(p => Math.Abs(p.Prize.X - box.X) + Math.Abs(p.Prize.Y - box.Y) < 14)) return false;
                    int cost = PrizeCost(drive, box, false);
                    return cost >= 10 * 400 && cost <= PrizeLimit(box) * 400 && PrizeCost(walk, box, true) >= 0;
                }

                var triedFlags = new HashSet<int>();
                foreach (var site in sites.OrderByDescending(s => s.Score).Take(64))
                {
                    stop.ThrowIfCancellationRequested();
                    var prize = site.Prize;
                    var passage = FastestApproach(drive, previous, prize);
                    bool upstream = prize.W == 1 && !triedFlags.Add(Index(prize.X, prize.Y));
                    int dx = prize.X - fortX - 4, dy = prize.Y - fortY - 12;
                    bool horizontal = Math.Abs(dy) > Math.Abs(dx);
                    for (int orientation = 0; orientation < 2; orientation++, horizontal = !horizontal)
                    {
                        int sign = Math.Sign(horizontal ? dy : dx);
                        if (sign == 0) continue;
                        int draft = branch ? Math.Min(minimum, Math.Max(48, minimum * 2 / 3)) : minimum;
                        var wall = GrowWall(prize, horizontal, sign, free, draft, desired, upstream, out bool fractured);
                        if (wall == null || !wall.Overlaps(passage)) continue;
                        if (branch && (!fractured || wall.Count < minimum)) ExtendSpurs(wall, free, prize, desired);
                        if (wall.Count < minimum || SplitsRocks(wall, occupied)) continue;
                        var closed = (bool[])blocked.Clone();
                        foreach (int i in wall) closed[i] = closed[Mirror(i)] = true;
                        var intact = RushField(closed, false);
                        if (!Delayed(drive, intact, prize, false, 8, 30) ||
                            required.Any(t => AccessCost(intact, t % w, t / w) < 0)) continue;
                        var foot = RushField(closed, true);
                        if (!Delayed(walk, foot, prize, true, 8, 30)) continue;
                        if (!OpensShortcut(wall, prize, closed, intact, foot)) continue;
                        // Each breach must still work with every other formation standing.
                        if (plans.Any(p => !OpensShortcut(p.Cells, p.Prize, closed, intact, foot) ||
                            !TryBreachSupply(p.Cells, closed, p.Prize, allowPlacement: false))) continue;
                        int saved = map.objects.Count;
                        if (!site.Existing && !Pair(4, 1 + random.Next(3), prize.X, prize.Y, 2, 2)) continue;
                        if (!TryBreachSupply(wall, blocked, prize))
                        {
                            if (!site.Existing)
                                for (int j = prize.Y; j < prize.Bottom; j++)
                                for (int i = prize.X; i < prize.Right; i++)
                                    reserved[Index(i, j)] = reserved[Mirror(Index(i, j))] = false;
                            map.objects.RemoveRange(saved, map.objects.Count - saved);
                            continue;
                        }
                        plans.Add((wall, prize));
                        if (!fractured && rockProfile == RockProfile.Fissures) rockProfile = RockProfile.Masses;
                        AddRockPair(wall);
                        return true;
                    }
                }
                return false;
            }

            // Add broad unequal shoulders where the initial outline was clipped
            // by a road or shoreline. Every new tile belongs to a supported 2x2.
            void ExtendSpurs(HashSet<int> wall, bool[] free, Footprint prize, int desired)
            {
                if (wall.Count >= desired) return;
                var keep = prize.Inflate(3);
                var edge = wall.OrderBy(i => i).ToList();
                for (int pass = 0; pass < 6 && wall.Count < desired; pass++)
                {
                    var next = new List<int>();
                    int phase = random.Next(13);
                    foreach (int i in edge)
                    {
                        if (wall.Count >= desired) return;
                        int x = i % w, y = i / w;
                        if ((x + 2 * y + phase) % 13 < 4) continue;
                        for (int a = x - 1; a <= x; a++)
                        for (int b = y - 1; b <= y; b++)
                        {
                            int t = Index(a, b);
                            if (!free[t] || !free[t + 1] || !free[t + w] || !free[t + w + 1] ||
                                keep.Intersects(new Footprint(a, b, 2, 2))) continue;
                            Add(t); Add(t + 1); Add(t + w); Add(t + w + 1);
                        }
                    }
                    edge = next;
                    void Add(int t) { if (wall.Add(t)) next.Add(t); }
                }
            }

            bool OpensShortcut(HashSet<int> wall, Footprint prize, bool[] closed, int[] intact, int[] foot)
            {
                var open = (bool[])closed.Clone();
                foreach (int i in wall) open[i] = false;
                var localDrive = RushField(open, false);
                if (PrizeCost(localDrive, prize, false) > PrizeLimit(prize) * 400 ||
                    !Delayed(localDrive, intact, prize, false, 8, 30) ||
                    !Delayed(RushField(open, true), foot, prize, true, 8, 30)) return false;
                foreach (int i in wall)
                    if (wall.Contains(i - 1) && wall.Contains(i + 1) && wall.Contains(i - w) && wall.Contains(i + w))
                        open[i] = true;
                return Delayed(localDrive, RushField(open, false), prize, false, 4, 15);
            }

            // If even one fastest drive is left intact, neither delay test can
            // succeed. Include the two corner checks of every diagonal step.
            HashSet<int> FastestApproach(int[] distance, int[] previous, Footprint box)
            {
                int best = PrizeCost(distance, box, false);
                int end = -1;
                for (int y = box.Y - 1; y < box.Bottom; y++)
                for (int x = box.X - 1; x < box.Right; x++)
                    if (distance[Index(x, y)] == best) end = Index(x, y);
                var passage = new HashSet<int>();
                while (end >= 0)
                {
                    int start = previous[end];
                    int x = end % w, y = end / w;
                    int sx = start < 0 ? x : start % w, sy = start < 0 ? y : start / w;
                    for (int j = Math.Min(y, sy); j <= Math.Max(y, sy) + 1; j++)
                    for (int i = Math.Min(x, sx); i <= Math.Max(x, sx) + 1; i++)
                    {
                        int tile = Index(i, j);
                        passage.Add(tile);
                        passage.Add(Mirror(tile));
                    }
                    end = start;
                }
                return passage;
            }

            // The final road network is fixed before the first wall is drawn.
            // Index pairs of opposing verges once. This catches a single body
            // wrapping around a road tip as well as two separate formations.
            const int VergeDepth = 5;
            List<int>[] acrossRoad;

            bool SplitsRocks(HashSet<int> addition, bool[] occupied)
            {
                if (acrossRoad == null)
                {
                    acrossRoad = new List<int>[w * h];
                    for (int t = 0; t < map.classes.Length; t++)
                    {
                        if (!PavedAnchor(t)) continue;
                        if (PavedAnchor(t - 1) || PavedAnchor(t + 1)) Link(t, w);
                        if (PavedAnchor(t - w) || PavedAnchor(t + w)) Link(t, 1);
                    }
                }
                foreach (int i in addition)
                {
                    if (acrossRoad[i] == null) continue;
                    foreach (int j in acrossRoad[i])
                        if (occupied[j] || addition.Contains(j) || addition.Contains(Mirror(j))) return true;
                }
                return false;

                void Link(int t, int normal)
                {
                    for (int a = 1; a <= VergeDepth; a++)
                    for (int b = 1; b <= VergeDepth; b++)
                    {
                        int i = t - a * normal, j = t + (1 + b) * normal;
                        if (i < 0 || j >= occupied.Length || normal == 1 && i / w != j / w) continue;
                        (acrossRoad[i] ??= new List<int>()).Add(j);
                        (acrossRoad[j] ??= new List<int>()).Add(i);
                    }
                }
            }

            bool[] PlacedRocks()
            {
                var occupied = new bool[w * h];
                foreach (var o in map.objects)
                    if (o.kind == "map_item:rock") occupied[Index(o.x, o.y + 2)] = true;
                return occupied;
            }

            bool[] RockSpace(bool[] blocked)
            {
                var free = new bool[w * h];
                for (int y = 5; y < cy - 1; y++)
                for (int x = 5; x < w - 5; x++)
                {
                    int tile = Index(x, y);
                    free[tile] = !reserved[tile] && !blocked[tile] && map.classes[tile] == (int)ZClass.Ground &&
                        !protectedGunFrontage.Contains(tile) && !NearFort(x, y, fortX, fortY, fortY + 12) &&
                        !NearFort(x, y, botFortX, botFortY, botFortY - ExitDepth);
                }
                foreach (var o in map.objects)
                {
                    var box = Bounds(o).Inflate(o.ot == 4 ? 3 : o.ot is 2 or 7 ? 2 : 1);
                    for (int y = Math.Max(0, box.Y); y < Math.Min(h, box.Bottom); y++)
                    for (int x = Math.Max(0, box.X); x < Math.Min(w, box.Right); x++)
                        free[Index(x, y)] = free[Mirror(Index(x, y))] = false;
                }
                return free;
            }

            HashSet<int> GrowWall(Footprint prize, bool horizontal, int sign, bool[] free, int minimum, int desired, bool upstream, out bool fractured)
            {
                fractured = false;
                int x = prize.X, y = prize.Y;
                int along = horizontal ? 1 : w, away = sign * (horizontal ? w : 1);
                int origin = Index(x, y) + (sign < 0 ? (horizontal ? prize.H - 1 : prize.W - 1) : 0);
                double aspect = map.planet switch
                {
                    "desert" => 1.85, "volcanic" => 1.55, "city" => 1.25, "jungle" => 1.05, _ => 1.4
                };
                int length = Math.Clamp((int)Math.Sqrt(desired * aspect), 9, 28);
                int phase = random.Next(7), shift = random.Next(7) - 3;
                int setback = upstream ? 10 + random.Next(4) : 5;
                int slope = rockLayout == RockLayout.Passes ? random.Next(5) - 2 : 0;
                int shoulders = rockLayout == RockLayout.Enclosures ? 12 : rockLayout == RockLayout.Boundaries ? 6 : 3;
                var keep = prize.Inflate(3);
                var cells = new HashSet<int>();
                // Grow a thick curved front with unequal arms, clipping it to shorelines and relief.
                for (int layer = 0; layer < 24; layer++)
                {
                    for (int a = -length; a <= length; a++)
                    {
                        int span = a + shift;
                        int turn = Math.Max(0, Math.Abs(a) - 4);
                        int bend = Math.Min(shoulders, turn * shoulders / Math.Max(1, length - 5));
                        int ripple = map.planet == "city" ? ((a + phase + length) / 5 % 3) - 1 :
                            (int)Math.Round(Math.Sin((a + phase) * .38) * 1.6);
                        int contour = rockLayout switch
                        {
                            RockLayout.Boundaries => (a < -length / 3 ? 2 : a > length / 3 ? -2 : 0) - bend / 2,
                            RockLayout.Enclosures => -bend,
                            _ => slope * a / 4 - bend
                        };
                        int alongDepth = setback + layer + ripple + contour;
                        if (rockProfile == RockProfile.Ribs) alongDepth += (Math.Abs(a + phase) % 6 < 3 ? 1 : -1);
                        if (layer > 2 && layer > length + 4 - Math.Abs(a)) continue;
                        int tx = x + (horizontal ? span : (sign < 0 ? prize.W - 1 : 0) - sign * alongDepth);
                        int ty = y + (horizontal ? (sign < 0 ? prize.H - 1 : 0) - sign * alongDepth : span);
                        if (tx < 5 || tx >= w - 5 || ty < 5 || ty >= cy - 1 || keep.Contains(tx, ty)) continue;
                        int tile = origin + span * along - alongDepth * away;
                        if (free[tile]) cells.Add(tile);
                    }
                    if (cells.Count >= desired + length) break;
                }
                if (cells.Count < minimum) return null;
                // Keep cells supported by a full two-wide body. Thin tails and fragments
                // would otherwise consume the density target without controlling a route.
                cells = LargestConnectedPocket(SupportedBody(cells, w));
                if (cells.Count < minimum) return null;
                if (rockProfile == RockProfile.Fissures)
                {
                    // A stepped inlet between two ribs must leave a connected backbone.
                    // Route and erosion tests run on the carved formation, never the solid draft.
                    for (int k = 0; k < 5; k++)
                    {
                        int offset = (k % 2 == 0 ? 1 : -1) * (3 + phase % 3 + k);
                        var seam = new HashSet<int>();
                        for (int depth = 1; depth <= setback + 13; depth++)
                        {
                            int t = origin + offset * along - depth * away;
                            if (!cells.Contains(t))
                            {
                                if (seam.Count > 0) break;
                                continue;
                            }
                            if (!cells.Contains(t - along) || !cells.Contains(t + along) ||
                                !cells.Contains(t - 3 * away)) break;
                            seam.Add(t);
                            if (seam.Count == 3)
                            {
                                offset += Math.Sign(offset);
                                seam.Add(t + Math.Sign(offset) * along);
                            }
                            if (seam.Count >= 9) break;
                        }
                        if (seam.Count < 4 || cells.Count - seam.Count < minimum) continue;
                        var cut = new HashSet<int>(cells);
                        cut.ExceptWith(seam);
                        cut = SupportedBody(cut, w);
                        if (cut.Count < minimum || LargestConnectedPocket(cut).Count != cut.Count) continue;
                        fractured = true;
                        return cut;
                    }
                }
                return cells;
            }

            int PrizeLimit(Footprint box) => Math.Abs(2 * box.Y + box.H - h) <= 2 * (h / 5) ? 65 : 35;

            int PrizeCost(int[] field, Footprint box, bool foot)
            {
                int best = int.MaxValue;
                for (int y = box.Y; y < box.Bottom; y++)
                for (int x = box.X; x < box.Right; x++)
                {
                    int value = foot ? field[Index(x, y)] : AccessCost(field, x, y);
                    if (value >= 0) best = Math.Min(best, value);
                }
                return best == int.MaxValue ? -1 : best;
            }

            bool Delayed(int[] before, int[] after, Footprint box, bool foot, int tiles, int percent)
            {
                int a = PrizeCost(before, box, foot), b = PrizeCost(after, box, foot);
                return a >= 0 && b >= 0 && b - a >= tiles * (foot ? 100 : 400) && (b - a) * 100 >= a * percent;
            }

            // Same integer movement weights and vehicle footprint as ZPathFinder.SetTileInfo.
            // Evaluate all approaches in a single flood, including diagonal and paved alternatives.
            int[] RushField(bool[] obstacles, bool foot, int[] previous = null)
            {
                stop.ThrowIfCancellationRequested();
                var side = new int[w * h];
                var diagonal = new int[w * h];
                for (int i = 0; i < side.Length; i++)
                {
                    if (obstacles[i]) continue;
                    float speed = (ZClass)map.classes[i] switch
                    {
                        ZClass.Ground => 1f,
                        ZClass.Road => (float)(1.0 / (ZConst.ROAD_SPEED + .5)),
                        ZClass.Water when foot => (float)(1.0 / ZConst.WATER_SPEED),
                        _ => 0
                    };
                    side[i] = (int)(100 * speed);
                    diagonal[i] = (int)(141.4 * speed);
                }
                if (!foot)
                    for (int i = 0; i < side.Length; i++)
                    {
                        if (i >= side.Length - w || i % w == w - 1 || side[i + 1] == 0 || side[i + w] == 0 || side[i + w + 1] == 0)
                            side[i] = 0;
                        if (side[i] == 0) continue;
                        side[i] += side[i + 1] + side[i + w] + side[i + w + 1];
                        diagonal[i] += diagonal[i + 1] + diagonal[i + w] + diagonal[i + w + 1];
                    }
                var dist = new int[w * h];
                Array.Fill(dist, -1);
                var queue = new Queue<int>();
                var pending = new bool[w * h];
                foreach (int start in foot ? OpeningUnits("blue", true) : required.Take(1))
                {
                    if (side[start] == 0) continue;
                    queue.Enqueue(start);
                    pending[start] = true;
                    dist[start] = 0;
                }
                while (queue.TryDequeue(out int t))
                {
                    pending[t] = false;
                    int x = t % w;
                    bool left = x > 0 && side[t - 1] > 0, right = x < w - 1 && side[t + 1] > 0;
                    bool up = t >= w && side[t - w] > 0, down = t < side.Length - w && side[t + w] > 0;
                    if (left) Visit(t - 1, false);
                    if (right) Visit(t + 1, false);
                    if (up) Visit(t - w, false);
                    if (down) Visit(t + w, false);
                    if (up && left) Visit(t - w - 1, true);
                    if (up && right) Visit(t - w + 1, true);
                    if (down && left) Visit(t + w - 1, true);
                    if (down && right) Visit(t + w + 1, true);
                    void Visit(int n, bool diag)
                    {
                        if (side[n] == 0) return;
                        int cost = dist[t] + (diag ? diagonal[n] : side[n]);
                        if (dist[n] >= 0 && dist[n] <= cost) return;
                        dist[n] = cost;
                        if (previous != null) previous[n] = t;
                        if (pending[n]) return;
                        queue.Enqueue(n);
                        pending[n] = true;
                    }
                }
                return dist;
            }
        }
    }
}

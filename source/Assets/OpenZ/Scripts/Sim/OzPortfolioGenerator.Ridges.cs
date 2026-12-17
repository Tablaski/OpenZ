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
            readonly List<(HashSet<int> Cells, Footprint Prize)> breaches = new();

            // The breach and its shoulders form one obstacle. Clearing the
            // main body alone must still meet the full deployment test, with
            // every shoulder, other obstacle and mirror copy left standing.
            void AddSideRidges(bool allowFlankOnly)
            {
                if (!settings.automaticRocks || breaches.Count == 0) return;
                // A short second breach can fit where another full-size mass
                // would close a road. Preserve the accepted layout on failure.
                for (int attempt = 0; attempt < 2 && breaches.Count == 1; attempt++)
                {
                    int saved = map.objects.Count;
                    var reservation = (bool[])reserved.Clone();
                    var profile = rockProfile;
                    int length = attempt == 0 ? 110 + random.Next(75) : 74 + random.Next(40);
                    if (TryPlaceWall(breaches, 36, length) && !ValidRidgeLayout(allowFlankOnly))
                    {
                        breaches.RemoveAt(1);
                        map.objects.RemoveRange(saved, map.objects.Count - saved);
                        reservation.CopyTo(reserved, 0);
                        rockProfile = profile;
                    }
                }
                DivideRidges(allowFlankOnly);
                int target = 3 + random.Next(4);
                int budget = 36;
                for (int k = 0; k < breaches.Count && budget > 0; k++)
                {
                    var (main, prize) = breaches[k];
                    while (shoulders.Count + breaches.Count < target && budget > 0)
                    {
                        var blocked = OpeningObstacles();
                        var free = RockSpace(blocked);
                        var occupied = PlacedRocks();
                        var sites = new HashSet<int>();
                        foreach (int i in main)
                        foreach (int d in new[] { -1, 1, -w, w })
                        {
                            if (main.Contains(i + d)) continue;
                            for (int gap = 4; gap <= 6; gap++)
                            {
                                int t = i + d * gap;
                                if ((uint)t < free.Length && free[t] && prize.DistanceSquared(t % w, t / w) < 32 * 32) sites.Add(t);
                            }
                        }
                        var possible = new List<(HashSet<int> Cells, int Score)>();
                        var approach = RushField(blocked, false);
                        foreach (int at in sites.OrderBy(t => t).OrderBy(_ => random.Next(10000)).Take(150))
                        {
                            var wing = TraceRidge(at, prize, free, random.Next(3));
                            if (wing.Count < 12 || SplitsRocks(wing, occupied) || !HasRockPass(wing, main, approach)) continue;
                            int distance = wing.Min(i => prize.DistanceSquared(i % w, i / w));
                            int score = Math.Min(108, wing.Count) + random.Next(45) - distance / 6;
                            possible.Add((wing, score));
                        }
                        bool added = false;
                        foreach (var (wing, _) in possible.OrderByDescending(c => c.Score).Take(22))
                        {
                            if (budget-- <= 0) break;
                            var closed = (bool[])blocked.Clone();
                            foreach (int i in wing) closed[i] = closed[Mirror(i)] = true;
                            var drive = RushField(closed, false);
                            if (!HasRockPass(wing, main, drive) || !DelaysFlank(wing, closed, drive) ||
                                shoulders.Any(p => !HasRockPass(p.Wing, p.Main, drive) || !DelaysFlank(p.Wing, closed, drive)) ||
                                required.Any(t => AccessCost(drive, t % w, t / w) < 0)) continue;
                            var walk = RushField(closed, true);
                            if (breaches.Any(p => !OpensShortcut(p.Cells, p.Prize, closed, drive, walk) ||
                                !TryBreachSupply(p.Cells, closed, p.Prize, allowPlacement: false))) continue;
                            int saved = map.objects.Count;
                            AddRockPair(wing);
                            if (ValidRidgeLayout(allowFlankOnly))
                            {
                                shoulders.Add((wing, main));
                                added = true;
                                break;
                            }
                            map.objects.RemoveRange(saved, map.objects.Count - saved);
                        }
                        if (!added) break;
                    }
                }
            }

            // Cut dry, stepped channels into a broad formation. The remaining
            // core must still pass the original single-breach test on its own.
            // Detached shoulders must define a reachable two-wide lane.
            void DivideRidges(bool allowFlankOnly)
            {
                int dry = map.classes.Count(c => c <= (int)ZClass.Road);
                int floor = rockCount switch
                {
                    2 => RockDensityFloor,
                    3 => RockDensityTarget,
                    _ => RockDensityTarget * 6 / 5
                };
                int spare = breaches.Sum(p => p.Cells.Count) - (dry * floor + 19999) / 20000;
                var blocked = OpeningObstacles();
                for (int k = 0; k < breaches.Count && spare >= 12; k++)
                {
                    var (wall, prize) = breaches[k];
                    if (wall.Count < 85) continue;
                    var options = new List<(HashSet<int> Main, List<HashSet<int>> Wings, HashSet<int> Cut, int Score)>();
                    int minX = wall.Min(i => i % w), maxX = wall.Max(i => i % w);
                    int minY = wall.Min(i => i / w), maxY = wall.Max(i => i / w);
                    for (int j = 0; j < 56; j++)
                    {
                        bool horizontal = (maxX - minX > maxY - minY) != (j % 4 == 0);
                        int left = horizontal ? minX : minY, right = horizontal ? maxX : maxY;
                        int centre = horizontal ? (minY + maxY) / 2 : (minX + maxX) / 2;
                        int phase = random.Next(8), slope = random.Next(5) - 2;
                        int a = left + 3 + random.Next(Math.Max(1, (right - left) / 3));
                        int b = right - 4 - random.Next(Math.Max(1, (right - left) / 3));
                        var remaining = new HashSet<int>();
                        foreach (int i in wall)
                        {
                            int along = horizontal ? i % w : i / w;
                            int depth = (horizontal ? i / w : i % w) - centre;
                            int step = (int)Math.Round(Math.Sin((depth + phase) * .32)) + depth * slope / 6;
                            int x = along - step;
                            if ((j % 5 != 0 && x >= a && x <= a + 1) ||
                                (j % 5 != 1 && x >= b && x <= b + 1)) continue;
                            remaining.Add(i);
                        }
                        var body = SupportedBody(remaining, w);
                        var main = LargestConnectedPocket(body);
                        if (main.Count < 44 || main.Count * 5 < wall.Count) continue;
                        body.ExceptWith(main);
                        var wings = new List<HashSet<int>>();
                        var cut = new HashSet<int>(wall);
                        cut.ExceptWith(main);
                        while (body.Count >= 12)
                        {
                            var wing = LargestConnectedPocket(body);
                            if (wing.Count < 12) break;
                            wings.Add(wing);
                            cut.ExceptWith(wing);
                            body.ExceptWith(wing);
                        }
                        if (wings.Count == 0 || cut.Count > spare || cut.Count * 3 > wall.Count) continue;
                        int score = wings.Count * 180 + Math.Min(120, wings.Sum(t => t.Count)) - cut.Count;
                        options.Add((main, wings, cut, score));
                    }
                    foreach (var (main, wings, cut, _) in options.OrderByDescending(c => c.Score).Take(12))
                    {
                        var closed = (bool[])blocked.Clone();
                        foreach (int i in cut) closed[i] = closed[Mirror(i)] = false;
                        var drive = RushField(closed, false);
                        if (wings.Any(wing => !HasRockPass(wing, main, drive) || !DelaysFlank(wing, closed, drive)) ||
                            shoulders.Any(p => !HasRockPass(p.Wing, p.Main, drive) || !DelaysFlank(p.Wing, closed, drive))) continue;
                        var walk = RushField(closed, true);
                        if (!OpensShortcut(main, prize, closed, drive, walk) ||
                            !TryBreachSupply(main, closed, prize, allowPlacement: false)) continue;
                        if (breaches.Where((_, j) => j != k).Any(p =>
                            !OpensShortcut(p.Cells, p.Prize, closed, drive, walk) ||
                            !TryBreachSupply(p.Cells, closed, p.Prize, allowPlacement: false))) continue;
                        var original = map.objects;
                        map.objects = original.Where(o => o.kind != "map_item:rock" ||
                            !cut.Contains(Index(o.x, o.y + 2)) && !cut.Contains(Mirror(Index(o.x, o.y + 2)))).ToList();
                        if (!ValidRidgeLayout(allowFlankOnly))
                        {
                            map.objects = original;
                            continue;
                        }
                        blocked = closed;
                        spare -= cut.Count;
                        breaches[k] = (main, prize);
                        foreach (var wing in wings) shoulders.Add((wing, main));
                        break;
                    }
                }
            }

            readonly List<(HashSet<int> Wing, HashSet<int> Main)> shoulders = new();

            // Compare vehicle deployment costs to the same two adjacent positions
            // on the lip, clearing only this shoulder. Keep its mirror and every
            // other formation intact, including the main barrier behind the pass.
            bool DelaysFlank(HashSet<int> wing, bool[] closed, int[] drive)
            {
                var open = (bool[])closed.Clone();
                foreach (int i in wing) open[i] = false;
                var direct = RushField(open, false);
                var gains = new HashSet<int>();
                foreach (int i in wing)
                // A 2x2 vehicle can touch a lip with either leading corner.
                foreach (int far in new[] { i - 2, i + 1, i - 2 - w, i + 1 - w,
                    i - 2 * w, i + w, i - 2 * w - 1, i + w - 1 })
                {
                    if (direct[far] < 0 || drive[far] - direct[far] < 4 * 400) continue;
                    if (gains.Contains(far - 1) || gains.Contains(far + 1) ||
                        gains.Contains(far - w) || gains.Contains(far + w))
                        return HasFlankSupply(wing, closed, drive, direct);
                    gains.Add(far);
                }
                return false;
            }

            // A shoulder can itself become a full barrier after another group
            // closes a bypass. Recheck its supply using the same breach rule.
            bool HasFlankSupply(HashSet<int> wing, bool[] closed, int[] drive, int[] direct)
            {
                int[] foot = null;
                foreach (var obj in OpeningPrizes())
                {
                    var prize = Bounds(obj);
                    if (PrizeCost(direct, prize, false) > PrizeLimit(prize) * 400 ||
                        !Delayed(direct, drive, prize, false, 8, 30)) continue;
                    foot ??= RushField(closed, true);
                    if (OpensShortcut(wing, prize, closed, drive, foot) &&
                        !TryBreachSupply(wing, closed, prize, allowPlacement: false)) return false;
                }
                return true;
            }

            bool HasRockPass(HashSet<int> wing, HashSet<int> main, int[] drive)
            {
                var lane = new HashSet<int>();
                foreach (int i in wing)
                foreach (int step in new[] { -1, 1, -w, w })
                for (int n = 1; n <= 6; n++)
                {
                    int t = i + step * n;
                    if (wing.Contains(t)) break;
                    if (main.Contains(t))
                    {
                        if (n >= 3)
                            for (int j = 1; j < n; j++) lane.Add(i + step * j);
                        break;
                    }
                    if (t < 0 || t >= drive.Length || map.classes[t] == (int)ZClass.Road || AccessCost(drive, t % w, t / w) < 0) break;
                }
                // Two adjacent vehicle anchors demonstrate a manoeuvre, as
                // opposed to a line of individually reachable ground cells.
                bool Fits(int t) => lane.Contains(t) && lane.Contains(t + 1) &&
                    lane.Contains(t + w) && lane.Contains(t + w + 1) && drive[t] >= 0;
                return lane.Count >= 6 && lane.Any(t => Fits(t) && (Fits(t + 1) || Fits(t + w)));
            }

            bool ValidRidgeLayout(bool allowFlankOnly) =>
                HasUsefulGuardGuns() && OzPortfolioMap.ValidGrid(map) && CanReachObjectives() &&
                HasBalancedDeployment() && HasWorkingBridges() && HasTerritoryValue() &&
                HasServedFlanks() && HasMeaningfulWetTerrain() &&
                (jungleCliffArt.Count == 0 || TerrainChangesApproach(jungleCliffArt.Keys.ToHashSet())) &&
                (allowFlankOnly || HasActiveCenter()) && ValidateSpecialty();

            static HashSet<int> SupportedBody(HashSet<int> cells, int stride)
            {
                var body = new HashSet<int>();
                foreach (int t in cells)
                    if (cells.Contains(t + 1) && cells.Contains(t + stride) && cells.Contains(t + stride + 1))
                    {
                        body.Add(t); body.Add(t + 1); body.Add(t + stride); body.Add(t + stride + 1);
                    }
                return body;
            }

            void AddRockPair(HashSet<int> cells)
            {
                foreach (int i in cells.OrderBy(t => t))
                {
                    map.objects.Add(Item(7, 1, i % w, i / w - 2));
                    int other = Mirror(i);
                    map.objects.Add(Item(7, 1, other % w, other / w - 2));
                }
            }

            // Follow an unequal pair of arms around an objective. Short steps
            // in the normal direction make hooks, coves and oblique deflections.
            HashSet<int> TraceRidge(int at, Footprint prize, bool[] free, int variant)
            {
                int x = at % w, y = at / w;
                int dx = prize.X - x, dy = prize.Y - y;
                bool horizontal = Math.Abs(dy) > Math.Abs(dx);
                if (variant % 3 == 2) horizontal = !horizontal;
                int turn = (horizontal ? dy : dx) < 0 ? -1 : 1;
                int style = random.Next(4), phase = random.Next(6);
                var cells = new HashSet<int>();
                var keep = prize.Inflate(3);
                foreach (int sign in new[] { -1, 1 })
                {
                    int length = 7 + random.Next(11), elbow = 3 + random.Next(4);
                    for (int n = 0; n <= length; n++)
                    {
                        int along = sign * n;
                        int bend = style switch
                        {
                            0 => Math.Max(0, n - elbow),
                            1 => sign * (n / 2),
                            2 => sign * Math.Min(n / 2, 3) - Math.Max(0, n - 8),
                            _ => (int)Math.Round(2 * Math.Sin((sign * n + phase) * .42))
                        };
                        if (style == 0 && n > elbow) along = sign * (elbow + (n - elbow) / 4);
                        int a = x + (horizontal ? along : turn * bend);
                        int b = y + (horizontal ? turn * bend : along);
                        int radius = n < length - 2 && (n + phase) % 7 < 4 ? 2 : 1;
                        for (int j = b - radius; j < b + radius; j++)
                        for (int i = a - radius; i < a + radius; i++)
                        {
                            if (i < 4 || i >= w - 5 || j < 4 || j >= cy - 1 ||
                                keep.Intersects(new Footprint(i, j, 2, 2))) continue;
                            int t = Index(i, j);
                            if (!free[t] || !free[t + 1] || !free[t + w] || !free[t + w + 1]) continue;
                            cells.Add(t); cells.Add(t + 1); cells.Add(t + w); cells.Add(t + w + 1);
                        }
                    }
                }
                return LargestConnectedPocket(cells);
            }
        }
    }
}

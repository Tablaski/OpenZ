// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal static partial class OzPortfolioGenerator
    {
        sealed partial class Layout
        {
            // Jungle routes run along and between wet fingers. Retain the bridge
            // abutments and the road skeleton while breaking up the broad basins.
            void ShapeMarsh()
            {
                var keep = new HashSet<int>(protectedClearance);
                foreach (var b in Bridges)
                {
                    var box = Bounds(b).Inflate(3);
                    for (int j = Math.Max(0, box.Y); j < Math.Min(h, box.Bottom); j++)
                    for (int i = Math.Max(0, box.X); i < Math.Min(w, box.Right); i++)
                        keep.Add(Index(i, j));
                }
                int phase = random.Next(49);
                bool through = landform is Landform.MarshReach or Landform.Confluence;
                int depth = 3 + random.Next(3);
                var draft = (int[])map.classes.Clone();
                int[] offsets = { -1, 1, -w, w };
                for (int y = 3; !through && y < cy; y++)
                for (int x = 3; x < w - 3; x++)
                {
                    int t = Index(x, y);
                    if (keep.Contains(t) || draft[t] != (int)ZClass.Water) continue;
                    int width = depth + (int)Math.Round(1.8 * Math.Sin((x + y + phase) * .46) +
                        Math.Cos((x - y) * .71));
                    foreach (int d in offsets)
                    {
                        bool dry = false;
                        for (int k = 1; k <= width && k < Math.Min(Math.Min(x, w - x), y); k++)
                            if (draft[t + d * k] <= (int)ZClass.Road) { dry = true; break; }
                        if (!dry) continue;
                        map.classes[t] = map.classes[Mirror(t)] = (int)ZClass.Ground;
                        break;
                    }
                }

                // Separate catchments on the two wings. A fork can either meet
                // the main course or leave a dry neck between its two ends.
                int side = random.Next(2) == 0 ? 1 : -1;
                int pairs = through || random.Next(3) == 0 ? 1 : 2;
                for (int n = 0; n < pairs; n++, side = -side)
                {
                    int x = cx + side * (w / 5 + random.Next(Math.Max(2, w / 8)));
                    int y = h / 5 + random.Next(Math.Max(2, h / 7));
                    double angle = random.Next(4) * Math.PI / 4 + random.Next(4) * .15;
                    int length = Math.Min(31, w / 7 + random.Next(10));
                    Arm(x, y, angle, length, 2);
                    Arm(x, y, angle + 2.4, length - 4, 2);
                    Arm(x, y, angle - 1.65, length / 2 + 6, 2);
                }

                // Recesses cut into wide banks without pinching off the
                // waterway. Every cut keeps a connected wet path around it.
                var shore = new List<(int Tile, int Inward)>();
                for (int y = 6; y < cy - 1; y++)
                for (int x = 6; x < w - 6; x++)
                {
                    int t = Index(x, y);
                    if (!IsWetTile(t) || keep.Contains(t)) continue;
                    foreach (int d in offsets)
                    {
                        if (map.classes[t - d] != (int)ZClass.Ground || !IsWetTile(t + d)) continue;
                        shore.Add((t, d));
                        break;
                    }
                }
                // Vary spacing along the bank, independent of later object rolls.
                int skip = phase % 6;
                foreach (var (t, d) in shore)
                {
                    if (skip-- > 0) continue;
                    int rhythm = (t * 73 + phase * 101) % 29;
                    skip = 4 + rhythm % 5;
                    int sideStep = Math.Abs(d) == 1 ? w : 1;
                    for (int n = 0; n < 3 + rhythm % 6; n++)
                    {
                        int i = t + n * d;
                        if (!CanCut(i, d, sideStep)) break;
                        Dry(i);
                        if (n < 2 + rhythm % 4)
                        {
                            int bank = i + sideStep;
                            if (CanCut(bank, d, sideStep)) Dry(bank);
                        }
                    }
                }

                bool CanCut(int i, int d, int sideStep)
                {
                    int x = i % w, y = i / w;
                    if (x < 5 || x >= w - 5 || y < 5 || y >= cy - 1 || keep.Contains(i) ||
                        !IsWetTile(i) || map.classes[i - d] != (int)ZClass.Ground) return false;
                    return IsWetTile(i + d) && IsWetTile(i + d + sideStep) && IsWetTile(i + d - sideStep) &&
                        IsWetTile(i + 2 * d);
                }

                void Dry(int i) => map.classes[i] = map.classes[Mirror(i)] = (int)ZClass.Ground;

                void Arm(double x, double y, double angle, int length, int size)
                {
                    double heading = angle;
                    for (int step = 0; step < length; step++)
                    {
                        if ((step == length / 3 || step == length * 3 / 4) && size == 2)
                            Arm(x, y, heading + (step == length / 3 ? 1.4 : -1.4), 9 + random.Next(7), 1);
                        if (step % 4 == 0) heading = angle + (random.Next(9) - 4) * .24;
                        x += Math.Cos(heading);
                        y += Math.Sin(heading);
                        int radius = Math.Max(1, size + random.Next(2) - 1 - (step * 4 > 3 * length ? 1 : 0));
                        int a = (int)Math.Round(x), b = (int)Math.Round(y);
                        for (int j = b - radius; j <= b + radius; j++)
                        for (int i = a - radius; i <= a + radius; i++)
                        {
                            if (i < 6 || j < 6 || i >= w - 6 || j >= h - 6 ||
                                (i - a) * (i - a) + (j - b) * (j - b) > radius * radius + 1) continue;
                            int t = Index(i, j);
                            if (reserved[t] || keep.Contains(t) || map.classes[t] != (int)ZClass.Ground) continue;
                            // Keep a dry bank between the fork and the original crossing.
                            // Read the draft so adjacent cells of the new fork can still join.
                            if (through && (Channel(t - 1) || Channel(t + 1) ||
                                Channel(t - w) || Channel(t + w))) continue;
                            map.classes[t] = map.classes[Mirror(t)] = (int)ZClass.Water;
                        }
                    }
                }

                bool Channel(int tile) => draft[tile] is (int)ZClass.Water or (int)ZClass.DeepWater;
            }
        }
    }
}

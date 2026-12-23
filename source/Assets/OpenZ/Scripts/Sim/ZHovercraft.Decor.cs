using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    // Decorations have physical bases, not a solid canopy. The count is separate from
    // objBlocked: losing a trunk must never open another prop, a cliff, or a wreck.
    public sealed partial class ZPathFinder
    {
        readonly struct Foot
        {
            public readonly double x, y, radius;
            public Foot(double x, double y, double radius) { this.x = x; this.y = y; this.radius = radius; }
        }

        int[,] hoverCover;
        readonly Dictionary<int, Foot> hoverFeet = new Dictionary<int, Foot>();
        int nextScenery;
        bool hoverDirty;
        internal bool HasHoverGrid => hoverG != null;

        void ClearHoverFeet()
        {
            hoverCover = null;
            nextScenery = 0;
            hoverDirty = false;
            hoverFeet.Clear();
        }

        // Rule objects have positive IDs. Non-targetable scenery gets a local,
        // negative handle. Retain the original foot even if the prop falls over.
        internal int AddHoverFoot(double x, double y, double radius, int objectId = 0)
        {
            if (!(radius > 0) || x < 0 || y < 0 || x >= WidthPix || y >= HeightPix) return 0;
            int id = objectId > 0 ? objectId : --nextScenery;
            if (hoverFeet.ContainsKey(id)) return id;
            var foot = new Foot(x, y, radius);
            hoverFeet.Add(id, foot);
            if (hoverCover == null) hoverCover = new int[W, H];
            RasterFoot(foot, 1);
            return id;
        }

        internal void RemoveHoverFoot(int id)
        {
            if (id == 0 || !hoverFeet.TryGetValue(id, out var foot)) return;
            hoverFeet.Remove(id);
            RasterFoot(foot, -1);
        }

        void RasterFoot(Foot f, int change)
        {
            // All distances in rule pixels. TileOk already tests the 2x2 hull.
            int x0 = Math.Max(0, (int)Math.Floor((f.x - f.radius) / 16.0));
            int y0 = Math.Max(0, (int)Math.Floor((f.y - f.radius) / 16.0));
            int x1 = Math.Min(W - 1, (int)((f.x + f.radius) / 16.0));
            int y1 = Math.Min(H - 1, (int)((f.y + f.radius) / 16.0));
            for (int j = y0; j <= y1; ++j)
            for (int i = x0; i <= x1; ++i)
            {
                double dx = Math.Max(0.0, Math.Abs(i * 16 + 8 - f.x) - 8.0);
                double dy = Math.Max(0.0, Math.Abs(j * 16 + 8 - f.y) - 8.0);
                if (dx * dx + dy * dy >= f.radius * f.radius) continue;
                int before = hoverCover[i,j];
                hoverCover[i,j] += change;
                if (hoverG == null || (before == 0) == (hoverCover[i,j] == 0)) continue;
                bool free = hoverG[i,j].passable;
                HoverUpdate(i, j);
                if (free == hoverG[i,j].passable || hoverDirty) continue;
                hoverDirty = true;
                Version++;
            }
        }

        internal void FlushHoverFeet()
        {
            if (!hoverDirty) return;
            BuildRegions(hoverG, hoverRegion);
            hoverDirty = false;
        }

        // A vehicle can start embedded at a factory exit or after a map change.
        // Leave the overlap by the near side. Do not trade it for a new overlap.
        internal bool HoverEntersFoot(int fromX, int fromY, int toX, int toY, int w, int h,
                                      out int hitX, out int hitY)
        {
            hitX = hitY = 0;
            if (hoverCover == null) return false;
            int i0 = Math.Max(0, (toX + 1) >> 4), i1 = Math.Min(W - 1, (toX + w - 2) >> 4);
            int j0 = Math.Max(0, (toY + 1) >> 4), j1 = Math.Min(H - 1, (toY + h - 2) >> 4);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                if (hoverCover[i,j] == 0) continue;
                int x = i << 4, y = j << 4;
                // Squared distance to the cell centre must not decrease.
                int dx = fromX + w / 2 - x - 8, dy = fromY + h / 2 - y - 8;
                int ex = toX + w / 2 - x - 8, ey = toY + h / 2 - y - 8;
                if (fromX + w - 1 > x && fromY + h - 1 > y && fromX + 1 < x + 16 && fromY + 1 < y + 16
                    && ex * ex + ey * ey >= dx * dx + dy * dy) continue;
                hitX = x; hitY = y;
                return true;
            }
            return false;
        }
    }

    public sealed partial class ZWorld
    {
        bool mapComplete, hoverTreesRead;

        // Only sample the tree index once all original map IDs, tree tiles and
        // destructible details exist. An early HoverEnable can precede them.
        internal void BindHoverTrees()
        {
            if (hoverTreesRead || !mapComplete || !Path.HasHoverGrid) return;
            hoverTreesRead = true;
            int n = HeavyTreeCount;
            for (int i = 0; i < n; ++i)
            {
                var o = HeavyTreeAt(i, out double x, out double y);
                if (HeavyTreeStanding(o)) Path.AddHoverFoot(x, y, HeavyTrunkPx, o.Id);
            }
            Path.FlushHoverFeet();
        }
    }
}

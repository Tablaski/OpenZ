// OpenZ (GPL-3.0). Use amphibious routes for isolated flags.
using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public sealed partial class ZBot
    {
        bool mapHasWater;

        // Both components must use the live map, including the current bridges.
        // Look for a hull-sized arrival within flag contact range, not a dot on the far bank.
        bool CanSailFrom(int x, int y, ZObject f, int grid)
        {
            var reach = W.Pathing?.Reach;
            if (reach == null) return false;
            // The hover grid is normally created when the first craft spawns.
            // A factory deciding whether to build the first one needs it now.
            if (grid == ZPathFinder.GridHover) W.Path.HoverEnable(W);
            using (W.Path.Kind(grid))
            {
                var (sx, sy) = ZReach.FootTileAt(x, y, false);
                int home = reach.Comp(sx, sy, false, false);
                if (home < 0 || !reach.Nearest(f.CenterX, f.CenterY, false, false, home, out int nx, out int ny, 2)) return false;
                return Math.Abs(nx - f.CenterX) < 24 && Math.Abs(ny - f.CenterY) < 24;
            }
        }

        bool WaterOnly(int x, int y, ZObject f)
        {
            return mapHasWater && f.Type == "flag" && !Gone(f) && !W.AreAllied(Team, f.Owner) &&
                !CanSailFrom(x, y, f, ZPathFinder.GridZod) && CanSailFrom(x, y, f, ZPathFinder.GridHover);
        }

        internal bool HoverFlag(ZObject u, ZObject f)
        {
            if (!u.HoverCrewed || !mapHasWater) return false;
            var ground = W.Map.ClassAt(u.CenterX >> 4, u.CenterY >> 4);
            // Once at sea every flag looks inaccessible to a land unit.
            // Compare with our fort and let ordinary matching handle the rest.
            if (ground == ZClass.Water || ground == ZClass.DeepWater)
            {
                foreach (var b in W.Objects)
                    if (b.Owner == Team && b.IsFort && !Gone(b) && b.GetCreationMovePoint(out int x, out int y))
                        return !CanSailFrom(x, y, f, ZPathFinder.GridZod) &&
                            CanSailFrom(u.CenterX, u.CenterY, f, ZPathFinder.GridHover);
                return false;
            }
            return WaterOnly(u.CenterX, u.CenterY, f);
        }

        // Only a vehicle factory with a genuine water objective can reserve a build.
        // Finish a committed build. One craft on the field or in a queue is enough.
        internal string HoverPick(ZObject b, string pick)
        {
            if (!mapHasWater || !W.CampaignVehicles || b.Type != "vehicle_factory" ||
                b.Destroyed || !ZBuildLists.InList(b, ZHovercraft.Type)) return pick;
            bool committed = b.Building && W.Time > b.BInit + 3;
            if (committed && b.CurUnit == ZHovercraft.Type) return b.CurUnit;
            if (b.Queue.Count != 0 || !b.GetCreationMovePoint(out int x, out int y)) return pick;
            foreach (var other in W.Objects)
            {
                if (other == b || Gone(other)) continue;
                // Give infantry time to claim a free nearby boat on the opening.
                if (W.Time < 60 && other.IsHovercraft && other.CanBeEntered() && Dist(b, other) < 400) return pick;
                if (other.Owner != Team) continue;
                if (other.HoverCrewed || (other.IsProducer &&
                    ((other.Building && other.CurUnit == ZHovercraft.Type) || other.Queue.Contains(ZHovercraft.Type)))) return pick;
            }
            foreach (var f in W.Flags)
                if (WaterOnly(x, y, f)) return committed ? b.CurUnit : ZHovercraft.Type;
            return pick;
        }

        // Give a nearby crossing to an idle hovercraft before a slower infantry
        // group claims it. Do not recall a fighter, override repairs or add orders
        // to the difficulty budget. A nearby defence still takes precedence.
        void HoverCrossings(List<ZObject> units, List<ZObject> targets)
        {
            if (!mapHasWater) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.HoverCrewed || u.Stunned || u.AttackObject != null || u.Waypoints.Count != 0 ||
                    u.CpuRepairHeld || u.CpuDefendHeld || u.StrikeHeld) continue;
                var choices = AI(u);
                var near = Nearest(u, choices);
                if (near == null) continue;
                double best = Dist(u, near) * 1.5 + 96;
                ZObject flag = null;
                foreach (var t in choices)
                {
                    if (t.Type != "flag") continue;
                    double d = Dist(u, t);
                    if (d >= best || !HoverFlag(u, t)) continue;
                    best = d; flag = t;
                }
                if (flag == null) continue;
                int before = Orders;
                Command(u, flag);
                if (Orders == before && !u.CpuDefendHeld) continue;
                foreach (var t in targets) AI(t).Remove(u);
                units.RemoveAt(i--);
                if (Orders != before) foreach (var other in units) AI(other).Remove(flag);
            }
        }
    }
}

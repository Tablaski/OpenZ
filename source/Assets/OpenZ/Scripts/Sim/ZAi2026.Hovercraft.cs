using System;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        public bool UseAi2026Hovercraft { get; set; } = true;
    }

    public partial class ZObject
    {
        internal double HoverLaunchDelay => IsMoving ? 0 : SpinUp / 2;
    }

    internal sealed partial class ZAi2026
    {
        bool? waterOnMap;

        bool HoverObjective(ZObject flag) => flag.Type == "flag" && !world.AreAllied(team, flag.Owner) &&
            world.CanCaptureFlag(team, flag) && !assigned.ContainsKey(flag.Id) && !IsEnemyDedicatedOpeningFlag(flag);

        // A live bridge counts as a land connection. Check the entire hull at flag contact.
        bool CanLandAt(int x, int y, ZObject flag, int grid)
        {
            if (grid == ZPathFinder.GridHover) world.Path.HoverEnable(world);
            using var kind = world.Path.Kind(grid);
            var reach = world.Pathing.Reach;
            var (sx, sy) = ZReach.FootTileAt(x, y, false);
            int component = reach.Comp(sx, sy, false, false);
            return component >= 0 && reach.Nearest(flag.CenterX, flag.CenterY, false, false, component,
                out int px, out int py, 2) && Math.Abs(px - flag.CenterX) < 16 + flag.WidthPix / 2 &&
                Math.Abs(py - flag.CenterY) < 16 + flag.HeightPix / 2;
        }

        bool CanSupplyCrossing(ZObject factory, ZObject flag) =>
            factory.GetCreationMovePoint(out int x, out int y) && CanLandAt(x, y, flag, ZPathFinder.GridHover);

        bool PlanHoverProduction(ZObject factory, ZObject enemy, out bool replaceRepeat)
        {
            replaceRepeat = false;
            if (!world.UseAi2026Hovercraft || !world.CampaignVehicles || world.Pathing == null ||
                !factory.IsFort && factory.Type != "vehicle_factory" || enemy != null || homeThreatened ||
                factory.Destroyed || !world.DuelAllowsUnit(ZHovercraft.Type) || !ZBuildLists.InList(factory, ZHovercraft.Type) ||
                !(waterOnMap ??= Array.Exists(world.Map.classes, t => t == (int)ZClass.Water || t == (int)ZClass.DeepWater)) ||
                !factory.GetCreationMovePoint(out int x, out int y)) return false;
            if (factory.Queue.Count != 0 && (ZWorld.FifoQueueDeviation || factory.Queue.Count != 1 ||
                factory.Queue[0] != factory.CurUnit)) return false;

            bool queue = factory.Building && factory.ProductionTimeLeft <= 9;
            if (factory.Building && !queue && factory.CurUnit != ZHovercraft.Type &&
                (factory.CurUnit is not ("jeep" or "grunt") || world.Time - factory.BInit > 3)) return false;
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            foreach (var flag in objectives)
            {
                if (!HoverObjective(flag) || CanLandAt(x, y, flag, ZPathFinder.GridZod) ||
                    !CanLandAt(x, y, flag, ZPathFinder.GridHover)) continue;
                if (units.Exists(u => u.HoverCrewed && CanLandAt(u.CenterX, u.CenterY, flag, ZPathFinder.GridHover)) ||
                    producers.Exists(b => b != factory && (b.CurUnit == ZHovercraft.Type || b.Queue.Contains(ZHovercraft.Type)) &&
                        CanSupplyCrossing(b, flag))) continue;
                if (factory.CurUnit == ZHovercraft.Type) return true;
                return level == ZBotDifficulty.Zod ? RecordZodProduction(factory, ZHovercraft.Type, queue) :
                    queue ? orders.QueueProduction(factory, ZHovercraft.Type) : orders.Production(factory, ZHovercraft.Type);
            }
            // The producer can restart the same chassis automatically when no next order exists.
            replaceRepeat = factory.Building && factory.CurUnit == ZHovercraft.Type && factory.BuiltCount > 0 &&
                world.Time - factory.BInit <= 3 && !factory.RepeatQueue &&
                units.Exists(u => u.HoverCrewed && CanLandAt(x, y, u, ZPathFinder.GridHover));
            return false;
        }

        void PlanHoverCrossings()
        {
            if (!world.UseAi2026Hovercraft || homeThreatened || world.Pathing == null || home == null ||
                !home.GetCreationMovePoint(out int x, out int y)) return;
            foreach (var unit in units)
            {
                if (!unit.HoverCrewed || !CanPlanUnit(unit) || unit.Waypoints.Count != 0 || unit.AttackObject != null ||
                    unit == fortReserve || HasCommittedFormation(unit) || WithdrawalInProgress(unit) ||
                    OpeningIdle(unit) || UnderActiveFire(unit)) continue;
                double best = double.PositiveInfinity;
                ZObject target = null;
                foreach (var flag in objectives)
                {
                    if (!HoverObjective(flag) || InWithdrawalArea(unit, flag.CenterX, flag.CenterY) ||
                        CanLandAt(x, y, flag, ZPathFinder.GridZod) ||
                        !CanLandAt(unit.CenterX, unit.CenterY, flag, ZPathFinder.GridHover) ||
                        !CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double eta) ||
                        eta >= best || !CanCompleteFlagRun(unit, flag, eta)) continue;
                    target = flag;
                    best = eta;
                }
                if (target != null) Issue(unit, target, WpMode.Move, reason: "Cross water to an isolated flag");
            }
        }

        // Test the pursuer's reachable firing positions, including the near bank and bridge decks.
        bool BeyondPursuit(ZObject unit, ZObject threat, int x, int y)
        {
            var reach = world.Pathing.Reach;
            bool robot = threat.IsRobot, armed = threat.HasExplosives();
            int range = threat.RangeTo(unit);
            if (ZAiGeometry.DistanceSquared(threat, x, y) <= (long)range * range) return false;
            using var kind = world.Path.Kind(world.GridKindOf(threat));
            int component = reach.UnitComp(threat, armed);
            if (component < 0 || reach.PointOk(x, y, robot, armed, component)) return false;
            int margin = range + threat.WidthPix / 2;
            return !reach.Nearest(x, y, robot, armed, component, out int px, out int py, (margin + 15) / 16 + 1) ||
                SquaredDistance(px, py, x, y) > (long)margin * margin;
        }

        bool InterceptedBeforeCrossing(ZObject unit, ZObject threat, int x, int y)
        {
            var route = ObjectiveRoute(unit, x, y);
            if (route == null) return true;
            for (int i = 1; i < route.Count; i++)
            {
                var a = route[i - 1];
                var b = route[i];
                int steps = (int)Math.Ceiling(Math.Sqrt(SquaredDistance(a.X, a.Y, b.X, b.Y)) / 16);
                for (int step = 1; step <= steps; step++)
                {
                    double fraction = (double)step / steps;
                    int px = a.X + (int)Math.Round((b.X - a.X) * fraction);
                    int py = a.Y + (int)Math.Round((b.Y - a.Y) * fraction);
                    double eta = unit.HoverLaunchDelay + a.Time + (b.Time - a.Time) * fraction;
                    if (TimeToThreatenPosition(threat, unit, px, py, eta) <= eta) return true;
                }
            }
            return false;
        }

        bool FindHoverRefuge(ZObject unit, ZObject threat, out int bestX, out int bestY)
        {
            bestX = bestY = 0;
            if (!world.UseAi2026Hovercraft || !unit.HoverCrewed || !threat.CanMove || threat.IsHovercraft ||
                world.Pathing == null || !threat.CanAttackObject(unit)) return false;
            double best = double.PositiveInfinity;
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            for (int ring = 0; ring <= 1; ring++)
            for (int i = 0; i < 8; i++)
            {
                int distance = 92 + ring * (threat.RangeTo(unit) + threat.WidthPix / 2);
                int x = unit.CenterX + (int)Math.Round(distance * Math.Cos(i * Math.PI / 4));
                int y = unit.CenterY + (int)Math.Round(distance * Math.Sin(i * Math.PI / 4));
                if (world.Map.ClassAt(x >> 4, y >> 4) is not (ZClass.Water or ZClass.DeepWater) ||
                    ZAiGeometry.DistanceSquared(threat, x, y) <= ZAiGeometry.DistanceSquared(threat, unit.CenterX, unit.CenterY) ||
                    !Reachable(unit, x, y) || !BeyondPursuit(unit, threat, x, y) ||
                    RetreatExposure(unit, threat, x, y) > 0) continue;
                double leg = SalvageTravel(unit, x, y, before: best);
                if (!double.IsFinite(leg)) continue;
                double turn = unit.HoverLaunchDelay, eta = leg + turn;
                if (eta >= best || InterceptedBeforeCrossing(unit, threat, x, y) || !HasRetreatExit(unit, threat, x, y)) continue;
                double damage = ObjectivePathDamage(unit, x, y, leg) + RouteDamage(unit, unit.CenterX, unit.CenterY, turn)
                    + IncomingEscapeBlast(world.PendingMissiles, unit, x, y, eta)
                    + IncomingEscapeBlast(world.QueuedMissiles, unit, x, y, eta);
                if (damage >= unit.Health * .85) continue;
                best = eta; bestX = x; bestY = y;
            }
            return double.IsFinite(best);
        }
    }
}

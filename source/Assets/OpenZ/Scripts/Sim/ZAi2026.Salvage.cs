using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly HashSet<int> contestedSalvage = new HashSet<int>();
        readonly Dictionary<int, (ZObject Target, double Until)> salvageGuards = new Dictionary<int, (ZObject, double)>();
        readonly List<int> finishedGuards = new List<int>();

        bool PreciseSalvage => level == ZBotDifficulty.Zod;
        double SalvageMargin => PreciseSalvage ? .25 : level == ZBotDifficulty.Skilled ? .65 : .9;

        static bool SalvageTarget(ZObject target) => target != null && Alive(target) && target.CanBeEntered() &&
            !target.IsTowerGun && target.Type != "crane" && target.U != null && target.U.Damage > 0;

        bool PlansSalvage(ZObject target) =>
            InitialRush ? RushObjective(target) && target.Type != "flag" :
                SalvageTarget(target) && Occasion(target.Id, 0, 19) < tuning.SalvageChance;

        internal bool AllowsPassiveBoarding(ZObject target) => target.Type != "crane" && !PlansSalvage(target);

        static bool SalvageOrder(ZObject unit, ZObject target, WpMode mode) =>
            unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == mode && unit.Waypoints[0].refId == target.Id;

        bool HoldingSalvageOrder(ZObject unit) =>
            salvageGuards.ContainsKey(unit.Id) ||
            unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack &&
            SalvageTarget(world.Get(unit.Waypoints[0].refId));

        bool ReviewSalvageTarget(ZObject target)
        {
            // Distant equipment remains available to the planner every two seconds.
            // Revalidate live orders and nearby opportunities on every tactical pass.
            if (!PreciseSalvage || !AfterOpening || (target.Id + flagReview) % ReviewPeriod(8) == 0) return true;
            foreach (var ally in allies)
            {
                if (ally.Waypoints.Count != 0 && ally.Waypoints[0].refId == target.Id ||
                    salvageGuards.TryGetValue(ally.Id, out var guard) && guard.Target == target) return true;
                if (ally.Owner != team || ally.IsMinion || !ally.IsMobile) continue;
                double reach = 96 + 5 * RushSpeed(ally) * ZConst.ROAD_SPEED + (ally.IsRobot ? 0 : ally.AttackRadius);
                if (ZAiGeometry.DistanceSquared(ally, target.CenterX, target.CenterY) <= reach * reach) return true;
            }
            return false;
        }

        bool ObstructsFortExit(ZObject target)
        {
            if (level != ZBotDifficulty.Zod || target.Kind != ZKind.Vehicle || target.Owner != Team.Neutral ||
                home == null || !home.GetCreationPoint(out int x, out int y) ||
                !home.GetCreationMovePoint(out _, out int exitY)) return false;
            if (!units.Exists(u => u.PathMode == WpMode.ForceMove && u.Waypoints[0].x == x &&
                u.Waypoints[0].y == exitY)) return false;
            return target.LocX <= x && target.LocX + target.WidthPix > x &&
                target.LocY <= Math.Max(y, exitY) && target.LocY + target.HeightPix > Math.Min(y, exitY);
        }

        void ClearFortExit(ZObject target)
        {
            double boarding = double.PositiveInfinity;
            foreach (var ally in allies)
            {
                if (SalvageOrder(ally, target, WpMode.Attack)) return;
                if (!SalvageOrder(ally, target, WpMode.Enter)) continue;
                if (ally.Owner != team) return;
                boarding = Math.Min(boarding, BoardEta(ally, target, false));
            }
            foreach (var gun in allies)
            {
                if (gun.Owner != team || gun.Kind != ZKind.Cannon || gun.AttackObject != null ||
                    gun.Stunned || !gun.CanAttackObject(target) || !gun.WithinAttackRadius(target) ||
                    !SafeShot(gun, target) ||
                    SalvageFireTime(gun, target, ZAiGeometry.Distance(gun, target), 0) >= boarding ||
                    !Issue(gun, target, WpMode.Attack, urgent: true,
                        reason: "Clear an abandoned vehicle from the fort exit")) continue;
                foreach (var unit in units)
                    if (SalvageOrder(unit, target, WpMode.Enter)) StopSalvage(unit, target);
                return;
            }
        }

        void ReviewDriverLoss()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome) return;
            foreach (var target in objectives)
                if (SalvageTarget(target) && ObstructsFortExit(target)) ClearFortExit(target);
            foreach (var target in objectives)
            {
                if (target.SnipedFrom != team || !SalvageTarget(target) || target.Owner != Team.Neutral) continue;
                var raider = FastestHostileBoarder(target, out double deadline);
                if (raider == null) continue;
                if (!raider.IsRunning && !raider.ShowDamaged && raider.Stamina >= .3 && ZWorld.CaptureRunDeviation &&
                    world.S.run_unit_speed > 1)
                    deadline -= Math.Min(raider.Stamina, deadline / world.S.run_unit_speed) * (world.S.run_unit_speed - 1);
                bool protectedClaim = false;
                foreach (var ally in allies)
                {
                    if (SalvageOrder(ally, target, WpMode.Attack) ||
                        ally.IsRobot && (SalvageOrder(ally, target, WpMode.Enter) ||
                            ally.Owner == team && SalvageAvailable(ally, true)) &&
                        BoardEta(ally, target, false, deadline) + SalvageMargin < deadline)
                    {
                        protectedClaim = true;
                        break;
                    }
                }
                if (protectedClaim) continue;
                foreach (var unit in units)
                {
                    if (unit.Kind != ZKind.Vehicle || !unit.DamageIsMissile || unit.HumanDirectOrder ||
                        !SalvageAvailable(unit, true) || !unit.WithinAttackRadius(target) || unit.AiWeaponWait > 0 ||
                        unit.Damage < target.Health || IsFortGuard(unit) || WithdrawalInProgress(unit) ||
                        !CanDenySalvage(unit, target, deadline, Value(target.U) / 1500d, out _, out _)) continue;
                    if (Issue(unit, target, WpMode.Attack, urgent: true, reason: "Deny a sniped vehicle before hostile boarding"))
                    {
                        orders.Reserve(unit.Id);
                        break;
                    }
                }
            }
        }

        void PlanSalvage(bool contestedOnly = false)
        {
            if (contestedOnly || !AfterOpening)
            {
                contestedSalvage.Clear();
                ReleaseSalvageGuards();
            }
            if (!contestedOnly && InitialRush) return;
            ZObject bestUnit = null, bestTarget = null;
            WpMode bestMode = WpMode.None;
            bool bestSuicide = false;
            double bestScore = 0, guardArrival = 0;
            int guardX = 0, guardY = 0;

            foreach (var target in objectives)
            {
                if (target == sortieCannon || !SalvageTarget(target) || !contestedOnly && !PlansSalvage(target)) continue;
                if (ObstructsFortExit(target) && allies.Exists(a => SalvageOrder(a, target, WpMode.Attack))) continue;

                if (!contestedOnly && contestedSalvage.Contains(target.Id)) continue;
                if (!ReviewSalvageTarget(target))
                {
                    // Do not let a lower priority mission take an unchecked race.
                    contestedSalvage.Add(target.Id);
                    continue;
                }
                double quality = Math.Clamp(Value(target.U) / 1500, .35, 5) *
                    Math.Sqrt((double)target.Health / Math.Max(1, target.MaxHealth));
                var hostileCrew = FastestHostileBoarder(target, out double hostileEta);
                if (contestedOnly && hostileCrew == null) continue;
                ZObject capturer = null;
                double friendlyEta = double.PositiveInfinity, ownEta = double.PositiveInfinity, claimEta = double.PositiveInfinity;
                foreach (var ally in allies)
                {
                    bool claiming = SalvageOrder(ally, target, WpMode.Enter);
                    if (!ally.IsRobot || !claiming && PreciseSalvage &&
                        (ally.Owner != team || !SalvageAvailable(ally, contestedOnly))) continue;
                    double eta = BoardEta(ally, target, hostile: false,
                        before: claiming ? fortResponseDeadline : Math.Min(fortResponseDeadline, ownEta));
                    if (!double.IsFinite(eta)) continue;
                    if (claiming)
                    {
                        if (PreciseSalvage && ally.Owner == team && eta > hostileEta + SalvageMargin &&
                            !orders.IsReserved(ally.Id))
                        {
                            StopSalvage(ally, target);
                            continue;
                        }
                        claimEta = Math.Min(claimEta, eta);
                        if (AfterOpening && ally.Owner == team && eta + SalvageMargin < hostileEta) orders.Reserve(ally.Id);
                    }
                    bool available = ally.Owner == team && SalvageAvailable(ally, contestedOnly);
                    if (claiming || available || !PreciseSalvage) friendlyEta = Math.Min(friendlyEta, eta);
                    if (!available || eta >= ownEta) continue;
                    if (PreciseSalvage && hostileCrew == null &&
                        (2 + quality * 2) / (1 + eta / 5) < BestOpeningFlagScore(ally)) continue;
                    capturer = ally;
                    ownEta = eta;
                }
                double raceMargin = SalvageMargin / (1 + quality);
                bool friendlyWins = friendlyEta + raceMargin < hostileEta;
                bool friendlyClaim = claimEta < double.PositiveInfinity && claimEta <= ownEta + SalvageMargin;
                bool guarded = false, denying = false;
                foreach (var ally in allies)
                {
                    if (SalvageOrder(ally, target, WpMode.Move) ||
                        salvageGuards.TryGetValue(ally.Id, out var guard) && guard.Target == target)
                        guarded = true;
                    if (ally.Kind != ZKind.Vehicle || !SalvageOrder(ally, target, WpMode.Attack)) continue;
                    if (ally.Owner == team && (hostileCrew == null || friendlyWins ||
                        !CanDenySalvage(ally, target, hostileEta, quality, out _, out _)))
                        StopSalvage(ally, target);
                    if (AfterOpening && ally.Owner == team && hostileCrew != null && SalvageOrder(ally, target, WpMode.Attack))
                        orders.Reserve(ally.Id);
                    denying |= SalvageOrder(ally, target, WpMode.Attack);
                }

                if (hostileCrew != null || friendlyClaim || denying) contestedSalvage.Add(target.Id);
                if (denying) continue;
                if (capturer != null && ownEta + raceMargin < hostileEta && !friendlyClaim)
                {
                    Consider(capturer, target, WpMode.Enter, (2 + quality * 2) / (1 + ownEta / 5),
                        suicide: hostileCrew != null);
                    continue;
                }
                if (friendlyWins || hostileCrew == null || guarded) continue;

                foreach (var unit in units)
                {
                    if (unit.Kind != ZKind.Vehicle || !unit.CanAttack() || !SalvageAvailable(unit, contestedOnly)) continue;
                    // Travel at road speed with no reload is the best possible result.
                    double gap = Math.Max(0, ZAiGeometry.Distance(unit, target) - Math.Max(52, unit.RangeTo(target)) - 24);
                    double earliest = gap / (RushSpeed(unit) * ZConst.ROAD_SPEED);
                    if (earliest >= hostileEta || (2.5 + quality * 2) / (1 + earliest / 5) <= bestScore) continue;
                    bool canGuard = false;
                    if (double.IsPositiveInfinity(friendlyEta) && TrySalvageGuard(unit, target, hostileCrew, hostileEta,
                        out int x, out int y, out double arrive, out double stopBoarding))
                    {
                        canGuard = true;
                        double guardTime = PreciseSalvage ? stopBoarding : arrive;
                        Consider(unit, target, WpMode.Move, (2.5 + quality * 2) / (1 + guardTime / 5), x, y, arrive);
                    }
                    if ((!canGuard || PreciseSalvage) &&
                        CanDenySalvage(unit, target, hostileEta, quality, out double destroyTime, out bool trade))
                    {
                        Consider(unit, target, WpMode.Attack, (2 + quality * 2) / (1 + destroyTime / 5) * (trade ? .45 : 1),
                            suicide: HighValueRushEquipment(target));
                    }
                }
            }

            if (bestUnit == null) return;
            if (bestMode == WpMode.Move)
            {
                var move = ZWaypoint.Move(guardX, guardY);
                move.refId = bestTarget.Id;
                if (orders.Send(bestUnit, move, urgent: contestedOnly))
                    salvageGuards[bestUnit.Id] = (bestTarget, world.Time + guardArrival + 8);
            }
            else Issue(bestUnit, bestTarget, bestMode, urgent: contestedOnly, suicide: bestSuicide);

            void Consider(ZObject unit, ZObject target, WpMode mode, double score, int x = 0, int y = 0, double arrive = 0,
                bool suicide = false)
            {
                if (score <= bestScore) return;
                bestUnit = unit; bestTarget = target; bestMode = mode; bestScore = score;
                bestSuicide = suicide;
                guardX = x; guardY = y; guardArrival = arrive;
            }
        }

        void ReleaseSalvageGuards()
        {
            finishedGuards.Clear();
            foreach (var entry in salvageGuards)
            {
                var unit = world.Get(entry.Key);
                var guard = entry.Value;
                bool stillGuarding = unit != null && Alive(unit) && unit.Owner == team;
                if (stillGuarding && SalvageTarget(guard.Target) && world.Time < guard.Until && !EmergencyAtHome &&
                    (!PreciseSalvage || !sight.CanSee(guard.Target.CenterX, guard.Target.CenterY) ||
                        HostileCanBoardBy(guard.Target, double.PositiveInfinity)) &&
                    IncomingSalvageDamage(unit, unit.CenterX, unit.CenterY) * 2 < unit.Health * .65) continue;
                if (stillGuarding && SalvageOrder(unit, guard.Target, WpMode.Move))
                {
                    StopSalvage(unit, guard.Target);
                    if (SalvageOrder(unit, guard.Target, WpMode.Move)) continue;
                }
                finishedGuards.Add(entry.Key);
            }
            foreach (int id in finishedGuards) salvageGuards.Remove(id);
        }

        void StopSalvage(ZObject unit, ZObject target)
        {
            if (unit.CanOverwriteWP() && orders.Stop(unit, target)) orders.Reserve(unit.Id);
        }

        bool SalvageAvailable(ZObject unit, bool contested = false) => unit != sortieCrew && unit != diversionUnit &&
            !orders.IsReserved(unit.Id) && !salvageGuards.ContainsKey(unit.Id) && !unit.Stunned &&
            !unit.BehaviorDodging && unit.CanOverwriteWP() && InMicroFocus(unit) && !OpeningIdle(unit) &&
            (contested || !homeThreatened || ZAiGeometry.DistanceSquared(unit, home.CenterX, home.CenterY) > 300L * 300) &&
            (unit.Waypoints.Count == 0 || unit.Waypoints[0].mode == WpMode.Move ||
                unit.Waypoints[0].mode == WpMode.Agro ||
                unit.Waypoints[0].mode == WpMode.Attack && !HoldingSalvageOrder(unit));

        void ReviewJeepUpgrades()
        {
            if (!ZWorld.VehicleExitDeviation) return;
            foreach (var jeep in units)
            {
                if (jeep.Type != "jeep" || !InMicroFocus(jeep) || !CanPlanUnit(jeep) ||
                    HasCommittedFormation(jeep) || IsFortGuard(jeep) || WithdrawalInProgress(jeep) ||
                    ClosingOnProductionFlag(jeep)) continue;
                bool zod = level == ZBotDifficulty.Zod;
                var denial = zod && jeep.Waypoints.Count == 1 && jeep.Waypoints[0].mode == WpMode.Attack
                    ? world.Get(jeep.Waypoints[0].refId) : null;
                if (jeep.AttackObject != null && jeep.AttackObject != denial ||
                    denial == null && jeep.Waypoints.Count > 0 && jeep.Waypoints[0].refId >= 0) continue;
                foreach (var tank in objectives)
                {
                    if (!IsTankThreat(tank) || !tank.CanBeEntered() || assigned.ContainsKey(tank.Id) ||
                        denial != null && tank != denial || ZAiGeometry.DistanceSquared(jeep, tank.CenterX, tank.CenterY) > 112 * 112 ||
                        (zod ? ZAiCombat.Power(tank) <= ZAiCombat.Power(jeep) : tank.Health <= jeep.Health) ||
                        !jeep.CanExitDriver(out _, out int x, out int y) || !SafeDriverTransfer(jeep, tank, x, y)) continue;
                    var driver = orders.Eject(jeep);
                    if (driver == null) break;
                    orders.Reserve(jeep.Id);
                    Issue(driver, tank, WpMode.Enter, urgent: true, reason: "Transfer the Jeep crew to an unclaimed tank");
                    break;
                }
            }
        }

        bool SafeDriverTransfer(ZObject jeep, ZObject tank, int x, int y)
        {
            // Check the short walk from the actual exit and leave room for the exposed jump.
            int dx = tank.CenterX - x, dy = tank.CenterY - y;
            double seconds = ZObject.DriverOutHoldTicks(jeep.Type) * ZConst.TICK +
                Math.Sqrt(dx * dx + dy * dy) / Math.Max(1, world.S.Unit(jeep.DriverType)?.move_speed ?? 1) + tuning.Tactics;
            for (int step = 0; step < 16; step++)
                if (!world.Path.TilePassable((x + dx * step / 16) >> 4, (y + dy * step / 16) >> 4, true)) return false;
            foreach (var enemy in enemies)
            {
                double reach = Math.Max(0, enemy.AiTravelSpeed) * seconds + enemy.RangeTo(jeep) + 32;
                if (ZAiGeometry.DistanceSquared(enemy, x, y) <= reach * reach ||
                    ZAiGeometry.DistanceSquared(enemy, tank.CenterX, tank.CenterY) <= reach * reach) return false;
            }
            return true;
        }

        static bool CanBoard(ZObject unit, ZObject target) =>
            unit.IsRobot && !unit.Stunned && Commandable(unit) && unit.EvilMayEnter(target);

        // Distance only selects the first probe. Obstacles can make a farther crew arrive sooner.
        bool HostileCanBoardBy(ZObject target, double deadline)
        {
            ZObject nearest = null;
            long bestDistance = long.MaxValue;
            foreach (var unit in enemies)
            {
                if (!CanBoard(unit, target)) continue;
                long distance = ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY);
                if (distance >= bestDistance) continue;
                nearest = unit;
                bestDistance = distance;
            }
            if (nearest == null) return false;
            if (InTime(nearest)) return true;
            foreach (var unit in enemies)
                if (unit != nearest && CanBoard(unit, target) && InTime(unit)) return true;
            return false;

            bool InTime(ZObject unit)
            {
                double eta = SalvageTravel(unit, target.CenterX, target.CenterY, boarding: true, before: deadline + ZConst.TICK);
                return double.IsFinite(eta) && eta <= deadline;
            }
        }

        ZObject FastestHostileBoarder(ZObject target, out double quickest)
        {
            ZObject best = null;
            quickest = double.PositiveInfinity;
            foreach (var unit in enemies)
            {
                double eta = BoardEta(unit, target, hostile: true, before: quickest);
                if (eta >= quickest) continue;
                best = unit; quickest = eta;
            }
            return best;
        }

        double BoardEta(ZObject unit, ZObject target, bool hostile, double before = double.PositiveInfinity)
        {
            if (!CanBoard(unit, target) || !hostile && unit.NoAutoEnter && !SalvageOrder(unit, target, WpMode.Enter))
                return double.PositiveInfinity;
            return SalvageTravel(unit, target.CenterX, target.CenterY, boarding: true, before: before);
        }

        double SalvageTravel(ZObject unit, int x, int y, bool boarding = false, double before = double.PositiveInfinity)
        {
            if (double.IsFinite(before))
            {
                if (before <= 0) return double.PositiveInfinity;
                // Optimistic straight-line bound, allowing for boarding, grid snapping and road speed.
                double speed = Math.Min(unit.AiFormationSpeedLimit, NaturalRushSpeed(unit) * ZConst.ROAD_SPEED);
                double reach = before * speed + (boarding ? 96 : 24);
                if (ZAiGeometry.DistanceSquared(unit, x, y) > reach * reach) return double.PositiveInfinity;
            }
            var route = ObjectiveRoute(unit, x, y, boarding);
            if (route == null) return double.PositiveInfinity;
            double eta = route[route.Count - 1].Time + ZConst.TICK;
            if (boarding) eta = Math.Max(ZConst.TICK, eta - 8 / RushSpeed(unit));
            return eta < before ? eta : double.PositiveInfinity;
        }

        ZObject ProducedRouteUnit(Team owner, ZUnitSettings stats, int x, int y)
        {
            bool robot = ZBuildLists.IsRobot(stats.name);
            int footprint = robot ? 16 : 32;
            var unit = new ZObject
            {
                Owner = owner, Type = stats.name, U = stats, MaxHealth = stats.MaxHealth, Health = stats.MaxHealth,
                Kind = robot ? ZKind.Robot : ZKind.Vehicle, MoveSpeed = stats.move_speed,
                IsHovercraft = stats.name == ZHovercraft.Type,
                WidthPix = footprint, HeightPix = footprint
            };
            unit.SetCords(x - footprint / 2, y - footprint / 2);
            unit.World = world;
            if (unit.IsHovercraft) world.Path.HoverEnable(world);
            unit.InitRealMoveSpeed(world.Map);
            return unit;
        }

        List<(int x, int y)> PreviewRouteFrom(ZObject unit, int x, int y, int endX, int endY,
            bool boarding = false, bool estimate = false)
        {
            if (!IsolationPointOnMap(x, y) || !IsolationPointOnMap(endX, endY) || world.Pathing == null) return null;
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            if (boarding)
            {
                var reach = world.Pathing.Reach;
                var (tx, ty) = ZReach.FootTileAt(x, y, unit.IsRobot);
                int component = reach.Comp(tx, ty, unit.IsRobot, false);
                if (component >= 0 && !reach.PointOk(endX, endY, unit.IsRobot, false, component) &&
                    reach.Nearest(endX, endY, unit.IsRobot, false, component, out int nearX, out int nearY, 2))
                    (endX, endY) = (nearX, nearY);
            }
            return estimate && EstimateStrategicRoutes ? world.Pathing.EstimateAiRoute(unit, endX, endY, (x, y))
                : world.Pathing.PreviewAiRoute(unit, endX, endY, (x, y));
        }

        List<(int X, int Y, double Time)> TimedRouteFrom(ZObject unit, int x, int y, int endX, int endY,
            bool boarding = false)
        {
            var points = PreviewRouteFrom(unit, x, y, endX, endY, boarding, estimate: true);
            if (points == null) return null;
            var route = new List<(int X, int Y, double Time)>(points.Count + 1) { (x, y, 0) };
            double elapsed = 0, speed = NaturalRushSpeed(unit);
            foreach (var point in points)
            {
                elapsed += RushLegTime(unit, x, y, point.x, point.y, speed, unit.AiFormationSpeedLimit);
                (x, y) = point;
                route.Add((x, y, elapsed));
            }
            return route;
        }

        double RouteTimeFrom(ZObject unit, int x, int y, int endX, int endY, bool boarding = false)
        {
            var route = TimedRouteFrom(unit, x, y, endX, endY, boarding);
            return route == null ? double.PositiveInfinity : route[route.Count - 1].Time;
        }

        double RouteTimeWithin(ZObject unit, List<(int X, int Y, double Time)> route, int x, int y, double radius)
        {
            if (route == null) return double.PositiveInfinity;
            double radiusSquared = radius * radius;
            for (int i = 0; i < route.Count; i++)
            {
                var from = route[i];
                double sx = from.X - x, sy = from.Y - y;
                double outside = sx * sx + sy * sy - radiusSquared;
                if (outside <= 0) return from.Time;
                if (i + 1 >= route.Count) break;
                var to = route[i + 1];
                double dx = to.X - from.X, dy = to.Y - from.Y;
                double lengthSquared = dx * dx + dy * dy, dot = sx * dx + sy * dy;
                double discriminant = dot * dot - lengthSquared * outside;
                if (lengthSquared <= 0 || discriminant < 0) continue;
                double fraction = (-dot - Math.Sqrt(discriminant)) / lengthSquared;
                if (fraction < 0 || fraction > 1) continue;
                int px = from.X + (int)Math.Round(fraction * dx), py = from.Y + (int)Math.Round(fraction * dy);
                return from.Time + RushLegTime(unit, from.X, from.Y, px, py, NaturalRushSpeed(unit),
                    unit.AiFormationSpeedLimit);
            }
            return double.PositiveInfinity;
        }

        readonly Dictionary<(int Unit, int X, int Y, bool Boarding, double Pace), List<(int X, int Y, double Time)>> objectiveRoutes = new();
        readonly Dictionary<(int Unit, int X, int Y, double Pace), (double Eta, double Exposure, List<(int x, int y)> Detour, double? Pressure)> distantRoutes = new();
        long objectiveRouteTick = -1;
        int objectivePathVersion;

        void RefreshObjectiveRoutes()
        {
            if (world.TickIndex != objectiveRouteTick || world.Path.Version != objectivePathVersion)
            {
                objectiveRoutes.Clear();
                distantRoutes.Clear();
                objectiveRouteTick = world.TickIndex;
                objectivePathVersion = world.Path.Version;
            }
        }

        List<(int X, int Y, double Time)> ObjectiveRoute(ZObject unit, int x, int y, bool boarding = false)
        {
            if (x < 0 || y < 0 || x >= world.Map.WidthPix || y >= world.Map.HeightPix) return null;
            RefreshObjectiveRoutes();
            var key = (unit.Id, x, y, boarding, unit.AiFormationSpeedLimit);
            if (objectiveRoutes.TryGetValue(key, out var cached)) return cached;
            return objectiveRoutes[key] = MeasureObjectiveRoute(unit, x, y, boarding);
        }

        // Cache only geometry and exposure. Allied orders can change within one planning cycle.
        readonly List<ZObject> routeCannons = new();
        readonly ZPathing.CannonDetours cannonDetours = new();

        bool CanReachTerritory(ZObject unit, ZObject target, int x, int y, out double eta) =>
            EvaluateTerritorialRoute(unit, target, x, y, out eta, out _, measurePressure: false);

        bool AssessTerritorialRoute(ZObject unit, ZObject target, int x, int y, out double eta, out double pressure) =>
            EvaluateTerritorialRoute(unit, target, x, y, out eta, out pressure, measurePressure: true);

        bool EvaluateTerritorialRoute(ZObject unit, ZObject target, int x, int y, out double eta, out double pressure,
            bool measurePressure)
        {
            pressure = 0;
            eta = SalvageTravel(unit, x, y, boarding: true);
            if (!double.IsFinite(eta) || target.IsFort || TerritorySteps(unit.CenterX, unit.CenterY, x, y) < 2)
                return double.IsFinite(eta);
            var key = (unit.Id, x, y, unit.AiFormationSpeedLimit);
            if (!distantRoutes.TryGetValue(key, out var assessment))
                distantRoutes[key] = assessment = AssessDistantRoute(unit, ObjectiveRoute(unit, x, y, true), LargeMatch);
            eta = assessment.Eta;
            if (!double.IsFinite(eta)) return false;
            if (!measurePressure) return true;
            // A route check still requires the full damage and detour tests. Only scoring
            // needs to forecast the mobile opposition at the actual end of the route.
            if (!assessment.Pressure.HasValue)
            {
                var end = ObjectiveRoute(unit, x, y, true)[^1];
                double risk = 0;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsMobile || enemy.Stunned || !enemy.CanAttackObject(unit) ||
                        FightingElsewhere(enemy, unit)) continue;
                    if (TimeToThreatenPosition(enemy, unit, end.X, end.Y, eta, requireApproach: true) <= eta)
                        risk += TerritorialUnitValue(enemy);
                }
                assessment.Pressure = risk + assessment.Exposure;
                distantRoutes[key] = assessment;
            }
            if (assessment.Pressure.Value <= 0) return true;
            double own = (1 + unit.Minions.Count) * TerritorialUnitValue(unit);
            foreach (var ally in allies)
                if (ally != unit && !ally.IsMinion && orders.GroupObjective(ally).Target == target &&
                    TerritorySteps(ally, target) <= 1)
                    own += (1 + ally.Minions.Count) * TerritorialUnitValue(ally);
            pressure = assessment.Pressure.Value / Math.Max(1, own);
            return true;
        }

        (double Eta, double Exposure, List<(int x, int y)> Detour, double? Pressure) AssessDistantRoute(ZObject unit,
            List<(int X, int Y, double Time)> route, bool estimate = false)
        {
            var end = route[route.Count - 1];
            routeCannons.Clear();
            foreach (var enemy in enemies)
                if (enemy.Kind == ZKind.Cannon && Alive(enemy) && !enemy.Stunned && enemy.CanAttackObject(unit))
                    routeCannons.Add(enemy);

            if (!Survey(route)) return Evaluate(route, null);
            // A crossing may be avoidable. Rank it below an uncontested route and
            // defer the cannon-avoidance search to the actual territorial order.
            if (estimate)
            {
                if (InCannonRange(end.X, end.Y) || InCannonRange(route[0].X, route[0].Y))
                    return (double.PositiveInfinity, 0, null, null);
                return (end.Time + ZConst.TICK, TerritorialUnitValue(unit), null, null);
            }

            using var grid = world.Path.Kind(world.GridKindOf(unit));
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            var detour = world.Pathing?.PreviewAiRouteAvoidingFire(unit, end.X, end.Y, InCannonRange,
                cannonDetours, routeCannons);
            if (detour == null) return (double.PositiveInfinity, 0, null, null);
            var bypass = new List<(int X, int Y, double Time)> { route[0] };
            double speed = NaturalRushSpeed(unit), elapsed = 0;
            foreach (var point in detour)
            {
                var previous = bypass[bypass.Count - 1];
                elapsed += RushLegTime(unit, previous.X, previous.Y, point.x, point.y, speed, unit.AiFormationSpeedLimit);
                bypass.Add((point.x, point.y, elapsed));
            }
            if (Survey(bypass)) return (double.PositiveInfinity, 0, null, null);
            return Evaluate(bypass, detour);

            (double, double, List<(int x, int y)>, double?) Evaluate(List<(int X, int Y, double Time)> path,
                List<(int x, int y)> alternative)
            {
                double travel = path[^1].Time + ZConst.TICK;
                // Threats along the actual path matter even when they cannot reach the destination.
                double damage = EvaluateRouteDamage(unit, end.X, end.Y, travel, false, out _, out _, route: path);
                if (damage >= unit.Health) return (double.PositiveInfinity, 0, null, null);
                return (travel, damage / Math.Max(1, unit.Health) * TerritorialUnitValue(unit), alternative, null);
            }

            bool InCannonRange(int x, int y)
            {
                foreach (var cannon in routeCannons)
                {
                    int range = cannon.RangeTo(unit) + 8;
                    if (ZAiGeometry.DistanceSquared(cannon, x, y) <= (long)range * range &&
                        !world.EngageBarrierBetween(cannon.CenterX, cannon.CenterY, x, y) &&
                        (!cannon.LosActive || world.Sight.Clear(cannon.CenterX, cannon.CenterY,
                            world.Sight.ExemptOf(cannon), x, y, 0))) return true;
                }
                return false;
            }

            bool Survey(List<(int X, int Y, double Time)> path)
            {
                if (routeCannons.Count == 0) return false;
                if (InCannonRange(path[0].X, path[0].Y)) return true;
                for (int i = 1; i < path.Count; i++)
                {
                    var (sx, sy, _) = path[i - 1];
                    var (ex, ey, _) = path[i];
                    int steps = Math.Max(1, (Math.Max(Math.Abs(ex - sx), Math.Abs(ey - sy)) + 7) / 8);
                    for (int step = 1; step <= steps; step++)
                    {
                        int x = sx + (ex - sx) * step / steps, y = sy + (ey - sy) * step / steps;
                        if (InCannonRange(x, y)) return true;
                    }
                }
                return false;
            }
        }

        static double TerritorialUnitValue(ZObject unit) => unit.Kind == ZKind.Cannon || unit.Type == "crane" ? 0 :
            MobileBuildValue(unit) / Math.Max(1, unit.U?.group_amount ?? 1);

        bool StrandedArmor(ZObject target)
        {
            if (level != ZBotDifficulty.Zod || sight.HasLimitedInformation || world.Pathing == null ||
                target.Owner != Team.Neutral || target.Kind != ZKind.Vehicle ||
                target.Type is not ("light" or "medium" or "heavy" or "missile_launcher")) return false;
            using var grid = world.Path.Kind(world.GridKindOf(target));
            var reach = world.Pathing.Reach;
            int region = reach.UnitComp(target, false);
            if (region < 0) return false;
            bool Connected(int x, int y) => reach.Nearest(x, y, false, false, region, out _, out _, 2);
            foreach (var flag in world.Flags)
                if (Connected(flag.CenterX, flag.CenterY)) return false;
            foreach (var fort in forts)
                if (fort.GetCreationMovePoint(out int x, out int y) && Connected(x, y)) return false;
            foreach (var enemy in enemies)
                if (enemy.IsFort && enemy.GetCreationMovePoint(out int x, out int y) && Connected(x, y) ||
                    (enemy.IsUnit || enemy.IsFort) && ZAiGeometry.Distance(target, enemy) <= target.AttackRadius)
                    return false;
            return true;
        }

        bool UsefulBoarding(ZObject unit, ZObject target)
        {
            if (!StrandedArmor(target)) return true;
            double deadline = BoardEta(unit, target, false) + 5;
            if (!double.IsFinite(deadline)) return false;
            foreach (var enemy in enemies)
                if (enemy.CanAttackObject(unit) && enemy.WithinAttackRadius(unit) && target.CanAttackObject(enemy) ||
                    CanBoard(enemy, target) && (SalvageOrder(enemy, target, WpMode.Enter) ||
                    ZAiGeometry.Distance(enemy, target) <= world.S.auto_grab_vehicle_distance) &&
                    BoardEta(enemy, target, true) <= deadline) return true;
            return false;
        }

        bool CanOrderTerritorialRoute(ZObject unit, ZWaypoint waypoint, ZObject objective)
        {
            if (objective == null || objective.IsFort) return true;
            if (waypoint.mode == WpMode.Enter && !UsefulBoarding(unit, objective)) return false;
            if (waypoint.refId == objective.Id && IsEnemyDedicatedOpeningFlag(objective)) return false;
            if (waypoint.mode == WpMode.Enter && ObservedRouteInterception(unit, waypoint.x, waypoint.y, true,
                double.PositiveInfinity, out _, out _, out _) != null) return false;
            if (TerritorySteps(unit.CenterX, unit.CenterY, waypoint.x, waypoint.y) < 2)
            {
                if (waypoint.mode != WpMode.Enter || !unit.IsRobot || objective.Owner != Team.Neutral ||
                    !enemies.Exists(enemy => enemy.Kind == ZKind.Cannon && Alive(enemy) && enemy.CanAttackObject(unit)))
                    return true;
                var route = ObjectiveRoute(unit, waypoint.x, waypoint.y, boarding: true);
                if (route == null) return false;
                if (!enemies.Exists(gun => gun.Kind == ZKind.Cannon && Alive(gun) && gun.CanAttackObject(unit) &&
                    double.IsFinite(RouteTimeWithin(unit, route, gun.CenterX, gun.CenterY, gun.RangeTo(unit)))))
                    return true;
                var end = route[^1];
                if (EvaluateRouteDamage(unit, end.X, end.Y, end.Time, false, out _, out _, route: route) < unit.Health)
                    return true;
                var alternative = AssessDistantRoute(unit, route);
                distantRoutes[(unit.Id, waypoint.x, waypoint.y, unit.AiFormationSpeedLimit)] = alternative;
                return double.IsFinite(alternative.Eta);
            }
            if (LargeMatch)
            {
                // Refresh the per-tick cache before replacing a provisional assessment.
                int x = waypoint.x, y = waypoint.y;
                if (!IsolationPointOnMap(x, y)) return false;
                RefreshObjectiveRoutes();
                var exact = MeasureObjectiveRoute(unit, x, y, true, precise: true);
                if (exact == null) return false;
                objectiveRoutes[(unit.Id, x, y, true, unit.AiFormationSpeedLimit)] = exact;
                var checkedRoute = AssessDistantRoute(unit, exact);
                distantRoutes[(unit.Id, x, y, unit.AiFormationSpeedLimit)] = checkedRoute;
                return double.IsFinite(checkedRoute.Eta);
            }
            return CanReachTerritory(unit, objective, waypoint.x, waypoint.y, out _);
        }

        void SetTerritorialRoute(ZObject unit, ZWaypoint waypoint)
        {
            if (distantRoutes.TryGetValue((unit.Id, waypoint.x, waypoint.y, unit.AiFormationSpeedLimit), out var route) && route.Detour != null)
                world.Pathing?.SaveAiSafeRoute(unit, route.Detour);
        }

        List<(int X, int Y, double Time)> MeasureObjectiveRoute(ZObject unit, int x, int y, bool boarding, bool precise = false)
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiRoutes);
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            int sx = unit.CenterX, sy = unit.CenterY;
            double speed = NaturalRushSpeed(unit), elapsed = 0;
            var route = new List<(int X, int Y, double Time)> { (sx, sy, 0) };
            if (sx == x && sy == y) return route;
            if (unit.IsMoving && !unit.PathHeld && unit.Waypoints.Count != 0 &&
                unit.Waypoints[0] is var order && order.x == x && order.y == y && unit.PathPlannedFor(order) &&
                unit.PathFinalPoint == (x, y))
            {
                Add(unit.CurrentTarget);
                if (unit.PathPoints != null) foreach (var point in unit.PathPoints) Add(point);
                return route;
            }
            var reach = world.Pathing?.Reach;
            int component = reach?.UnitComp(unit, false) ?? -1;
            int tx = x, ty = y;
            if (boarding && component >= 0 && !reach.PointOk(x, y, unit.IsRobot, false, component) &&
                reach.Nearest(x, y, unit.IsRobot, false, component, out int nearX, out int nearY, 2))
                (tx, ty) = (nearX, nearY);
            var points = !precise && EstimateStrategicRoutes ? world.Pathing?.EstimateAiRoute(unit, tx, ty)
                : world.Pathing?.PreviewAiRoute(unit, tx, ty);
            if (points == null) return null;
            foreach (var point in points) Add(point);
            return route;

            void Add((int x, int y) point)
            {
                elapsed += RushLegTime(unit, sx, sy, point.x, point.y, speed, unit.AiFormationSpeedLimit);
                (sx, sy) = point;
                route.Add((sx, sy, elapsed));
            }
        }

        double ObjectivePathDamage(ZObject unit, int x, int y, double duration, bool boarding = false) =>
            ObjectivePathDamage(unit, x, y, duration, out _, boarding);

        double ObjectivePathDamage(ZObject unit, int x, int y, double duration, out ZObject attacker, bool boarding = false)
        {
            attacker = null;
            var route = ObjectiveExposureRoute(unit, x, y, boarding);
            if (route == null) return double.PositiveInfinity;
            double damage = EvaluateRouteDamage(unit, x, y, duration, false, out _, out var crewThreat,
                out var hullThreat, route: route);
            attacker = hullThreat ?? crewThreat;
            return damage;
        }

        List<(int X, int Y, double Time)> ObjectiveExposureRoute(ZObject unit, int x, int y, bool boarding = false)
        {
            var route = ObjectiveRoute(unit, x, y, boarding);
            if (distantRoutes.TryGetValue((unit.Id, x, y, unit.AiFormationSpeedLimit), out var assessment) && assessment.Detour != null)
            {
                double time = 0, speed = NaturalRushSpeed(unit);
                int sx = unit.CenterX, sy = unit.CenterY;
                route = new List<(int X, int Y, double Time)> { (sx, sy, time) };
                foreach (var (ex, ey) in assessment.Detour)
                {
                    time += RushLegTime(unit, sx, sy, ex, ey, speed, unit.AiFormationSpeedLimit);
                    route.Add((ex, ey, time));
                    (sx, sy) = (ex, ey);
                }
            }
            return route;
        }

        bool TrySalvageGuard(ZObject unit, ZObject target, ZObject boarder, double deadline,
            out int x, out int y, out double arrival, out double stopBoarding)
        {
            double distance = Math.Max(1, ZAiGeometry.Distance(unit, target));
            x = target.CenterX + (int)((unit.CenterX - target.CenterX) * 52 / distance);
            y = target.CenterY + (int)((unit.CenterY - target.CenterY) * 52 / distance);
            arrival = stopBoarding = double.PositiveInfinity;
            int reach = unit.RangeTo(boarder);
            if (unit.AttackObject != null || reach <= 64 || !unit.CanAttackObject(boarder) ||
                !unit.AiSalvageLine(x, y, target) || !SafeShot(unit, boarder)) return false;
            arrival = SalvageTravel(unit, x, y, before: deadline - 2 - SalvageMargin);
            if (arrival + 2 + SalvageMargin >= deadline) return false;
            // Leave the hull clear for incoming friendly crew while covering the enemy approach.
            var approach = ObjectiveRoute(boarder, target.CenterX, target.CenterY, boarding: true);
            double stop = Math.Max(arrival, RouteTimeWithin(boarder, approach, x, y, reach));
            double kill = SalvageFireTime(unit, boarder, reach, stop);
            stopBoarding = stop + kill;
            return stopBoarding + SalvageMargin < deadline && SalvageSurvives(unit, x, y, arrival, Math.Max(3, kill));
        }

        bool CanDenySalvage(ZObject unit, ZObject target, double deadline, double quality, out double finish, out bool trade)
        {
            finish = double.PositiveInfinity;
            trade = false;
            if (!unit.CanAttackObject(target) || !SafeShot(unit, target)) return false;
            double distance = Math.Max(1, ZAiGeometry.Distance(unit, target));
            int range = Math.Max(1, unit.RangeTo(target) - 16);
            int x = unit.CenterX, y = unit.CenterY;
            double arrival = 0;
            if (!unit.WithinAttackRadius(target))
            {
                if (distance > range)
                {
                    x = target.CenterX + (int)((unit.CenterX - target.CenterX) * range / distance);
                    y = target.CenterY + (int)((unit.CenterY - target.CenterY) * range / distance);
                }
                if (!unit.AiSalvageLine(x, y, target)) return false;
                arrival = SalvageTravel(unit, x, y, before: deadline);
                if (arrival >= deadline) return false;
            }

            double kill = SalvageFireTime(unit, target, arrival == 0 ? distance : range, arrival);
            finish = arrival + kill;
            if (finish + SalvageMargin >= deadline) return false;
            if (!SalvageSurvives(unit, x, y, arrival, kill))
            {
                if (!PreciseSalvage || !unit.DamageIsMissile || unit.U == null || homeThreatened ||
                    target.Health > unit.Damage * .65 || Value(target.U) < 2.5 * Value(unit.U) ||
                    deadline > 4 || !SalvageSurvives(unit, x, y, arrival, Math.Max(.3, unit.AiWeaponWait - arrival)))
                    return false;
                trade = true;
            }
            var opponent = unit.AttackObject;
            if (opponent == null && unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack)
                opponent = world.Get(unit.Waypoints[0].refId);
            if (opponent == null || !enemies.Contains(opponent) || !unit.WithinAttackRadius(opponent)) return true;
            double currentFight = SalvageFireTime(unit, opponent, ZAiGeometry.Distance(unit, opponent), 0);
            // Finish a quick engagement if there is still time to deny the empty unit afterwards.
            if (PreciseSalvage && target.SnipedFrom == team && target.Owner == Team.Neutral && unit.Damage >= target.Health &&
                opponent.U != null && Value(target.U) > Value(opponent.U)) return true;
            if (PreciseSalvage && target.SnipedFrom == team)
            {
                double nextShot = Math.Max(currentFight, Math.Ceiling((double)opponent.Health / Math.Max(1, unit.Damage)) * unit.AttackSpeed);
                if (finish + nextShot + SalvageMargin < deadline) return false;
            }
            else if (finish + currentFight + SalvageMargin < deadline) return false;
            return quality >= .8 || currentFight > finish * 1.5;
        }

        double SalvageFireTime(ZObject unit, ZObject target, double distance, double arrival)
        {
            double hit = unit.DamageIsMissile ? 1 : Math.Clamp(unit.DamageChance, .05, 1);
            if (PreciseSalvage && target.Owner != Team.Neutral) hit *= 1 - ZAiCombat.Avoidance(target, unit);
            double shots = Math.Ceiling(Math.Ceiling((double)target.Health / Math.Max(1, unit.Damage)) / hit);
            return Math.Max(0, unit.AiWeaponWait - arrival) + Math.Max(0, shots - 1) * unit.AttackSpeed +
                (unit.DamageIsMissile ? distance / Math.Max(1, unit.MissileSpeed) : ZConst.TICK) + .15;
        }

        bool SalvageSurvives(ZObject unit, int x, int y, double arrival, double firing) =>
            IncomingSalvageDamage(unit, (unit.CenterX + x) / 2, (unit.CenterY + y) / 2) * arrival +
            IncomingSalvageDamage(unit, x, y) * firing < unit.Health * .65;

        double IncomingSalvageDamage(ZObject unit, int x, int y, ZObject excluded = null)
        {
            double damage = 0;
            foreach (var enemy in enemies)
            {
                if (enemy == excluded || !enemy.IsUnit || !enemy.CanAttackObject(unit)) continue;
                int reach = enemy.RangeTo(unit) + 24;
                if (ZAiGeometry.DistanceSquared(enemy, x, y) <= (long)reach * reach)
                    damage += ZAiCombat.Firepower(enemy) * (PreciseSalvage ? 1 - ZAiCombat.Avoidance(unit, enemy) : 1);
            }
            return damage;
        }
    }

    public sealed partial class ZObject
    {
        internal bool AiSalvageLine(int x, int y, ZObject target) => !LosActive ||
            World.Sight.Clear(x, y, World.Sight.ExemptOf(this), target.CenterX, target.CenterY, World.Sight.ExemptOf(target));
    }

    public sealed partial class ZWorld
    {
        internal bool AllowsPassiveBotBoarding(Team owner, ZObject target)
        {
            foreach (var bot in Bots)
                if (bot.Team == owner) return bot.AllowsPassiveBoarding(target);
            return true;
        }
    }
}

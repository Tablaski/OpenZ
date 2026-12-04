using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly double[] productionOpposition = new double[duelResults.GetLength(1)];
        readonly double[] localProductionCover = new double[duelResults.GetLength(0)];
        readonly int[] productionByType = new int[duelResults.GetLength(0)];
        readonly Dictionary<ZObject, (double Start, double Review)> productionReviews = new();
        readonly Dictionary<ZObject, double> factoryCannonReviews = new();
        readonly Dictionary<ZObject, double> suspendedProduction = new();
        string openingFortVehicle;

        readonly int[] productionRoles = new int[3];

        void PlanProduction()
        {
            if (level >= ZBotDifficulty.Skilled) CountProductionForce();
            foreach (var factory in producers)
            {
                bool advanced = AllowsTactic(Tactic.ProductionResponse, factory.Id);
                ZObject enemy = null, capturer = null;
                long closest = 240L * 240;
                double captureAt = double.PositiveInfinity;
                if (level > ZBotDifficulty.Noob)
                {
                    foreach (var o in enemies)
                    {
                        if (!o.IsMobile) continue;
                        long distance = ZAiGeometry.DistanceSquared(o, factory.CenterX, factory.CenterY);
                        if (distance >= 240L * 240 || world.GetZoneIndex(o.CenterX, o.CenterY) != factory.ZoneIndex)
                            continue;
                        if (distance < closest)
                        {
                            closest = distance;
                            enemy = o;
                        }
                        if (level != ZBotDifficulty.Zod && !factory.IsFort &&
                            CaptureImminent(factory, o, out double arrival) && arrival < captureAt)
                        {
                            capturer = o;
                            captureAt = arrival;
                        }
                    }
                }
                if (capturer != null && Occasion(factory.Id, capturer.Id, 9) < tuning.CancelChance &&
                    (!factory.Building || factory.ProductionTimeLeft > Math.Max(4, captureAt)))
                {
                    if (factory.Queue.Count > 0 && advanced) orders.CancelLast(factory);
                    if (factory.Building && (!advanced || factory.Queue.Count == 0)) orders.Production(factory, null);
                    continue;
                }
                if (factory == home && fortCannonOrder != null) continue;
                if (level == ZBotDifficulty.Zod)
                {
                    PlanZodFactory(factory, enemy, advanced);
                    continue;
                }
                if (factory.Building && factory.CurUnit != "grunt" && factory.CurUnit != "jeep") continue;
                if (factory.Building && factory.BFinal - world.Time <= 4) continue;
                if (level >= ZBotDifficulty.Skilled && factory.Building && factory.ProductionProgress >= .55) continue;
                if (Occasion(factory.Id, (int)factory.BInit, 7) < tuning.MissProduction) continue;
                string best = null;
                double bestValue = double.NegativeInfinity;
                foreach (string type in world.ProductionUnits(factory))
                {
                    if (factory == home && ZBuildLists.IsCannon(type)) continue;
                    var stats = world.S.Unit(type);
                    if (stats == null) continue;
                    if (advanced && enemy == null && SupportProduction(factory, type))
                    {
                        best = type;
                        break;
                    }
                    if (stats.Damage <= 0) continue;
                    double seconds = Math.Max(1, factory.BuildTimeModified(stats.build_time));
                    double value = Value(stats) / Math.Pow(seconds, enemy != null ? .92 : advanced ? .55 : .72);
                    if (type == "grunt" || type == "psycho") value *= advanced ? .65 : .9;
                    if (advanced && enemy != null)
                    {
                        if (stats.attack_missile_speed > 0 && !enemy.IsRobot) value *= 1.16;
                        if (stats.attack_radius > enemy.AttackRadius) value *= 1.2;
                    }
                    if (level >= ZBotDifficulty.Skilled)
                        value *= ProductionNeed(factory, stats, seconds, enemy);
                    if (type == factory.CurUnit) value *= 1.12;
                    if (value <= bestValue) continue;
                    bestValue = value; best = type;
                }
                if (best != null && orders.Production(factory, best) && level >= ZBotDifficulty.Skilled &&
                    world.S.Unit(best) is ZUnitSettings chosen && chosen.Damage > 0)
                    productionRoles[ProductionRole(chosen)]++;
            }
        }

        static int ProductionRole(ZUnitSettings stats) => stats.attack_radius >= 175 ? 2 : stats.move_speed >= 14 ? 0 : 1;

        double ProductionNeed(ZObject factory, ZUnitSettings stats, double buildSeconds, ZObject enemy)
        {
            int role = ProductionRole(stats);
            double score = 1 + .26 / (1 + productionRoles[role]);
            bool intercept = homeThreatened && (level != ZBotDifficulty.Zod ||
                !double.IsInfinity(homeThreat.Deadline));
            var objective = frontFlag ?? (homeThreatened ? home : null);
            if (level == ZBotDifficulty.Zod)
            {
                if (intercept) objective = home;
                else if (secondaryFront.Flag != null && (objective == null ||
                    ZAiGeometry.Distance(factory, secondaryFront.Flag) < ZAiGeometry.Distance(factory, objective)))
                    objective = secondaryFront.Flag;
            }
            if (objective == null) return score;
            double travel = ZAiGeometry.Distance(factory, objective) / Math.Max(1, stats.move_speed);
            if (level == ZBotDifficulty.Zod && factory.GetCreationMovePoint(out int x, out int y) &&
                !world.Path.DirectPathPossible(x, y, objective.CenterX, objective.CenterY,
                    ZBuildLists.IsRobot(stats.name), false)) travel *= 1.65;
            double deadline = intercept && (level != ZBotDifficulty.Zod || objective == home)
                ? Math.Max(level == ZBotDifficulty.Zod ? 0 : 5, homeThreat.Deadline) :
                FrontPressure(objective, out double arrival) > 0 ? Math.Max(7, arrival + 7) : 20;
            double finish = buildSeconds + travel;
            if (finish <= deadline) score *= level == ZBotDifficulty.Zod ? 1.4 : 1.25;
            else if (enemy != null && finish > deadline * 2) score *= .88;
            if (!intercept && level != ZBotDifficulty.Zod)
            {
                var forecast = ReinforcementsAt(objective);
                if (forecast.LeadThreat != null && finish <= forecast.LeadAt + 4)
                    score *= ScreenMatchup(stats.attack_radius, stats.move_speed, forecast.LeadThreat);
            }
            return score;
        }

        bool SupportProduction(ZObject factory, string type)
        {
            if (world.Time < 75 || type != "apc" && type != "crane" || DangerousFor(factory) != null) return false;
            foreach (var unit in units) if (unit.Type == type) return false;
            foreach (var producer in producers)
                if (producer.CurUnit == type || producer.Queue.Contains(type)) return false;
            if (type == "crane")
            {
                foreach (var target in objectives)
                    if (target.IsBridge && target.Destroyed && target.CanBeRepairedByCrane(team) &&
                        ZAiGeometry.DistanceSquared(factory, target.CenterX, target.CenterY) < 540L * 540) return true;
                return world.Time >= 240 && strategicRatio > 1.4 &&
                    Occasion(factory.Id, (int)(world.Time / 60), 14) < .16 * tuning.CraneAssaultChance;
            }
            if (level == ZBotDifficulty.Zod)
                return CanCrewApc(factory, factory.BuildTimeModified(world.S.Unit(type).build_time));
            if (Occasion(factory.Id, (int)(world.Time / 45), 13) > .30) return false;
            foreach (var other in producers)
                if (other.Type == "robot_factory" && other.BuildLevel >= 2 &&
                    ZAiGeometry.DistanceSquared(factory, other.CenterX, other.CenterY) < 240L * 240) return true;
            return false;
        }

        bool CanCrewApc(ZObject factory, double readyIn)
        {
            foreach (var unit in units)
                if (SuitableApcCrew(unit.Type) && unit.CanMove && !unit.Stunned &&
                    ZAiGeometry.DistanceSquared(factory, unit.CenterX, unit.CenterY) <= 280L * 280)
                    return true;
            foreach (var producer in producers)
                if (producer.Building && SuitableApcCrew(producer.CurUnit) &&
                    producer.ProductionTimeLeft <= readyIn + 8 &&
                    ZAiGeometry.DistanceSquared(factory, producer.CenterX, producer.CenterY) <= 280L * 280)
                    return true;
            return false;
        }

        static bool SuitableApcCrew(string type) => type is "sniper" or "pyro" or "laser";

        bool CaptureImminent(ZObject factory, ZObject enemy, out double time)
        {
            time = double.PositiveInfinity;
            if (!enemy.CanMove || enemy.IsShuttle || factory.ZoneIndex < 0 || factory.ZoneIndex >= world.Zones.Count) return false;
            var flag = world.Zones[factory.ZoneIndex].Flag;
            if (flag == null || !world.CanCaptureFlag(enemy.Owner, flag)) return false;
            time = ZAiGeometry.Distance(flag, enemy) / Math.Max(1, enemy.MoveSpeed);
            if (time > 7) return false;
            foreach (var ally in allies)
                if (!ally.Stunned && ally.AiWeaponWait <= time &&
                    ally.CanAttackObject(enemy) && ally.WithinAttackRadius(enemy) &&
                    ZAiCombat.Exchange(ally, enemy, level >= ZBotDifficulty.Skilled) > 1.2) return false;
            return true;
        }

        void StopProductionBeforeCapture()
        {
            const double warning = 1;
            foreach (var flag in world.Flags)
            {
                if (flag.Owner != team) continue;
                bool producing = false;
                foreach (var factory in flag.LinkedObjects)
                    if (factory.IsProducer && !factory.IsFort && factory.Owner == team && factory.Building)
                    {
                        producing = true;
                        break;
                    }
                if (!producing) continue;
                double hold = Math.Max(0, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
                if (hold > warning) continue;

                double arrival = double.PositiveInfinity;
                foreach (var enemy in enemies)
                {
                    if (enemy.Kind != ZKind.Robot && enemy.Kind != ZKind.Vehicle || enemy.IsShuttle || enemy.IsFortDefender ||
                        ZAiGeometry.DistanceSquared(enemy, flag.CenterX, flag.CenterY) > 160L * 160) continue;
                    double time = FlagContactTime(enemy, flag, hold, warning);
                    if (time > warning || time >= arrival || !world.CanCaptureFlag(enemy.Owner, flag)) continue;
                    if (time > tuning.Tactics && (sight.HasLimitedInformation || !ApproachingCapture(enemy, flag))) continue;
                    if (time > 0 && CanStopFlagRunner(enemy, time)) continue;
                    arrival = time;
                }
                if (double.IsInfinity(arrival)) continue;
                foreach (var factory in flag.LinkedObjects)
                    if (factory.IsProducer && !factory.IsFort && factory.Owner == team && factory.Building &&
                        factory.ProductionTimeLeft > arrival && orders.Production(factory, null))
                        suspendedProduction[factory] = world.Time + 4;
            }
        }

        static bool ApproachingCapture(ZObject unit, ZObject flag)
        {
            if (unit.Waypoints.Count == 0) return false;
            var order = unit.Waypoints[0];
            return (order.mode == WpMode.Move || order.mode == WpMode.ForceMove) &&
                (order.refId == flag.Id || flag.UnderCursor(order.x, order.y));
        }

        bool CanStopFlagRunner(ZObject runner, double time)
        {
            if (IncomingFriendlyFire(world.PendingMissiles, runner, time) +
                IncomingFriendlyFire(world.QueuedMissiles, runner, time) >= runner.Health) return true;
            foreach (var ally in allies)
                if (!ally.Stunned && ally.AttackObject == runner && ally.AiWeaponWait <= time &&
                    !ally.DamageIsMissile && ally.WithinAttackRadius(runner) &&
                    (ally.IsElectroWeapon && runner.CanBeStunned() ||
                        ally.DamageChance >= 1 && ally.Damage >= runner.Health)) return true;
            return false;
        }

        static double FlagContactTime(ZObject unit, ZObject flag, double hold, double horizon)
        {
            double first = hold, last = horizon;
            if (!OverlapAxis(unit.LocX, unit.WidthPix, unit.Dx, flag.LocX, flag.WidthPix, ref first, ref last) ||
                !OverlapAxis(unit.LocY, unit.HeightPix, unit.Dy, flag.LocY, flag.HeightPix, ref first, ref last))
                return double.PositiveInfinity;
            return first;
        }

        static bool OverlapAxis(int start, int size, double speed, int target, int targetSize, ref double first, ref double last)
        {
            double near = target - start - size, far = target + targetSize - start;
            if (Math.Abs(speed) < .001) return near < 0 && far > 0;
            double enter = near / speed, exit = far / speed;
            first = Math.Max(first, Math.Min(enter, exit));
            last = Math.Min(last, Math.Max(enter, exit));
            return first < last;
        }

        void CountProductionForce()
        {
            bool useMatchups = level == ZBotDifficulty.Zod;
            Array.Clear(productionRoles, 0, productionRoles.Length);
            if (useMatchups) Array.Clear(productionByType, 0, productionByType.Length);
            foreach (var unit in units)
            {
                if (unit.Health <= unit.MaxHealth / 3) continue;
                if (useMatchups) CountProductionType(unit.Type);
                if (unit.CanAttack() && unit.U != null) productionRoles[ProductionRole(unit.U)]++;
            }
            foreach (var factory in producers)
            {
                if (useMatchups)
                {
                    CountProductionType(factory.CurUnit);
                    foreach (string type in factory.Queue) CountProductionType(type);
                }
                if (factory.Building && factory.CurUnit != null &&
                    world.S.Unit(factory.CurUnit) is ZUnitSettings running && running.Damage > 0)
                    productionRoles[ProductionRole(running)]++;
            }
        }

        void CountProductionType(string type)
        {
            int index = ProductionDuelIndex(type);
            if (index >= 0) productionByType[index]++;
        }

        int ProductionDuelIndex(string type)
        {
            int index = DuelTypeIndex(type);
            if (index < 0 || type == "heavy" && world.UseHeavy1996) return -1;
            var kind = ZBuildLists.IsRobot(type) ? ZKind.Robot :
                ZBuildLists.IsCannon(type) ? ZKind.Cannon : ZKind.Vehicle;
            if (world.BehaviorForType(kind, type)?.On(ZBehaviorKey.Enabled) == true) return -1;
            return world.ClassicMissileLauncher && type == "missile_launcher" ? 14 : index;
        }

        void PlanZodFactory(ZObject factory, ZObject enemy, bool advanced)
        {
            if (!factory.IsFort && factory.StoredCannons.Count != 0) DeployFactoryCannon(factory, enemy);
            if (suspendedProduction.TryGetValue(factory, out double resume) && world.Time < resume) return;
            // In legacy mode the current unit also occupies a slot as the implicit repeat order.
            bool repeatOnly = !ZWorld.FifoQueueDeviation && factory.Queue.Count == 1 &&
                factory.Queue[0] == factory.CurUnit;
            if (factory.Queue.Count != 0 && !repeatOnly) return;
            double remaining = factory.Building ? factory.ProductionTimeLeft : 0;
            if (factory == home && factory.BuiltCount == 0 && !EmergencyAtHome)
            {
                if (openingFortVehicle != null && factory.Building && factory.CurUnit == openingFortVehicle) return;
                if (world.Time <= 12 && units.Count >= 4 && PlanOpeningFortVehicle(factory)) return;
            }
            if (remaining > 6 && productionReviews.TryGetValue(factory, out var previous) &&
                previous.Start == factory.BInit && world.Time < previous.Review) return;
            productionReviews[factory] = (factory.BInit, world.Time + 2.5);

            var available = world.ProductionUnits(factory);
            bool better = false, mobile = false, gruntAvailable = false, betterCannon = false;
            foreach (string type in available)
            {
                if (world.S.Unit(type) is not ZUnitSettings stats || stats.Damage <= 0) continue;
                if (ZBuildLists.IsCannon(type)) { betterCannon |= type != "gatling"; continue; }
                gruntAvailable |= type == "grunt";
                mobile = true;
                if (!LowTechProduction(type) && type != "apc") better = true;
            }
            bool boarding = gruntAvailable && NeedsBoardingCrews(factory);
            bool Excluded(string type) => type == "gatling" && (mobile || betterCannon) || better && type == "grunt" && !boarding;
            bool cannonOnly = !mobile && !factory.IsFort && factory.StoredCannons.Count == 0 &&
                world.CannonsInZone(factory) < ZObject.MAX_STORED_CANNONS;

            var focus = ProductionFocus(factory, enemy);
            double deadline = PrepareProductionOpposition(focus);
            if (enemy != null && defenseFort == home && homeThreat.Deadline <= 35)
                deadline = Math.Min(deadline, homeThreat.Deadline);
            var jeep = better ? world.S.Unit("jeep") : null;
            double jeepTime = jeep == null ? double.PositiveInfinity : factory.BuildTimeModified(jeep.build_time);
            bool timelyJeep = better && jeepTime + 10 < deadline && !double.IsInfinity(deadline) &&
                !CanDeliverUpgrade(factory, available, deadline + 8);

            bool firstWave = world.Time < 95 && factory.IsFort && factory.BuiltCount == 0;
            double exponent = firstWave && (factory.BuildLevel < 2 || homeThreatened) ? 1.40 :
                enemy != null ? .92 : advanced ? .55 : .72;
            var current = factory.Building ? world.S.Unit(factory.CurUnit) : null;
            double currentMerit = current != null ? ProductionMerit(factory, current, remaining, enemy, board: boarding) : 0;
            double currentTime = current != null ? factory.BuildTimeModified(current.build_time) : 0;
            double keepValue = DeliveryScore(currentMerit, remaining, deadline, exponent);
            bool replaceDefault = current != null && (Excluded(current.name) ||
                better && current.name == "apc" && !CanCrewApc(factory, remaining) ||
                better && !timelyJeep && current.name == "jeep" && remaining > 12);
            string bestNext = null, bestRestart = null;
            double nextValue = 0, restartValue = 0;
            foreach (string type in available)
            {
                if (Excluded(type) || boarding && type != "grunt") continue;
                var stats = world.S.Unit(type);
                if (stats == null) continue;
                if (ZBuildLists.IsCannon(type) && (!cannonOnly || !FindFactoryCannonSpot(factory, stats, enemy, out _, out _)))
                    continue;
                if (current == null && advanced && enemy == null && SupportProduction(factory, type))
                {
                    RecordZodProduction(factory, type, queue: false);
                    return;
                }
                if (stats.Damage <= 0) continue;
                double seconds = Math.Max(1, factory.BuildTimeModified(stats.build_time));
                double merit = ProductionMerit(factory, stats, seconds, enemy, board: boarding);
                if (type == "jeep" && better && !timelyJeep) continue;
                double after = DeliveryScore(merit, remaining + seconds, deadline, exponent);
                if (type == factory.CurUnit) after *= 1.12;
                if (after > nextValue) { bestNext = type; nextValue = after; }
                if (current == null || type == factory.CurUnit || !replaceDefault && seconds > remaining) continue;
                double instead = DeliveryScore(merit, seconds, deadline, exponent) +
                    DeliveryScore(currentMerit, seconds + currentTime, deadline, exponent);
                if (instead > restartValue) { bestRestart = type; restartValue = instead; }
            }

            if (current == null)
            {
                if (bestNext != null) RecordZodProduction(factory, bestNext, queue: false);
                return;
            }
            // Reordering the same two units exposes the opportunity cost of discarded build time.
            double switchingCost = 1.24 + .55 * factory.ProductionProgress;
            if (bestRestart != null && (replaceDefault ||
                remaining > 9 && world.Time - factory.BInit >= 12 &&
                restartValue > (keepValue + nextValue) * switchingCost))
                RecordZodProduction(factory, bestRestart, queue: false);
            else if (remaining <= 9 && bestNext != null && bestNext != current.name)
                RecordZodProduction(factory, bestNext, queue: true);
        }

        bool PlanOpeningFortVehicle(ZObject fort)
        {
            string best = null;
            double bestScore = 0;
            var light = world.S.Unit("light");
            if (light == null) return false;
            double own = 0, opposing = 0;
            foreach (var ally in allies)
                if (ally.IsMobile && !ally.IsMinion && !ally.IsFortDefender) own += ZAiCombat.Power(ally);
            foreach (var enemy in enemies)
                if (enemy.IsMobile && !enemy.IsMinion && !enemy.IsFortDefender) opposing += ZAiCombat.Power(enemy);
            bool needsEarlyDelivery = opposing > own * 1.25;
            foreach (string type in world.ProductionUnits(fort))
            {
                if (ZBuildLists.IsRobot(type) || ZBuildLists.IsCannon(type) ||
                    world.S.Unit(type) is not ZUnitSettings stats || stats.Damage <= 0 ||
                    !needsEarlyDelivery && stats.MaxHealth <= light.MaxHealth && stats.attack_radius <= light.attack_radius) continue;
                double time = Math.Max(1, fort.BuildTimeModified(stats.build_time));
                double deliveryCost = needsEarlyDelivery ? Math.Pow(time, 1.35) : Math.Sqrt(time);
                double score = Value(stats) * (1 + stats.attack_radius / 300d) / deliveryCost;
                if (score <= bestScore) continue;
                best = type;
                bestScore = score;
            }
            if (best == null || best != fort.CurUnit && !orders.Production(fort, best)) return false;
            openingFortVehicle = best;
            return true;
        }

        bool CanDeliverUpgrade(ZObject factory, IReadOnlyList<string> available, double deadline)
        {
            foreach (string type in available)
            {
                if (LowTechProduction(type) || ZBuildLists.IsCannon(type) ||
                    world.S.Unit(type) is not ZUnitSettings stats || stats.Damage <= 0) continue;
                double seconds = factory.BuildTimeModified(stats.build_time);
                if (seconds <= deadline) return true;
            }
            return false;
        }

        void DeployFactoryCannon(ZObject factory, ZObject enemy)
        {
            if (factoryCannonReviews.TryGetValue(factory, out double next) && world.Time < next) return;
            factoryCannonReviews[factory] = world.Time + 4;
            for (int i = 0; i < factory.StoredCannons.Count; i++)
            {
                string type = factory.StoredCannons[i];
                if (world.DuelAllowsUnit(type) && world.S.Unit(type) is ZUnitSettings stats &&
                    FindFactoryCannonSpot(factory, stats, enemy, out int x, out int y, rankCoverage: true) &&
                    orders.PlaceCannon(factory, x, y, i))
                    return;
            }
        }

        bool FindFactoryCannonSpot(ZObject factory, ZUnitSettings stats, ZObject enemy, out int bestX, out int bestY,
            bool rankCoverage = false)
        {
            bestX = bestY = 0;
            var flag = world.ZoneOf(factory)?.Flag;
            if (flag == null || flag.Owner != team || stats.attack_radius <= 0) return false;
            FrontPressure(flag, out _, out var contact);
            var approach = enemy ?? contact ?? frontFlag;
            int aimX = flag.CenterX, aimY = flag.CenterY;
            if (approach != null)
            {
                double dx = approach.CenterX - aimX, dy = approach.CenterY - aimY;
                double step = Math.Min(1, 84 / Math.Max(1, Math.Sqrt(dx * dx + dy * dy)));
                aimX += (int)(dx * step);
                aimY += (int)(dy * step);
            }
            bool exit = factory.GetCreationMovePoint(out int exitX, out int exitY);
            long best = long.MaxValue;
            long bestCoverage = -1;
            int reach = CannonMaxRange(stats);
            int centerX = flag.CenterX / 16, centerY = flag.CenterY / 16;
            for (int y = centerY - 7; y <= centerY + 7; y++)
            for (int x = centerX - 7; x <= centerX + 7; x++)
            {
                int px = x * 16 + 16, py = y * 16 + 16;
                long distance = ZAiGeometry.DistanceSquared(flag, px, py);
                if (distance < 48L * 48 || distance > (long)reach * reach ||
                    exit && (long)(px - exitX) * (px - exitX) + (long)(py - exitY) * (py - exitY) < 48L * 48)
                    continue;
                var position = CannonPosition(x, y);
                if (!CannonCanFire(stats, position, flag.CenterX, flag.CenterY)) continue;
                bool coversApproach = CannonCanFire(stats, position, aimX, aimY);
                long score = distance;
                if (!coversApproach) score += (long)stats.attack_radius * stats.attack_radius;
                if (!rankCoverage && score >= best || !world.CannonPlacable(factory, x, y)) continue;
                long coverage = rankCoverage ? CannonCoverage(stats, position) : 0;
                if (rankCoverage && coversApproach) coverage += (long)stats.attack_radius * stats.attack_radius;
                if (coverage < bestCoverage || coverage == bestCoverage && score >= best) continue;
                bestCoverage = coverage;
                best = score;
                bestX = x;
                bestY = y;
            }
            return best < long.MaxValue;
        }

        static bool LowTechProduction(string type) => type is "grunt" or "jeep" or "gatling";

        void RecordZodProduction(ZObject factory, string type, bool queue)
        {
            if (!(queue ? orders.QueueProduction(factory, type) : orders.Production(factory, type))) return;
            CountProductionType(type);
            if (world.S.Unit(type) is ZUnitSettings stats && stats.Damage > 0) productionRoles[ProductionRole(stats)]++;
        }

        ZObject ProductionFocus(ZObject factory, ZObject enemy)
        {
            if (enemy != null || homeThreatened && homeThreat.Deadline <= 24) return factory;
            if (secondaryFront.Flag != null && (frontFlag == null ||
                ZAiGeometry.Distance(factory, secondaryFront.Flag) < ZAiGeometry.Distance(factory, frontFlag)))
                return secondaryFront.Flag;
            return frontFlag ?? factory;
        }

        double PrepareProductionOpposition(ZObject focus, bool fallbackToObservedArmy = false)
        {
            Array.Clear(productionOpposition, 0, productionOpposition.Length);
            double first = double.PositiveInfinity;
            bool knownOpposition = false;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.IsMinion || !enemy.CanAttack()) continue;
                int index = DuelUnitIndex(enemy);
                if (index < 0) continue;
                long distance = ZAiGeometry.DistanceSquared(enemy, focus.CenterX, focus.CenterY);
                if (distance > 520L * 520) continue;
                productionOpposition[index] += ZAiCombat.Power(enemy) / (1 + distance / (260d * 260));
                knownOpposition = true;
            }
            foreach (var expected in reinforcements)
            {
                int index = ProductionDuelIndex(expected.Stats.name);
                if (index < 0 || !ForecastContact(expected, focus, out double eta, out double power)) continue;
                productionOpposition[index] += power / (1 + eta / 65);
                first = Math.Min(first, eta);
                knownOpposition = true;
            }
            if (fallbackToObservedArmy && !knownOpposition)
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsMobile || enemy.IsMinion || !enemy.CanAttack()) continue;
                    int index = DuelUnitIndex(enemy);
                    if (index >= 0) productionOpposition[index] += ZAiCombat.Power(enemy);
                }
            DiscountCoveredOpposition(focus);
            return first;
        }

        void DiscountCoveredOpposition(ZObject focus)
        {
            Array.Clear(localProductionCover, 0, localProductionCover.Length);
            foreach (var unit in units)
            {
                int index = DuelUnitIndex(unit);
                if (index < 0 || ZAiGeometry.DistanceSquared(unit, focus.CenterX, focus.CenterY) > 500L * 500 ||
                    !world.Path.InSameRegion(unit.CenterX, unit.CenterY, focus.CenterX, focus.CenterY, unit.IsRobot)) continue;
                localProductionCover[index] += ZAiCombat.Power(unit);
            }
            for (int enemy = 0; enemy < productionOpposition.Length; enemy++)
            {
                double threat = productionOpposition[enemy];
                if (threat <= 0) continue;
                double cover = 0;
                for (int own = 0; own < localProductionCover.Length; own++)
                {
                    int edge = own == enemy ? 35 : duelResults[own, enemy];
                    if (edge > 0) cover += localProductionCover[own] * edge / 100;
                }
                productionOpposition[enemy] = threat / (1 + cover / threat);
            }
        }

        double ProductionMerit(ZObject factory, ZUnitSettings stats, double seconds, ZObject enemy, bool board)
        {
            double merit = Value(stats) * ProductionNeed(factory, stats, seconds, enemy);
            if (stats.name == "grunt" && board) return merit * 2.5;
            return merit * ProductionMatchupMultiplier(stats.name, diversify: true);
        }

        double ProductionMatchupMultiplier(string type, bool diversify)
        {
            int own = ProductionDuelIndex(type);
            if (own < 0) return 1;
            double measured = 0, total = 0;
            for (int i = 0; i < productionOpposition.Length; i++)
            {
                int edge = own == i ? 0 : duelResults[own, i];
                if (edge == NoDuelReference) continue;
                double weight = productionOpposition[i];
                total += weight;
                measured += edge * weight;
            }
            if (total <= 0) return 1;
            double advantage = measured / total;
            double matchup = (110 + advantage) / (110 - advantage);
            if (diversify && matchup > 1) matchup = 1 + (matchup - 1) / Math.Sqrt(1 + productionByType[own]);
            return matchup;
        }

        static double DeliveryScore(double merit, double seconds, double deadline, double exponent) =>
            merit / (Math.Pow(12 + seconds, exponent) * (1 + Math.Max(0, seconds - deadline) / 75));

        bool NeedsBoardingCrews(ZObject factory)
        {
            if (EmergencyAtHome || world.Time >= 135 || !factory.GetCreationMovePoint(out int x, out int y) ||
                world.S.Unit("grunt") is not ZUnitSettings grunt) return false;
            int need = 0;
            double ready = factory.BuildTimeModified(grunt.build_time);
            foreach (var prize in objectives)
            {
                if (!SalvageTarget(prize) || prize.Kind != ZKind.Vehicle ||
                    ZAiGeometry.DistanceSquared(prize, x, y) > 400L * 400 ||
                    !world.Path.InSameRegion(x, y, prize.CenterX, prize.CenterY, true)) continue;
                double arrive = ready + Math.Sqrt(ZAiGeometry.DistanceSquared(prize, x, y)) / Math.Max(1, grunt.move_speed);
                FastestHostileBoarder(prize, out double opponentArrival, arrive);
                if (opponentArrival > arrive) need++;
            }
            if (need < 4) return false;
            foreach (var unit in units)
                if (unit.IsRobot && !unit.NoAutoEnter && ZAiGeometry.DistanceSquared(unit, x, y) <= 400L * 400)
                    need--;
            foreach (var producer in producers)
                if (producer.Building && producer.ProductionTimeLeft <= ready && (producer.CurUnit is "grunt" or "psycho") &&
                    ZAiGeometry.DistanceSquared(producer, x, y) <= 400L * 400) need--;
            return need > 0;
        }
    }
}

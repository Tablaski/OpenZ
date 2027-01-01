using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        internal bool CanForecastFlagArrival(ZObject runner, ZObject flag) =>
            GrabCertainDeviation && CanTakeFlag(runner) && !runner.PathInBuildingStage &&
            runner.Waypoints.Count > 0 && runner.PathMode == WpMode.Move && runner.Waypoints[0].refId == flag.Id;

        internal bool DefendsFlagArrival(ZObject unit, ZObject flag) =>
            CanTakeFlag(unit) && (flag.IntersectsObject(unit) || ArrivedAtFlag(unit, flag));

        internal bool RejectsGruntProduction(Team owner)
        {
            foreach (var bot in Bots)
                if (bot.Team == owner && !bot.Ignored && ZAi2026.RejectsGrunts(bot.Difficulty)) return true;
            return false;
        }

        internal int MilitarySeatCount => skirmishAlliances?.Length ?? 2;
    }

    internal sealed partial class ZAi2026
    {
        readonly Dictionary<ZObject, (int Cycle, double Review)> productionReviews = new();
        readonly Dictionary<ZObject, double> factoryCannonReviews = new();
        readonly Dictionary<ZObject, double> suspendedProduction = new();
        string openingFortVehicle;

        readonly int[] productionRoles = new int[3];

        readonly ZWorld.ForceStats[] productionForces = new ZWorld.ForceStats[8];

        void ReviewCraneAvailability()
        {
            if (orders.CraneProductionAllowed) return;
            int seats = world.MilitarySeatCount;
            world.ReadForceStats(productionForces, seats, true, true);
            for (int i = 0; i < seats; i++)
                if (Math.Round(productionForces[i].Status) >= 70)
                {
                    orders.CraneProductionAllowed = true;
                    return;
                }
            // Captures can transfer both a running build and an automatic repeat.
            foreach (var factory in producers)
            {
                for (int i = factory.Queue.Count - 1; i >= 0; i--)
                    if (factory.Queue[i] == "crane") orders.Cancel(factory, i);
                if (factory.CurUnit == "crane") orders.StopProductionKeepQueue(factory);
            }
        }

        internal static bool RejectsGrunts(ZBotDifficulty profile) =>
            profile is ZBotDifficulty.Alright or ZBotDifficulty.Skilled or ZBotDifficulty.Zod;

        void PlanProduction()
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiProduction);
            if (level >= ZBotDifficulty.Alright) CountProductionForce();
            foreach (var factory in producers)
            {
                if (RejectsGrunts(level)) factory.DiscardGruntOrders();
                bool suspended = (AfterOpening || level >= ZBotDifficulty.Skilled) &&
                    suspendedProduction.TryGetValue(factory, out double resume) && world.Time < resume;
                if (AfterOpening && suspended) continue;
                bool advanced = AllowsTactic(Tactic.ProductionResponse, factory.Id);
                ZObject enemy = null, capturer = null;
                long closest = 240L * 240;
                double captureAt = double.PositiveInfinity;
                if (level > ZBotDifficulty.Noob || !AfterOpening && NoticesProductionLoss(factory))
                {
                    foreach (var o in enemies)
                    {
                        if (!o.IsMobile) continue;
                        long distance = ZAiGeometry.DistanceSquared(o, factory.CenterX, factory.CenterY);
                        if (distance >= 240L * 240 || world.GetZoneIndex(o.CenterX, o.CenterY) != factory.ZoneIndex)
                            continue;
                        if (level > ZBotDifficulty.Noob && distance < closest)
                        {
                            closest = distance;
                            enemy = o;
                        }
                        if ((AfterOpening || level < ZBotDifficulty.Skilled) && !factory.IsFort &&
                            CaptureImminent(factory, o, out double arrival) && arrival < captureAt)
                        {
                            capturer = o;
                            captureAt = arrival;
                        }
                    }
                }
                if (capturer != null)
                {
                    if (AfterOpening) continue;
                    if (NoticesProductionLoss(factory) &&
                        (!factory.Building || factory.ProductionTimeLeft > Math.Max(4, captureAt)))
                    {
                        if (factory.Queue.Count > 0 && advanced) orders.Cancel(factory, factory.Queue.Count - 1);
                        if (factory.Building && (!advanced || factory.Queue.Count == 0)) orders.Production(factory, null);
                        continue;
                    }
                }
                if (factory == home && fortCannonOrder != null) continue;
                bool replaceRepeat = false;
                if (!suspended &&
                    (level >= ZBotDifficulty.Skilled || !factory.Building && factory.Queue.Count == 0 || Occasion(factory.Id, (int)factory.BInit, 7) >= tuning.MissProduction) &&
                    PlanHoverProduction(factory, enemy, out replaceRepeat)) continue;
                if (level >= ZBotDifficulty.Skilled)
                {
                    PlanAdvancedFactory(factory, enemy, advanced, replaceRepeat);
                    continue;
                }
                if (!replaceRepeat && factory.Building && factory.CurUnit != "grunt" && factory.CurUnit != "jeep") continue;
                if (factory.Building && factory.BFinal - world.Time <= 4) continue;
                if (Occasion(factory.Id, (int)factory.BInit, 7) < tuning.MissProduction) continue;
                string best = null;
                double bestValue = double.NegativeInfinity;
                foreach (string type in world.ProductionUnits(factory))
                {
                    if (type == "grunt" && RejectsGrunts(level) || replaceRepeat && type == ZHovercraft.Type) continue;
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
                    if (level >= ZBotDifficulty.Alright)
                        value *= ProductionNeed(factory, stats, seconds, enemy);
                    if (type == factory.CurUnit) value *= 1.12;
                    if (value <= bestValue) continue;
                    bestValue = value; best = type;
                }
                if (best != null) orders.Production(factory, best);
            }
        }

        static int ProductionRole(ZUnitSettings stats) => stats.attack_radius >= 175 ? 2 : stats.move_speed >= 14 ? 0 : 1;

        double ProductionNeed(ZObject factory, ZUnitSettings stats, double buildSeconds, ZObject enemy)
        {
            int role = ProductionRole(stats);
            double score = 1 + .26 / (1 + productionRoles[role]);
            bool intercept = homeThreatened && (level < ZBotDifficulty.Skilled ||
                !double.IsInfinity(homeThreat.Deadline));
            var objective = frontFlag ?? (homeThreatened ? home : null);
            if (!factory.GetCreationMovePoint(out int x, out int y)) return score;
            var unit = ProducedRouteUnit(factory.Owner, stats, x, y);
            double travel = objective == null ? double.PositiveInfinity : TravelTo(objective);
            if (level >= ZBotDifficulty.Skilled)
            {
                if (intercept)
                {
                    objective = home;
                    travel = TravelTo(home);
                }
                else foreach (var front in activeFronts)
                {
                    if (front.Flag is not ZObject second || second == objective) continue;
                    double secondaryTravel = TravelTo(second);
                    if (secondaryTravel < travel) (objective, travel) = (second, secondaryTravel);
                }
            }
            if (objective == null || !double.IsFinite(travel)) return score;
            double deadline = intercept && (level < ZBotDifficulty.Skilled || objective == home)
                ? Math.Max(level >= ZBotDifficulty.Skilled ? 0 : 5, homeThreat.Deadline) :
                FrontPressure(objective, out double arrival) > 0 ? Math.Max(7, arrival + 7) : 20;
            double finish = buildSeconds + travel;
            if (finish <= deadline) score *= level >= ZBotDifficulty.Skilled ? 1.4 : 1.25;
            else if (enemy != null && finish > deadline * 2) score *= .88;
            if (!intercept && level < ZBotDifficulty.Skilled)
            {
                var forecast = ReinforcementsAt(objective);
                if (forecast.LeadThreat != null && finish <= forecast.LeadAt + 4)
                    score *= ScreenMatchup(stats.attack_radius, stats.move_speed, forecast.LeadThreat);
            }
            return score;

            double TravelTo(ZObject target)
            {
                var (endX, endY) = target.IsFort && target.GetCreationMovePoint(out int gateX, out int gateY)
                    ? (gateX, gateY) : (target.CenterX, target.CenterY);
                return RouteTimeFrom(unit, x, y, endX, endY, boarding: true);
            }
        }

        bool SupportProduction(ZObject factory, string type)
        {
            if ((type == "crane" ? !orders.CraneProductionAllowed : type != "apc" || world.Time < 75) ||
                DangerousFor(factory) != null) return false;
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
            if (Occasion(factory.Id, (int)(world.Time / 45), 13) > .30) return false;
            foreach (var other in producers)
                if (other.Type == "robot_factory" && other.BuildLevel >= 2 &&
                    ZAiGeometry.DistanceSquared(factory, other.CenterX, other.CenterY) < 240L * 240) return true;
            return false;
        }

        bool CaptureImminent(ZObject factory, ZObject enemy, out double time)
        {
            time = double.PositiveInfinity;
            if (!enemy.CanMove || enemy.IsShuttle || factory.ZoneIndex < 0 || factory.ZoneIndex >= world.Zones.Count) return false;
            var flag = world.Zones[factory.ZoneIndex].Flag;
            if (flag == null || !world.CanCaptureFlag(enemy.Owner, flag) || AfterOpening && !ApproachingCapture(enemy, flag))
                return false;
            time = SalvageTravel(enemy, flag.CenterX, flag.CenterY, boarding: true);
            if (time > 7) return false;
            foreach (var ally in allies)
                if (!ally.Stunned && ally.AiWeaponWait <= time &&
                    ally.CanAttackObject(enemy) && ally.WithinAttackRadius(enemy) &&
                    ZAiCombat.Exchange(ally, enemy, level >= ZBotDifficulty.Skilled) > 1.2) return false;
            return true;
        }

        // Rechecking the same job must not turn a missed cancellation into a certain one.
        bool NoticesProductionLoss(ZObject factory) => level >= ZBotDifficulty.Skilled ||
            Occasion(factory.Id, factory.ProductionCycle, 9) < tuning.RushCancelChance;

        void StopProductionBeforeCapture()
        {
            // Cancel on the last planning cycle that still leaves a one-second safety margin.
            double warning = AfterOpening ? 1 + tuning.Tactics : 1;
            foreach (var flag in world.Flags)
            {
                if (flag.Owner != team) continue;
                bool producing = false;
                foreach (var factory in flag.LinkedObjects)
                    if (factory.IsProducer && !factory.IsFort && factory.Owner == team &&
                        (factory.Building || AfterOpening && (factory.Queue.Count > 0 || suspendedProduction.ContainsKey(factory))))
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
                    if (AfterOpening ? !ApproachingCapture(enemy, flag) :
                        time > tuning.Tactics && (sight.HasLimitedInformation || !ApproachingCapture(enemy, flag))) continue;
                    if ((!AfterOpening || level < ZBotDifficulty.Skilled) && time > 0 && CanStopFlagRunner(enemy, time)) continue;
                    arrival = time;
                }
                if (double.IsInfinity(arrival)) continue;
                foreach (var factory in flag.LinkedObjects)
                {
                    if (!factory.IsProducer || factory.IsFort || factory.Owner != team || !NoticesProductionLoss(factory)) continue;
                    if (!AfterOpening)
                    {
                        if (factory.Building && factory.ProductionTimeLeft > arrival && orders.Production(factory, null))
                            suspendedProduction[factory] = world.Time + 4;
                        continue;
                    }
                    // Let the current unit leave before contact. Reassess the queue next cycle.
                    if (factory.Building && factory.ProductionTimeLeft + ZConst.TICK < arrival) continue;
                    if (factory.Building || factory.Queue.Count > 0) orders.DenyProduction(factory);
                    if (factory.ProductionDeniedOnCapture) suspendedProduction[factory] = world.Time + 4;
                }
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

        double FlagContactTime(ZObject unit, ZObject flag, double hold, double horizon)
        {
            bool moving = unit.IsMoving && unit.Waypoints.Count != 0 && unit.PathPlannedFor(unit.Waypoints[0]);
            if (!moving) return unit.IntersectsObject(flag) && hold <= horizon ? hold : double.PositiveInfinity;
            var (goalX, goalY) = unit.PathFinalPoint;
            var route = ObjectiveRoute(unit, goalX, goalY);
            if (route == null) return double.PositiveInfinity;
            // An unopposed flag order can capture before the footprints touch.
            // Count only visible defenders. Physical contact still has priority.
            if (level == ZBotDifficulty.Zod && AfterOpening && route.Count > 0 &&
                world.CanForecastFlagArrival(unit, flag))
            {
                int segment = 1;
                for (double t = hold; t <= horizon; t += ZConst.TICK)
                {
                    var (x, y) = SampleObjectiveRoute(route, t, ref segment);
                    if (!ZWorld.FlagInRange(unit, flag, x, y) || !world.OpenToFlag(unit, flag, x, y)) continue;
                    bool defended = false;
                    foreach (var ally in allies)
                        if (world.DefendsFlagArrival(ally, flag)) { defended = true; break; }
                    if (!defended) return t;
                    break;
                }
            }
            for (int i = 1; i < route.Count && route[i - 1].Time <= horizon; i++)
            {
                var from = route[i - 1];
                var to = route[i];
                double enter = RushFlagIntersection(unit, flag, from.X, from.Y, to.X, to.Y);
                if (!double.IsFinite(enter)) continue;
                double exit = 1 - RushFlagIntersection(unit, flag, to.X, to.Y, from.X, from.Y);
                double first = Math.Max(hold, At(enter));
                if (first <= horizon && (first <= At(exit) || i == route.Count - 1 && exit == 1)) return first;

                double At(double fraction) => from.Time + RushLegTime(unit, from.X, from.Y,
                    from.X + (int)Math.Round((to.X - from.X) * fraction),
                    from.Y + (int)Math.Round((to.Y - from.Y) * fraction), NaturalRushSpeed(unit),
                    unit.AiFormationSpeedLimit);
            }
            return double.PositiveInfinity;
        }

        void CountProductionForce()
        {
            Array.Clear(productionRoles, 0, productionRoles.Length);
            foreach (var unit in units)
            {
                if (unit.Health <= unit.MaxHealth / 3) continue;
                if (unit.CanAttack() && unit.U != null) productionRoles[ProductionRole(unit.U)]++;
            }
            foreach (var factory in producers)
            {
                if (factory.Building && factory.CurUnit != null &&
                    world.S.Unit(factory.CurUnit) is ZUnitSettings running && running.Damage > 0)
                    productionRoles[ProductionRole(running)]++;
            }
        }

        void PlanAdvancedFactory(ZObject factory, ZObject enemy, bool advanced, bool replaceRepeat)
        {
            if (!factory.IsFort && factory.StoredCannons.Count != 0) DeployFactoryCannon(factory, enemy);
            if (!AfterOpening && suspendedProduction.TryGetValue(factory, out double resume) && world.Time < resume) return;
            // In legacy mode the current unit also occupies a slot as the implicit repeat order.
            bool repeatOnly = !ZWorld.FifoQueueDeviation && factory.Queue.Count == 1 &&
                factory.Queue[0] == factory.CurUnit;
            if (factory.Queue.Count != 0 && !repeatOnly) return;
            double remaining = factory.Building ? factory.ProductionTimeLeft : 0;
            if (factory.IsFort && remaining <= 9 && ElectrobotOpportunity(factory, remaining) &&
                RecordAdvancedProduction(factory, ZElectro.Type, queue: factory.Building))
            {
                if (factory.BuiltCount == 0 && factory.CurUnit == ZElectro.Type) openingFortVehicle = ZElectro.Type;
                return;
            }
            if (factory == home && factory.BuiltCount == 0 && !EmergencyAtHome)
            {
                if (openingFortVehicle != null && factory.Building && factory.CurUnit == openingFortVehicle) return;
                // A grunt-only force cannot match a captured tank with a second scout.
                if (world.Time <= 12 && factory.Queue.Count == 0 &&
                    !units.Exists(u => IsTankThreat(u) || u.IsRobot && u.Type != "grunt") &&
                    objectives.Exists(o => o.Owner == Team.Neutral && IsTankThreat(o) && o.CanBeEntered()) &&
                    !System.Linq.Enumerable.Contains(world.ProductionUnits(factory), "light") &&
                    System.Linq.Enumerable.Contains(world.ProductionUnits(factory), ZElectro.Type) &&
                    (factory.CurUnit == ZElectro.Type || RecordAdvancedProduction(factory, ZElectro.Type, queue: false)))
                {
                    openingFortVehicle = ZElectro.Type;
                    return;
                }
                if (world.Time <= 12 && units.Count >= 4 && PlanOpeningFortVehicle(factory)) return;
            }
            if (remaining > 6 && productionReviews.TryGetValue(factory, out var previous) &&
                previous.Cycle == factory.ProductionCycle && world.Time < previous.Review) return;
            productionReviews[factory] = (factory.ProductionCycle, world.Time + 2.5);

            var available = world.ProductionUnits(factory);
            bool better = false, mobile = false, betterCannon = false;
            foreach (string type in available)
            {
                if (type == "grunt" || world.S.Unit(type) is not ZUnitSettings stats || stats.Damage <= 0) continue;
                if (ZBuildLists.IsCannon(type)) { betterCannon |= type != "gatling"; continue; }
                mobile = true;
                if (!LowTechProduction(type) && type != "apc") better = true;
            }
            if (factory.Type == "robot_factory" && factory.BuiltCount == 0 &&
                factory.Queue.Count == 0 && !EmergencyAtHome && allies.Exists(u => u.Type == "light") &&
                !allies.Exists(u => IsTankThreat(u) && u.Type != "light") &&
                !enemies.Exists(u => IsTankThreat(u) && u.Type != "light") &&
                System.Linq.Enumerable.Contains(world.ProductionUnits(home), "light") &&
                System.Linq.Enumerable.Contains(available, "psycho") &&
                (factory.CurUnit == "psycho" || factory.ProductionProgress < .10 &&
                    RecordAdvancedProduction(factory, "psycho", queue: false))) return;
            if (factory.Type == "robot_factory" && factory.BuiltCount == 0 &&
                factory.Queue.Count == 0 && !EmergencyAtHome && !allies.Exists(IsTankThreat) && !enemies.Exists(IsTankThreat) &&
                System.Linq.Enumerable.Contains(available, "pyro") &&
                (factory.CurUnit == "pyro" || factory.ProductionProgress < .10 &&
                    RecordAdvancedProduction(factory, "pyro", queue: false))) return;
            // Stun provides a firing window for the escort. Raw damage per build second
            // omits that contribution. Use one legal fort slot without scrapping progress.
            if (factory.IsFort && factory.Building && factory.CurUnit == ZElectro.Type &&
                remaining > 9 && !homeThreatened && !EmergencyAtHome) return;
            if (factory.IsFort && remaining <= 9 && NeedsElectrobotCover())
                foreach (string type in available)
                    if (type == ZElectro.Type && RecordAdvancedProduction(factory, type, queue: factory.Building)) return;
            bool Excluded(string type) => replaceRepeat && type == ZHovercraft.Type ||
                type == "gatling" && (mobile || betterCannon) || type == "grunt";
            bool cannonOnly = !mobile && !factory.IsFort && factory.StoredCannons.Count == 0 &&
                world.CannonsInZone(factory) < ZObject.MAX_STORED_CANNONS;

            var focus = ProductionFocus(factory, enemy);
            double deadline = FirstProductionContact(focus);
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
            double currentMerit = current != null ? ProductionMerit(factory, current, remaining, enemy) : 0;
            double currentTime = current != null ? factory.BuildTimeModified(current.build_time) : 0;
            double keepValue = DeliveryScore(currentMerit, remaining, deadline, exponent);
            bool replaceDefault = current != null && (Excluded(current.name) ||
                better && !timelyJeep && current.name == "jeep" && remaining > 12);
            string bestNext = null, bestRestart = null;
            double nextValue = 0, restartValue = 0;
            foreach (string type in available)
            {
                if (Excluded(type)) continue;
                var stats = world.S.Unit(type);
                if (stats == null) continue;
                if (ZBuildLists.IsCannon(type) && (!cannonOnly || !FindFactoryCannonSpot(factory, stats, enemy, out _, out _)))
                    continue;
                if (current == null && advanced && enemy == null && SupportProduction(factory, type))
                {
                    RecordAdvancedProduction(factory, type, queue: false);
                    return;
                }
                if (stats.Damage <= 0) continue;
                double seconds = Math.Max(1, factory.BuildTimeModified(stats.build_time));
                double merit = ProductionMerit(factory, stats, seconds, enemy);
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
                if (bestNext != null) RecordAdvancedProduction(factory, bestNext, queue: false);
                return;
            }
            // Reordering the same two units exposes the opportunity cost of discarded build time.
            double switchingCost = 1.24 + .55 * factory.ProductionProgress;
            if (bestRestart != null && (replaceDefault ||
                remaining > 9 && world.Time - factory.BInit >= 12 &&
                restartValue > (keepValue + nextValue) * switchingCost))
                RecordAdvancedProduction(factory, bestRestart, queue: false);
            else if (remaining <= 9 && bestNext != null && bestNext != current.name)
                RecordAdvancedProduction(factory, bestNext, queue: true);
        }

        // Compare isolated duels per second to first contact. The ordinary production
        // plan handles crossfire, unavailable measurements and emergency orders.
        bool ElectrobotOpportunity(ZObject fort, double remaining)
        {
            if (!CanUseCombatTables || EmergencyAtHome || homeThreatened || fort.Queue.Count != 0 ||
                !ZWorld.ElectrobotDeviation || !world.DuelAllowsUnit(ZElectro.Type) ||
                units.Exists(u => u.IsElectroWeapon) ||
                producers.Exists(p => p.CurUnit == ZElectro.Type || p.Queue.Contains(ZElectro.Type)) ||
                !fort.GetCreationMovePoint(out int x, out int y)) return false;
            var options = world.ProductionUnits(fort);
            if (!System.Linq.Enumerable.Contains(options, ZElectro.Type)) return false;
            ZObject target = null;
            long nearest = long.MaxValue;
            foreach (var foe in enemies)
            {
                if (!foe.IsUnit || foe.IsMinion || foe.IsFortDefender || !foe.CanAttack()) continue;
                long distance = ZAiGeometry.DistanceSquared(foe, x, y);
                if (distance >= nearest || !MatchesFreshReference(foe)) continue;
                bool protectedTarget = false;
                foreach (var support in enemies)
                    if (support != foe && !support.IsMinion && support.CanAttack() && support.WithinAttackRadius(foe))
                    {
                        protectedTarget = true;
                        break;
                    }
                if (!protectedTarget) (target, nearest) = (foe, distance);
            }
            if (target == null) return false;
            int terrain = (int)world.Map.ClassAt(target.CenterX >> 4, target.CenterY >> 4);
            if (terrain > (int)ZClass.Water) return false;
            int opponent = NativeReferenceUnit(target);
            double electro = Score(ZElectro.Type);
            if (electro <= 0) return false;
            foreach (string type in options)
                if (type != ZElectro.Type && type != "grunt" && !ZBuildLists.IsCannon(type) &&
                    Score(type) >= electro) return false;
            return true;

            double Score(string type)
            {
                if (world.S.Unit(type) is not ZUnitSettings stats || stats.Damage <= 0) return 0;
                int wins = ProductionDuelWins(terrain, type, opponent);
                if (wins <= 0 || type == ZElectro.Type && wins < CombatReferenceBand) return 0;
                var unit = ProducedRouteUnit(team, stats, x, y);
                unit.AttackRadius = stats.attack_radius;
                var (fx, fy) = FiringApproach(unit, target);
                if (type == ZElectro.Type)
                    foreach (var support in enemies)
                        if (support != target && !support.IsMinion && support.CanAttack() &&
                            ZAiGeometry.DistanceSquared(support, fx, fy) <= (long)support.AttackRadius * support.AttackRadius)
                            return 0;
                double travel = RouteTimeFrom(unit, x, y, fx, fy);
                return wins / (remaining + Math.Max(1, fort.BuildTimeModified(stats.build_time)) + travel);
            }
        }

        bool NeedsElectrobotCover()
        {
            if (!AfterOpening || EmergencyAtHome || homeThreatened || !world.UseAi2026TacticalGroups ||
                !ZWorld.ElectrobotDeviation || !world.DuelAllowsUnit(ZElectro.Type) ||
                !enemies.Exists(e => IsTankThreat(e) && e.CanBeStunned())) return false;
            foreach (var producer in producers)
                if (producer.Building && producer.CurUnit == ZElectro.Type ||
                    producer.Queue.Contains(ZElectro.Type)) return false;
            int escorts = 0;
            bool armor = false;
            foreach (var ally in units)
            {
                if (ally.IsElectroWeapon) return false;
                if (!ally.CanAttack() || IsFortGuard(ally) || ally.Health < ally.MaxHealth / 3) continue;
                if (IsTankThreat(ally)) armor = true;
                else if (ally.IsRobot && ally.HasExplosives()) escorts++;
            }
            return escorts >= 2 && (armor || producers.Exists(p => !p.Destroyed && p.Type == "vehicle_factory"));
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
            bool needsEarlyDelivery = opposing >= own * .95;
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
            if (best == null || best != fort.CurUnit && !RecordAdvancedProduction(fort, best, queue: false)) return false;
            openingFortVehicle = best;
            return true;
        }

        static int ProductionDuelWins(int terrain, string type, int opponent)
        {
            int own = DuelTypeIndex(type);
            if (own < 0 || opponent < 0) return -1;
            bool kite = !ZAi2026CombatTables.HitAndRunWinsLess(terrain, own, opponent);
            int result = ZAi2026CombatTables.Solo(terrain, own, opponent, kite);
            if (result == ZAi2026CombatTables.Missing) result = ZAi2026CombatTables.Solo(terrain, own, opponent, false);
            return result == ZAi2026CombatTables.Missing ? -1 : result & 15;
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
                if (!rankCoverage && score >= best || !world.CannonPlacable(factory, x, y, allowReplacement: false)) continue;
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

        bool RecordAdvancedProduction(ZObject factory, string type, bool queue)
        {
            string previous = queue ? null : factory.CurUnit;
            if (!(queue ? orders.QueueProduction(factory, type) : orders.Production(factory, type))) return false;
            if (previous != null && previous != factory.CurUnit)
            {
                if (world.S.Unit(previous) is ZUnitSettings replaced && replaced.Damage > 0)
                    productionRoles[ProductionRole(replaced)]--;
            }
            if (world.S.Unit(type) is ZUnitSettings stats && stats.Damage > 0) productionRoles[ProductionRole(stats)]++;
            return true;
        }

        ZObject ProductionFocus(ZObject factory, ZObject enemy)
        {
            if (enemy != null || homeThreatened && homeThreat.Deadline <= 24) return factory;
            ZObject nearest = null;
            foreach (var front in activeFronts)
                if (front.Flag != null && (nearest == null ||
                    ZAiGeometry.Distance(factory, front.Flag) < ZAiGeometry.Distance(factory, nearest)))
                    nearest = front.Flag;
            return nearest ?? factory;
        }

        double FirstProductionContact(ZObject focus) => ReinforcementsAt(focus).First;

        double ProductionMerit(ZObject factory, ZUnitSettings stats, double seconds, ZObject enemy)
        {
            double merit = Value(stats) * ProductionNeed(factory, stats, seconds, enemy);
            if (factory.Type == "vehicle_factory" && stats.name is "medium" or "heavy" or ZMTank.Type &&
                world.S.Unit("light") is ZUnitSettings light && light.MaxHealth > 0 &&
                home.GetCreationMovePoint(out int gx, out int gy) &&
                allies.Exists(gun => gun.Type is "howitzer" or "missile_cannon" && gun.CanAttack() &&
                    ZAiGeometry.DistanceSquared(gun, gx, gy) <= 176L * 176) &&
                enemies.Exists(e => e.Type == "howitzer" || IsTankThreat(e) && e.MaxHealth > light.MaxHealth))
                merit *= (double)stats.MaxHealth / light.MaxHealth;
            return merit;
        }

        static double DeliveryScore(double merit, double seconds, double deadline, double exponent) =>
            merit / (Math.Pow(12 + seconds, exponent) * (1 + Math.Max(0, seconds - deadline) / 75));
    }
}

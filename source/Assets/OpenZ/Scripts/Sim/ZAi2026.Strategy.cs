using System;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly double[] military = new double[2], territory = new double[2], production = new double[2], security = new double[2];
        readonly double[] forecasts = new double[3];
        readonly double[] outputByDeadline = new double[3];
        double ownNinetySecondOutput;
        ZObject assaultFort;
        double assaultUntil, assaultArrival, nextAssault, behindSince = -1, strategicRatio = 1, lastTerritory, lastTerritoryAt;
        bool earlyAssaultUsed;
        readonly int[] productionRoles = new int[3];

        void EvaluateStrategy()
        {
            Array.Clear(military, 0, 2); Array.Clear(territory, 0, 2);
            Array.Clear(production, 0, 2); Array.Clear(security, 0, 2);
            Array.Clear(outputByDeadline, 0, outputByDeadline.Length);
            ownNinetySecondOutput = 0;
            foreach (var a in allies) military[0] += ZAiCombat.Power(a);
            foreach (var producer in producers) AssessOutput(producer);
            foreach (var o in world.Objects)
                if (o.Owner != team && o.Owner != Team.Neutral && world.AreAllied(team, o.Owner) && Alive(o) && o.IsProducer)
                    AssessOutput(o);
            production[0] = ownNinetySecondOutput;
            foreach (var item in contacts.Values)
            {
                double confidence = Math.Max(0, 1 - (world.Time - item.SeenAt) / tuning.Memory);
                military[1] += item.Power * confidence;
                if (!item.Producer) continue;
                var expected = world.S.Unit(item.Type == "robot_factory" ? "tough" : "light");
                if (expected != null) production[1] += confidence * 90 / Math.Max(1, expected.build_time) * Value(expected);
            }
            if (level >= ZBotDifficulty.Skilled) RefreshEnemyProduction();

            foreach (var flag in world.Flags)
            {
                bool ours = flag.Owner != Team.Neutral && world.AreAllied(team, flag.Owner);
                if (ours || flag.Owner != Team.Neutral && sight.CanSee(flag.CenterX, flag.CenterY, false))
                    territory[ours ? 0 : 1] += level > ZBotDifficulty.Noob ? FlagImportance(flag) : 1;
            }
            foreach (var fort in forts)
                security[0] += 1 / (1 + ZAiTeamPlay.FortThreat(fort, enemies).Urgency);
            foreach (var enemy in enemies)
                if (enemy.IsFort) security[1] += 1 + FortGuards(enemy) / Math.Max(1, military[1]);

            double force = Ratio(military), build = Ratio(production), land = Ratio(territory), fortsRatio = Ratio(security);
            strategicRatio = .4 * force + .25 * build + .20 * land + .15 * fortsRatio;
            for (int i = 0; i < forecasts.Length; i++)
            {
                double span = level >= ZBotDifficulty.Skilled ? ForecastWindows[i] / 90d : (i + 1) / 3d;
                double usableOutput = level == ZBotDifficulty.Zod ? outputByDeadline[i] : production[0] * span;
                double expectedOutput = production[1] * span;
                double hostileOutput = level >= ZBotDifficulty.Skilled ?
                    Math.Max(expectedOutput, enemyOutputByDeadline[i]) : expectedOutput;
                forecasts[i] = (military[0] + usableOutput + 1) / (military[1] + hostileOutput + 1);
            }
            if (tuning.AdvancedTacticChance == 0) return;

            bool falling = lastTerritoryAt > 0 && land < .75 && land < lastTerritory * .90;
            if (lastTerritoryAt == 0 || world.Time - lastTerritoryAt >= 30)
            {
                lastTerritoryAt = world.Time;
                lastTerritory = land;
            }
            bool behind = force < .8 && build < .7 && forecasts[1] < .8;
            if (behind)
            {
                if (behindSince < 0) behindSince = world.Time;
            }
            else behindSince = -1;
            bool desperate = behindSince >= 0 && world.Time - behindSince >= 30 ||
                falling && forecasts[1] < .85 || homeThreat.Urgency > 2 && forecasts[0] < .85;

            if (assaultFort != null && world.Time < assaultUntil && assaultFort.CanEnterFort(team) &&
                sight.CanSee(assaultFort.CenterX, assaultFort.CenterY, false)) return;
            assaultFort = null;
            if (world.Time < nextAssault) return;

            bool early = world.Time < 300;
            if (early && !desperate && (earlyAssaultUsed || world.Time < tuning.EarlyAssaultStart)) return;
            double best = 0;
            foreach (var fort in enemies)
            {
                if (!fort.IsFort || !fort.CanEnterFort(team) || !fort.GetCreationMovePoint(out int x, out int y) ||
                    !AllowsTactic(Tactic.FortAssault, fort.Id, (int)(world.Time / 60))) continue;
                double defenders = FortGuards(fort);
                double attackers = 0;
                int timely = 0;
                foreach (var unit in units)
                {
                    if (!EligibleAssault(unit) || ZAiGeometry.DistanceSquared(unit, x, y) > 820L * 820) continue;
                    double arrival = SalvageTravel(unit, x, y);
                    if (arrival > (level == ZBotDifficulty.Zod ? 32 : 27)) continue;
                    attackers += Math.Max(1, ZAiCombat.Power(unit));
                    timely++;
                }
                if (timely < (desperate ? 1 : 2) || attackers <= 0) continue;
                double opportunity = (attackers + 15) / (defenders + 15);
                double needed = desperate ? .75 : early ? 2 : 1.45;
                if (level == ZBotDifficulty.Alright && !desperate) needed += .15;
                if (opportunity < needed || opportunity <= best) continue;
                if (early && !desperate && level != ZBotDifficulty.Zod &&
                    Occasion(fort.Id, (int)(world.Time / 30), 8) >= tuning.EarlyAssaultChance)
                {
                    nextAssault = world.Time + 15;
                    continue;
                }
                best = opportunity;
                assaultFort = fort;
            }
            if (assaultFort == null) return;
            diversionUnit = null;
            earlyAssaultUsed |= early;
            assaultArrival = world.Time + (level == ZBotDifficulty.Zod ? 16 : 11);
            assaultUntil = assaultArrival + 9;
            nextAssault = assaultUntil + 10;
        }

        static double Ratio(double[] value) => Math.Min(3, (value[0] + 1) / (value[1] + 1));

        void AssessOutput(ZObject producer)
        {
            ownNinetySecondOutput += Output(producer, 90);
            if (level != ZBotDifficulty.Zod) return;
            for (int i = 0; i < ForecastWindows.Length; i++)
                outputByDeadline[i] += Output(producer, ForecastWindows[i]);
        }

        double FortGuards(ZObject fort)
        {
            double sum = 0;
            foreach (var unit in enemies)
            {
                if (!unit.IsUnit || !world.AreAllied(unit.Owner, fort.Owner)) continue;
                double distance = ZAiGeometry.Distance(unit, fort);
                if (distance < 430) sum += ZAiCombat.Power(unit) * (1 - distance / 625);
            }
            return sum;
        }

        bool EligibleAssault(ZObject unit)
        {
            if (unit.Type == "crane") return CanAssaultWithCrane(unit) && unit.Health > unit.MaxHealth / 2;
            return unit.CanMove && unit.Health > unit.MaxHealth / 3;
        }

        bool CanAssaultWithCrane(ZObject crane) =>
            Occasion(crane.Id, 0, (int)Tactic.CraneAssault) < tuning.CraneAssaultChance;

        bool AssaultReady => assaultFort != null && Alive(assaultFort) &&
            sight.CanSee(assaultFort.CenterX, assaultFort.CenterY, false);

        void TryTakeOpenFort()
        {
            foreach (var fort in enemies)
            {
                if (!fort.IsFort || !fort.CanEnterFort(team) || !fort.GetCreationMovePoint(out int x, out int y) ||
                    !sight.CanSee(x, y) || GateIsDefended(fort, x, y)) continue;

                ZObject entrant = null;
                double quickest = level >= ZBotDifficulty.Skilled ? 40 : level == ZBotDifficulty.Alright ? 30 : 24;
                if (homeThreatened) quickest = Math.Min(quickest, homeThreat.Deadline - 2);
                var roof = fort.FortDefenderMan;
                double roofDamage = 0;
                if (roof != null && enemies.Contains(roof))
                {
                    roofDamage = roof.Damage * 2;
                    roofDamage += Math.Min(2, roof.FortDefenderGrenades) * world.S.grenade_damage * ZConst.MAX_UNIT_HEALTH;
                }
                foreach (var unit in units)
                {
                    if (unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.EnterFort &&
                        unit.Waypoints[0].refId == fort.Id) { entrant = null; break; }
                    if (unit == sortieCrew || planned.Contains(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                        HasMissionOtherThanCombat(unit) || unit.Health <= roofDamage ||
                        (unit.Type == "crane" && !CanAssaultWithCrane(unit))) continue;
                    long distanceSquared = ZAiGeometry.DistanceSquared(unit, x, y);
                    if (distanceSquared > 420L * 420) continue;
                    double distance = Math.Sqrt(distanceSquared);
                    double arrival = level == ZBotDifficulty.Zod ? SalvageTravel(unit, x, y) :
                        distance / AssaultSpeed(unit, distance);
                    if (arrival >= quickest || !Reachable(unit, x, y, 2) ||
                        level >= ZBotDifficulty.Alright && !CanSurviveFortApproach(unit, fort, x, y, arrival)) continue;
                    quickest = arrival;
                    entrant = unit;
                }
                // An exposed gate is a local opportunity. A lone tank can exploit it before the next strategic round.
                if (entrant != null && Issue(entrant, fort, WpMode.EnterFort)) return;
            }
        }

        bool GateIsDefended(ZObject fort, int x, int y)
        {
            foreach (var enemy in enemies)
                if (world.AreAllied(enemy.Owner, fort.Owner) && GuardsGate(enemy, fort, x, y)) return true;
            return false;
        }

        static bool GuardsGate(ZObject enemy, ZObject fort, int x, int y)
        {
            if (!enemy.IsUnit || enemy.IsFortDefender || !enemy.CanAttack()) return false;
            int guardRadius = Math.Max(160, enemy.AttackRadius + 32);
            return ZAiGeometry.DistanceSquared(enemy, x, y) <= (long)guardRadius * guardRadius ||
                ZAiGeometry.DistanceSquared(enemy, fort.CenterX, fort.CenterY) <= (long)guardRadius * guardRadius;
        }

        bool TryAssault(ZObject unit)
        {
            if (!AssaultReady || !EligibleAssault(unit) || !assaultFort.GetCreationMovePoint(out int x, out int y)) return false;
            double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y));
            double speed = AssaultSpeed(unit, distance);
            double arrival = distance / speed;
            if (distance > 820 || world.Time + arrival + 2 < assaultArrival || world.Time + arrival > assaultUntil + 5 ||
                HasMissionOtherThanCombat(unit) || InWithdrawalArea(unit, x, y) || !Reachable(unit, x, y, 2)) return false;
            if (!CanSurviveFortApproach(unit, assaultFort, x, y, arrival))
                return TrySuppressFortGuard(unit, assaultFort, x, y);
            return Issue(unit, assaultFort, WpMode.EnterFort);
        }

        double AssaultSpeed(ZObject unit, double distance)
        {
            double speed = Math.Max(1, unit.MoveSpeed);
            var behavior = unit.Behavior;
            if (behavior == null || !behavior.On(ZBehaviorKey.Boost)) return speed;
            if (unit.IsRunning && unit.RealMoveSpeed > speed)
                return speed + (unit.RealMoveSpeed - speed) * Math.Min(1, 160 / Math.Max(1, distance));
            if (unit.Health < unit.MaxHealth * .65 || distance > 250) return speed;
            double bonus = (behavior[ZBehaviorKey.BoostSpeed] - 1) * behavior[ZBehaviorKey.BoostChance] / 100;
            return speed * (1 + .20 * Math.Max(0, bonus));
        }

        static bool HasMissionOtherThanCombat(ZObject unit)
        {
            if (unit.Waypoints.Count == 0) return false;
            var order = unit.Waypoints[0];
            return order.mode != WpMode.Move && order.mode != WpMode.Attack && order.mode != WpMode.Agro;
        }

        double FlagImportance(ZObject flag)
        {
            double value = 10;
            foreach (var o in flag.LinkedObjects)
            {
                if (o.IsProducer && !o.IsFort) value += 13 + 2 * o.BuildLevel;
                else if (o.Type == "repair" || o.Type == "radar") value += 6;
                else if (o.IsBridge) value += 5;
            }
            return value;
        }

        double Value(ZUnitSettings stats)
        {
            if (stats.name == ZFlameTank.Type)
                return (Value(world.S.Unit(ZMTank.Type)) + Value(world.S.Unit("heavy"))) * .5;
            double reload = Math.Max(.2, stats.attack_speed);
            double hit = stats.attack_missile_speed > 0 ? 1 : Math.Max(.05, stats.attack_damage_chance);
            double firepower = Math.Max(1, stats.Damage * hit / reload);
            double reach = 1 + Math.Min(450, stats.attack_radius) / 600d;
            return Math.Sqrt(Math.Max(1, stats.MaxHealth) * firepower) * reach * Math.Max(1, stats.group_amount);
        }

        double Output(ZObject factory, int horizon)
        {
            if (world.UnitLimitReached(factory.Owner)) return 0;
            if (factory.CurUnit == null)
            {
                double potential = 0;
                foreach (string type in world.ProductionUnits(factory))
                {
                    var stats = world.S.Unit(type);
                    if (stats == null || stats.Damage <= 0) continue;
                    double cycle = Math.Max(1, factory.BuildTimeModified(stats.build_time));
                    potential = Math.Max(potential, Math.Floor(horizon / cycle) * Value(stats));
                }
                return potential * .55;
            }
            var running = world.S.Unit(factory.CurUnit);
            if (running == null) return 0;
            double arrival = Math.Max(0, factory.BFinal - world.Time), output = 0;
            if (arrival > horizon) return 0;
            output += Value(running);
            foreach (var queued in factory.Queue)
            {
                var stats = world.S.Unit(queued);
                if (stats == null) continue;
                arrival += Math.Max(1, factory.BuildTimeModified(stats.build_time));
                if (arrival > horizon) return output;
                output += Value(stats);
            }
            if (factory.RepeatProduction)
                output += Math.Floor((horizon - arrival) / Math.Max(1, factory.BuildTimeModified(running.build_time))) * Value(running);
            return output;
        }

        void PlanProduction()
        {
            Array.Clear(productionRoles, 0, productionRoles.Length);
            if (level == ZBotDifficulty.Zod) CountProductionMatchups();
            if (level >= ZBotDifficulty.Skilled)
            {
                foreach (var unit in units)
                    if (unit.CanAttack() && unit.Health > unit.MaxHealth / 3 && unit.U != null)
                        productionRoles[ProductionRole(unit.U)]++;
                foreach (var producer in producers)
                    if (producer.Building && producer.CurUnit != null &&
                        world.S.Unit(producer.CurUnit) is ZUnitSettings running && running.Damage > 0)
                        productionRoles[ProductionRole(running)]++;
            }
            foreach (var factory in producers)
            {
                bool advanced = AllowsTactic(Tactic.ProductionResponse, factory.Id);
                ZObject enemy = null, capturer = null;
                double closest = double.PositiveInfinity, captureAt = double.PositiveInfinity;
                if (level > ZBotDifficulty.Noob)
                    foreach (var o in enemies)
                        if (o.IsMobile && ZAiGeometry.DistanceSquared(o, factory.CenterX, factory.CenterY) < 240L * 240 &&
                            world.GetZoneIndex(o.CenterX, o.CenterY) == factory.ZoneIndex)
                        {
                            double distance = ZAiGeometry.Distance(o, factory);
                            if (distance < closest) { closest = distance; enemy = o; }
                            if (!factory.IsFort && CaptureImminent(factory, o, out double arrival) && arrival < captureAt)
                            { capturer = o; captureAt = arrival; }
                        }
                if (capturer != null && Occasion(factory.Id, capturer.Id, 9) < tuning.CancelChance &&
                    (!factory.Building || factory.ProductionTimeLeft > Math.Max(4, captureAt)))
                {
                    if (level != ZBotDifficulty.Zod)
                    {
                        if (factory.Queue.Count > 0 && advanced) orders.CancelLast(factory);
                        if (factory.Building && (!advanced || factory.Queue.Count == 0)) orders.Production(factory, null);
                        continue;
                    }
                    var flag = world.Zones[factory.ZoneIndex].Flag;
                    double dx = flag.CenterX - capturer.CenterX, dy = flag.CenterY - capturer.CenterY;
                    if (captureAt <= 2.4 && (dx * dx + dy * dy <= 30 * 30 ||
                        dx * capturer.Dx + dy * capturer.Dy > 2 * Math.Sqrt(dx * dx + dy * dy)))
                    {
                        if (factory.Building && orders.Production(factory, null))
                            suspendedProduction[factory] = world.Time + 4;
                        continue;
                    }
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
            if (flag == null || !world.CanCaptureFlag(enemy.Owner, flag)) return false;
            time = level == ZBotDifficulty.Zod ? SalvageTravel(enemy, flag.CenterX, flag.CenterY, boarding: true) :
                ZAiGeometry.Distance(flag, enemy) / Math.Max(1, enemy.MoveSpeed);
            if (time > 7) return false;
            foreach (var ally in allies)
                if (!ally.Stunned && ally.AiWeaponWait <= time &&
                    ally.CanAttackObject(enemy) && ally.WithinAttackRadius(enemy) &&
                    ZAiCombat.Exchange(ally, enemy, level >= ZBotDifficulty.Skilled) > 1.2) return false;
            return true;
        }
    }
}

using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const int ForecastHorizon = 120;
        static readonly int[] ForecastWindows = { 30, 60, ForecastHorizon };
        readonly double[] enemyOutputByDeadline = new double[ForecastWindows.Length];
        readonly List<EnemyReinforcement> reinforcements = new();
        readonly Dictionary<int, FrontForecast> frontForecasts = new();
        readonly List<(Team Owner, string Type, int X, int Y, double Time)> newEnemyContacts = new();
        readonly Dictionary<int, (Team Owner, string Type, double Time)> observedDepartures = new();
        readonly int[] enemyProductionSlots = new int[(int)Team.Black + 1];
        bool observedOpening;
        double enemyProductionObservedAt;
        readonly Dictionary<(int Factory, Team Owner, int StartX, int StartY, ZUnitSettings Stats, int X, int Y), double> forecastTravel = new();
        bool temporaryForecastGrid;
        int forecastPathVersion;
        long forecastTick = -1;
        bool productionObservationChanged;

        void BeginForecastCycle()
        {
            if (world.Path.Version != forecastPathVersion)
            {
                forecastTravel.Clear();
                forecastPathVersion = world.Path.Version;
                forecastTick = -1;
            }
            if (forecastTick == world.TickIndex) return;
            frontForecasts.Clear();
            forecastTick = world.TickIndex;
        }

        double TimeUntilReady(EnemyReinforcement entry) =>
            entry.Time - (world.Time - enemyProductionObservedAt);

        readonly struct EnemyReinforcement
        {
            internal readonly int Factory, X, Y, Slots;
            internal readonly Team Owner;
            internal readonly ZUnitSettings Stats;
            internal readonly double Time, Power;

            internal EnemyReinforcement(ZObject factory, int x, int y, ZUnitSettings stats, double time, double power)
            {
                Factory = factory.Id;
                Owner = factory.Owner;
                X = x;
                Y = y;
                Stats = stats;
                Time = time;
                Power = power;
                Slots = Math.Max(1, stats.group_amount);
            }
        }

        internal readonly struct FrontForecast
        {
            internal readonly double Near, Soon, Later, First, LeadAt;
            internal readonly ZUnitSettings LeadThreat;

            internal FrontForecast(double near, double soon, double later, double first, ZUnitSettings leadThreat, double leadAt)
            {
                Near = near;
                Soon = soon;
                Later = later;
                First = first;
                LeadThreat = leadThreat;
                LeadAt = leadAt;
            }
        }

        void RefreshEnemyProduction()
        {
            productionObservationChanged = false;
            // Readiness and composition change more often than travel geometry. Only retain
            // ordinary grid estimates across observations, never a team's temporary view.
            temporaryForecastGrid |= world.FogRockTiles(team) != null || world.Path.HasRepairedBridgePreview;
            if (temporaryForecastGrid || forecastTravel.Count >= 4096) forecastTravel.Clear();
            temporaryForecastGrid = false;
            enemyProductionObservedAt = world.Time;
            reinforcements.Clear();
            frontForecasts.Clear();
            Array.Clear(enemyOutputByDeadline, 0, enemyOutputByDeadline.Length);
            for (int i = 1; i < enemyProductionSlots.Length; i++)
                enemyProductionSlots[i] = -1;

            if (level == ZBotDifficulty.Zod)
            {
                foreach (var factory in world.ServerActors())
                {
                    if (!factory.IsProducer || !Alive(factory) || factory.Owner == Team.Neutral ||
                        world.AreAllied(team, factory.Owner)) continue;
                    int owner = (int)factory.Owner;
                    if (enemyProductionSlots[owner] < 0)
                        enemyProductionSlots[owner] = Math.Max(0, ZWorld.MAX_UNITS_PER_TEAM - world.UnitCount(factory.Owner));
                    if (enemyProductionSlots[owner] != 0) ReadCommittedProduction(factory);
                }
            }
            else
            {
                LearnObservedDepartures();
                foreach (var factory in objectives)
                    if (factory.IsProducer && HostileSite(factory))
                        EstimateObservedProduction(factory);
            }

            reinforcements.Sort((a, b) =>
            {
                int order = a.Time.CompareTo(b.Time);
                return order != 0 ? order : a.Factory.CompareTo(b.Factory);
            });
            int kept = 0;
            for (int index = 0; index < reinforcements.Count; index++)
            {
                var entry = reinforcements[index];
                int owner = (int)entry.Owner;
                if (level == ZBotDifficulty.Zod)
                {
                    if (enemyProductionSlots[owner] <= 0) continue;
                    enemyProductionSlots[owner] -= entry.Slots;
                }
                for (int i = 0; i < ForecastWindows.Length; i++)
                    if (entry.Time <= ForecastWindows[i]) enemyOutputByDeadline[i] += entry.Power;
                if (kept != index) reinforcements[kept] = entry;
                kept++;
            }
            if (kept < reinforcements.Count) reinforcements.RemoveRange(kept, reinforcements.Count - kept);
        }

        void ReadCommittedProduction(ZObject factory)
        {
            if (!factory.Building || factory.CurUnit == null || !world.DuelAllowsUnit(factory.CurUnit) ||
                !factory.GetCreationMovePoint(out int x, out int y)) return;
            var running = world.S.Unit(factory.CurUnit);
            if (running == null) return;
            double ready = factory.ProductionTimeLeft;
            AddReinforcement(factory, x, y, running, ready, 1);
            var last = running;
            bool loop = ZWorld.FifoQueueDeviation && ZWorld.RepeatQueueDeviation && factory.RepeatQueue;
            foreach (var type in factory.Queue)
            {
                var stats = world.S.Unit(type);
                if (stats == null || !world.DuelAllowsUnit(type) || !ZBuildLists.InList(factory.Type, factory.BuildLevel, type))
                {
                    if (loop) continue;
                    return;
                }
                ready += Math.Max(1, factory.BuildTimeModified(stats.build_time));
                if (ready > ForecastHorizon) return;
                AddReinforcement(factory, x, y, stats, ready, 1);
                last = stats;
            }

            if (loop)
            {
                // Forecast one extra lap. Orders sent after observation can change the loop.
                AddRepeat(running);
                foreach (var type in factory.Queue)
                {
                    var stats = world.S.Unit(type);
                    if (stats != null && world.DuelAllowsUnit(type) && ZBuildLists.InList(factory.Type, factory.BuildLevel, type))
                        AddRepeat(stats);
                }
            }
            else if ((ZWorld.FifoQueueDeviation && factory.RepeatProduction) ||
                (!ZWorld.FifoQueueDeviation && factory.Queue.Count != 0))
            {
                AddRepeat(last);
                AddRepeat(last);
            }

            void AddRepeat(ZUnitSettings stats)
            {
                ready += Math.Max(1, factory.BuildTimeModified(stats.build_time));
                AddReinforcement(factory, x, y, stats, ready, .55);
            }
        }

        void LearnObservedDepartures()
        {
            foreach (var contact in newEnemyContacts)
            {
                ZObject nearest = null;
                long best = 72L * 72;
                foreach (var factory in objectives)
                {
                    if (!factory.IsProducer || factory.Owner != contact.Owner ||
                        (factory.Type == "robot_factory" && !ZBuildLists.IsRobot(contact.Type)) ||
                        (factory.Type == "vehicle_factory" && ZBuildLists.IsRobot(contact.Type)) ||
                        !factory.GetCreationMovePoint(out int x, out int y)) continue;
                    long dx = (long)x - contact.X, dy = (long)y - contact.Y;
                    long distance = dx * dx + dy * dy;
                    if (distance >= best) continue;
                    best = distance;
                    nearest = factory;
                }
                if (nearest != null)
                    observedDepartures[nearest.Id] = (contact.Owner, contact.Type, contact.Time);
            }
            newEnemyContacts.Clear();
        }

        void EstimateObservedProduction(ZObject factory)
        {
            if (!factory.GetCreationMovePoint(out int x, out int y)) return;
            string expected = factory.Type == "robot_factory" ? "tough" : "light";
            bool seen = observedDepartures.TryGetValue(factory.Id, out var departure) && departure.Owner == factory.Owner;
            var stats = world.S.Unit(seen ? departure.Type : expected);
            if (stats == null) return;
            double cycle = Math.Max(1, stats.build_time);
            if (!seen || world.Time - departure.Time > cycle * 2)
            {
                stats = world.S.Unit(expected);
                if (stats == null) return;
                cycle = Math.Max(1, stats.build_time);
                AddReinforcement(factory, x, y, stats, cycle * .65, .35);
                AddReinforcement(factory, x, y, stats, cycle * 1.65, .25);
                return;
            }
            double age = world.Time - departure.Time;
            double next = age < cycle ? cycle - age : cycle * .5;
            AddReinforcement(factory, x, y, stats, next, age < cycle ? .70 : .40);
            AddReinforcement(factory, x, y, stats, next + cycle, .35);
        }

        void AddReinforcement(ZObject factory, int x, int y, ZUnitSettings stats, double time, double confidence)
        {
            if (time <= ForecastHorizon && stats.move_speed > 0 && stats.Damage > 0 && stats.attack_radius > 0)
                reinforcements.Add(new EnemyReinforcement(factory, x, y, stats, time, Value(stats) * confidence));
        }

        internal FrontForecast ReinforcementsAt(ZObject flag)
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiProduction);
            BeginForecastCycle();
            if (frontForecasts.TryGetValue(flag.Id, out var known)) return known;
            double near = 0, soon = 0, later = 0, first = double.PositiveInfinity;
            double priority = 0, leadAt = double.PositiveInfinity;
            ZUnitSettings leadThreat = null;
            foreach (var entry in reinforcements)
            {
                if (!ForecastContact(entry, flag, out double eta, out double power)) continue;
                int reach = entry.Stats.attack_radius;
                if (eta <= 30) near += power;
                if (eta <= 60) soon += power;
                later += power;
                first = Math.Min(first, eta);
                double score = power * (1 + reach / 300d) / (1 + eta / 24);
                if (eta <= 60 && score > priority)
                {
                    leadThreat = entry.Stats;
                    leadAt = eta;
                    priority = score;
                }
            }
            var result = new FrontForecast(near, soon, later, first, leadThreat, leadAt);
            frontForecasts.Add(flag.Id, result);
            return result;
        }

        bool ForecastContact(EnemyReinforcement entry, ZObject front, out double arrival, out double power)
        {
            BeginForecastCycle();
            var key = (entry.Factory, entry.Owner, entry.X, entry.Y, entry.Stats, front.CenterX, front.CenterY);
            if (!forecastTravel.TryGetValue(key, out double travel))
            {
                temporaryForecastGrid |= world.FogRockTiles(team) != null || world.Path.HasRepairedBridgePreview;
                var unit = ProducedRouteUnit(entry.Owner, entry.Stats, entry.X, entry.Y);
                var route = TimedRouteFrom(unit, entry.X, entry.Y, front.CenterX, front.CenterY, boarding: true);
                travel = RouteTimeWithin(unit, route, front.CenterX, front.CenterY, entry.Stats.attack_radius);
                forecastTravel.Add(key, travel);
            }
            arrival = Math.Max(0, TimeUntilReady(entry) + travel);
            power = entry.Power / (1 + travel / 40);
            return arrival <= ForecastHorizon;
        }
    }
}

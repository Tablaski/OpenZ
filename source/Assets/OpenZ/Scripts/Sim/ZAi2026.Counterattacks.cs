using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const int CounterattackRangeMargin = 4;
        readonly struct Counterfire
        {
            internal readonly ZObject Unit;
            internal readonly int X, Y;
            internal readonly bool Intercept;
            internal readonly double Hit, Exposure, Burst, Rate, Health;

            internal Counterfire(ZObject unit, int x, int y, double hit, double exposure, double burst, double rate, double health, bool intercept = false)
            {
                Intercept = intercept;
                Unit = unit;
                X = x;
                Y = y;
                Hit = hit;
                Exposure = exposure;
                Burst = burst;
                Rate = rate;
                Health = health;
            }
        }

        readonly List<(ZObject Target, ZObject[] Members, double FinishBy)> localCounterattacks = new(2);
        readonly List<Counterfire> counterfire = new(6);
        readonly List<ZObject> counterattackOrders = new(3);
        double nextCounterattackSearch;

        readonly Dictionary<ZObject, int> rushLosses = new();

        void ObserveRushLosses(int firstEvent)
        {
            if (!InitialRush || !world.UseAi2026TacticalGroups) return;
            for (int i = firstEvent; i < world.Events.Count; i++)
            {
                var e = world.Events[i];
                if (e.type != ZEventType.Death || world.GetAny(e.objId) is not ZObject lost ||
                    lost.Owner != team || !IsTankThreat(lost) || world.Get(e.otherId) is not ZObject foe ||
                    !IsTankThreat(foe) || world.AreAllied(team, foe.Owner) ||
                    !sight.CanSee(foe.CenterX, foe.CenterY, foe.IsMobile)) continue;
                rushLosses[foe] = world.GetZoneIndex(lost.CenterX, lost.CenterY);
            }
        }

        void ReviewRushRelief()
        {
            if (rushLosses.Count == 0 || EmergencyAtHome || !world.UseAi2026TacticalGroups) return;
            foreach (var (foe, sector) in rushLosses)
            {
                if (!Alive(foe) || !enemies.Contains(foe) || !foe.CanAttack() ||
                    !AreAdjacentTerritories(sector, world.GetZoneIndex(foe.CenterX, foe.CenterY)))
                {
                    rushLosses.Remove(foe);
                    return;
                }
                ZObject reserve = null;
                double earliest = double.PositiveInfinity;
                foreach (var tank in units)
                {
                    if (!IsTankThreat(tank) || !CanPlanUnit(tank) || IsFortGuard(tank) ||
                        HasMissionOtherThanCombat(tank) || WithdrawalInProgress(tank) ||
                        !tank.CanAttackObject(foe) || !SafeShot(tank, foe)) continue;
                    double exchange = Engagement(tank, foe);
                    if (exchange < 1 || !CanCommitAttack(tank, foe, exchange)) continue;
                    double fire = TimeToFire(tank, foe, earliest);
                    if (fire >= earliest) continue;
                    if (tank.Waypoints.Count > 0 && tank.Waypoints[0].mode == WpMode.Move &&
                        world.Get(tank.Waypoints[0].refId) is { Type: "flag" } flag &&
                        SalvageTravel(tank, flag.CenterX, flag.CenterY) <= fire) continue;
                    earliest = fire;
                    reserve = tank;
                }
                bool supported = reserve != null && (SalvageOrder(reserve, foe, WpMode.Attack) ||
                    CanAttackObjective(reserve, foe, foe.CenterX, foe.CenterY, true) &&
                    orders.Send(reserve, new ZWaypoint { mode = WpMode.Attack, refId = foe.Id,
                        x = foe.CenterX, y = foe.CenterY, attackTo = true }, urgent: true,
                        reason: "Counter the survivor of a rush duel", rushRelief: true));
                if (supported) orders.Reserve(reserve.Id);
                double horizon = supported ? earliest : CounterattackHorizon;
                foreach (var squad in units)
                    if (squad.IsRobot && !squad.IsMinion && CanPlanUnit(squad) && !IsFortGuard(squad) &&
                        !HasMissionOtherThanCombat(squad) && !WithdrawalInProgress(squad) && foe.CanAttackObject(squad) &&
                        TimeToThreatenPosition(foe, squad, squad.CenterX, squad.CenterY, horizon) < horizon &&
                        Engagement(squad, foe) < 1 &&
                        TryRetreat(squad, foe, allowCover: true, requireEscape: true, anticipate: true))
                        orders.Reserve(squad.Id);
            }
        }

        double CounterattackHorizon => level switch
        {
            ZBotDifficulty.Noob => 5, ZBotDifficulty.Alright => 5.5, ZBotDifficulty.Skilled => 6, _ => 6.5
        };

        // With full information, keep a winning pair together against the last mobile enemy.
        // This can only displace a precautionary guard, never a real interception.
        bool CanEndWithLocalCounterattack()
        {
            if (sight.HasLimitedInformation || observedOpposition != 1 || fortApproaches.Count != 0) return false;
            var target = enemies.Find(ZWorld.CountsForElimination);
            if (target == null || !target.IsMobile || target.Stunned || !target.CanAttack()) return false;
            if (CounterattackInProgress(target)) return true;
            counterfire.Clear();
            foreach (var unit in units)
                if (LocalCounterfire(unit, target, out var fire)) counterfire.Add(fire);
            return TryCommitLocalCounterattack(target, out _, preview: true);
        }

        void ReviewImmediateReturnFire()
        {
            if (EmergencyAtHome || !AfterOpening) return;
            foreach (var foe in enemies)
            {
                if (!foe.IsUnit || foe.Stunned || !foe.CanAttack()) continue;
                var leader = foe.Leader ?? foe;
                var unit = foe.AttackObject ?? leader.AttackObject;
                if (unit == null && leader.PathMode == WpMode.Attack && !sight.HasLimitedInformation)
                    unit = world.Get(leader.Waypoints[0].refId);
                if (unit == null || unit.Owner != team || !unit.IsRobot || unit.IsMinion || unit.Minions.Count > 0 ||
                    unit.FiresOnMove || !unit.DamageIsMissile || unit.Damage < foe.Health || unit.AiWeaponWait > 0 ||
                    !CanPlanUnit(unit) || WithdrawalInProgress(unit) || !unit.WithinAttackRadius(foe) ||
                    !foe.WithinAttackRadius(unit) || !unit.CanAttackObject(foe) || !SafeShot(unit, foe) ||
                    TimeToFire(unit, foe, tuning.Tactics) > 0) continue;
                if (unit.Waypoints.Count != 0 && !SalvageOrder(unit, foe, WpMode.Attack))
                {
                    if (unit.PathMode != WpMode.Move || world.Get(unit.Waypoints[0].refId) is not { Type: "flag" } flag ||
                        SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true) <= TimeBeforeNeutralized(unit, foe)) continue;
                }
                if (SalvageOrder(unit, foe, WpMode.Attack)) orders.Reserve(unit.Id);
                else Issue(unit, foe, WpMode.Attack, urgent: true, reason: "Return lethal fire before moving");
            }
        }

        readonly Dictionary<ZObject, (int X, int Y, long Distance)> squadFireOrigins = new();

        bool StationaryArmorFinish(ZObject unit, ZObject target) =>
            ProactiveCombat && AfterOpening && !sight.HasLimitedInformation && unit.IsRobot && unit.DamageIsMissile &&
            unit.Minions.Count > 0 && unit.Damage >= target.Health && IsTankThreat(target) &&
            (!target.IsMoving && target.Waypoints.Count == 0 ||
                SalvageOrder(unit, target, WpMode.Attack) && target.PathMode is WpMode.Attack or WpMode.Agro &&
                world.Get(target.Waypoints[0].refId) is ZObject victim && victim.Owner == team &&
                squadFireOrigins.TryGetValue(unit, out var origin) &&
                ZAiGeometry.DistanceSquared(target, origin.X, origin.Y) <= origin.Distance);

        void ReviewClosingArmorInterceptions()
        {
            if (!ProactiveCombat || !AfterOpening || EmergencyAtHome || sight.HasLimitedInformation ||
                world.Time < nextCounterattackSearch || units.Count < 2) return;
            foreach (var target in enemies)
            {
                if (!IsTankThreat(target) || target.Stunned || CounterattackInProgress(target)) continue;
                bool stationary = !target.IsMoving && target.Waypoints.Count == 0;
                if (!stationary && (target.PathMode != WpMode.Attack ||
                    world.Get(target.Waypoints[0].refId) is not { IsUnit: true } victim || victim.Owner != team ||
                    target.WithinAttackRadius(victim))) continue;
                counterfire.Clear();
                foreach (var unit in units)
                    if (unit.IsRobot && unit.DamageIsMissile && unit.Damage >= target.Health &&
                        (!stationary || StationaryArmorFinish(unit, target)) &&
                        LocalCounterfire(unit, target, out var fire) && (stationary || fire.Intercept))
                        counterfire.Add(fire);
                if (stationary)
                {
                    if (counterfire.Count == 0) continue;
                    Counterfire best = default;
                    foreach (var fire in counterfire)
                        if ((best.Unit == null || fire.Hit < best.Hit) && CanFinishWithSquad(fire, target))
                            best = fire;
                    if (best.Unit == null) continue;
                    var order = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = target.CenterX,
                        y = target.CenterY, attackTo = true };
                    if (!orders.Send(best.Unit, order, urgent: true, reason: "Finish stationary armor with squad fire")) continue;
                    squadFireOrigins[best.Unit] = (best.Unit.CenterX, best.Unit.CenterY,
                        ZAiGeometry.DistanceSquared(target, best.Unit.CenterX, best.Unit.CenterY));
                    localCounterattacks.Add((target, new[] { best.Unit }, world.Time + GroupAttackHorizon));
                }
                else if (TryCommitLocalCounterattack(target, out var members))
                    localCounterattacks.Add((target, members, world.Time + CounterattackHorizon + 2.5));
            }
        }

        bool CanFinishWithSquad(Counterfire fire, ZObject target)
        {
            if (fire.Health <= fire.Unit.Health || fire.Burst < target.Health * SupportDamageMargin ||
                CanReachRepairBefore(target, fire.Hit)) return false;
            foreach (var enemy in enemies)
                if (enemy != target && enemy.IsUnit && !enemy.Stunned && enemy.CanAttackObject(fire.Unit) &&
                    TimeToThreatenPosition(enemy, fire.Unit, fire.X, fire.Y, fire.Hit) <= fire.Hit) return false;
            return true;
        }

        void ReviewIsolatedArmor()
        {
            if (!ProactiveCombat || EmergencyAtHome || world.Time < nextCounterattackSearch) return;
            ZObject target = null;
            foreach (var foe in enemies)
            {
                if (!IsTankThreat(foe) || !Alive(foe) || !foe.CanAttack()) continue;
                if (target != null) return;
                target = foe;
            }
            if (target == null || CounterattackInProgress(target)) return;
            counterfire.Clear();
            foreach (var tank in units)
                if (IsTankThreat(tank) && !WithdrawalInProgress(tank) &&
                    LocalCounterfire(tank, target, out var fire)) counterfire.Add(fire);
            if (TryCommitLocalCounterattack(target, out var members, isolateArmor: true))
                localCounterattacks.Add((target, members, world.Time + CounterattackHorizon + 2.5));
        }

        // Recheck the squad before transit and retreat planning can split it.
        void ReviewSquadFinishes()
        {
            for (int i = localCounterattacks.Count - 1; i >= 0; i--)
            {
                var (target, members, finishBy) = localCounterattacks[i];
                if (members.Length != 1) continue;
                var unit = members[0];
                if (!EmergencyAtHome && world.Time < finishBy && Alive(target) && enemies.Contains(target) &&
                    StationaryArmorFinish(unit, target) && SalvageOrder(unit, target, WpMode.Attack) &&
                    LocalCounterfire(unit, target, out var fire, finishBy - world.Time) && CanFinishWithSquad(fire, target))
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                squadFireOrigins.Remove(unit);
                ReleaseLocalAttack(unit, target);
                localCounterattacks.RemoveAt(i);
            }
        }

        void ReviewLocalCounterattacks()
        {
            for (int i = localCounterattacks.Count - 1; i >= 0; i--)
            {
                var (target, members, finishBy) = localCounterattacks[i];
                if (members.Length == 1) continue;
                if (!EmergencyAtHome && Alive(target) && enemies.Contains(target))
                {
                    counterfire.Clear();
                    foreach (var unit in members)
                        if (LocalCounterfire(unit, target, out var fire)) counterfire.Add(fire);
                    if (TryCommitLocalCounterattack(target, out var refreshed, members))
                    {
                        localCounterattacks[i] = (target, refreshed, finishBy);
                        foreach (var unit in members)
                            if (!orders.IsReserved(unit.Id)) ReleaseLocalAttack(unit, target);
                        continue;
                    }
                    if (world.Time < finishBy && KeepCommittedCounterfire(target, members, finishBy - world.Time))
                        continue;
                }
                foreach (var unit in members) ReleaseLocalAttack(unit, target);
                localCounterattacks.RemoveAt(i);
            }
            if (EmergencyAtHome || level != ZBotDifficulty.Zod && localCounterattacks.Count >= tuning.FrontCapacity || units.Count < 2 || world.Time < nextCounterattackSearch) return;
            nextCounterattackSearch = world.Time + Math.Max(.5, tuning.Tactics);

            foreach (var target in enemies)
            {
                if (!target.IsUnit || target.IsMinion || !target.IsMobile || target.Stunned || !target.CanAttack() ||
                    CounterattackInProgress(target)) continue;
                counterfire.Clear();
                foreach (var unit in units)
                    if (LocalCounterfire(unit, target, out var fire)) counterfire.Add(fire);
                if (!TryCommitLocalCounterattack(target, out var members)) continue;
                localCounterattacks.Add((target, members, world.Time + CounterattackHorizon + 2.5));
                if (level != ZBotDifficulty.Zod) return;
            }
        }

        bool KeepCommittedCounterfire(ZObject target, ZObject[] members, double remaining)
        {
            double damage = 0;
            int supportedApproaches = 0;
            counterattackOrders.Clear();
            foreach (var unit in members)
            {
                // This pass only validates the existing attack. An earlier reservation
                // of that very order does not make the shooter unavailable to its pair.
                if (!Alive(unit) || unit.Owner != team || IsFortGuard(unit) || unit.Stunned ||
                    unit.BehaviorDodging || !unit.CanOverwriteWP() || unit.PathHeld ||
                    !SalvageOrder(unit, target, WpMode.Attack) || !unit.CanAttackObject(target) ||
                    !SafeShot(unit, target)) continue;
                double launch = TimeToFire(unit, target, remaining, allowFinishingApproach: true,
                    rangeMargin: CounterattackRangeMargin);
                var (x, y) = FiringApproach(unit, target, CounterattackRangeMargin);
                if (launch >= remaining) continue;
                counterattackOrders.Add(unit);
                bool newCrossfire = false;
                foreach (var enemy in enemies)
                {
                    if (enemy == target || !enemy.IsUnit || enemy.Stunned ||
                        !CanInterveneInDuel(enemy, unit, x, y, Math.Min(launch + .5, 2), 0)) continue;
                    newCrossfire = true;
                    break;
                }
                if (!newCrossfire) supportedApproaches++;
                if (RouteDamage(unit, x, y, launch) >= unit.Health) continue;
                double impact = launch + (unit.DamageIsMissile ?
                    Math.Min(unit.RangeTo(target), ZAiGeometry.Distance(unit, target)) / Math.Max(1, unit.MissileSpeed) : 0);
                if (impact >= remaining) continue;
                damage += ExpectedCombatFirepower(unit, target) *
                    Math.Min(remaining - impact + unit.AttackSpeed, TimeBeforeNeutralized(unit, target) + unit.AttackSpeed);
                foreach (var follower in unit.Minions)
                    if (Alive(follower) && !follower.Stunned && follower.CanAttackObject(target) &&
                        follower.WithinAttackRadius(target) && SafeShot(follower, target))
                        damage += ExpectedCombatFirepower(follower, target) * Math.Max(follower.AttackSpeed, remaining - impact);
            }
            // The committed pair already passed a joint risk check. Keep its approach
            // through contact while it is still reachable and no other enemy can intervene.
            if (supportedApproaches < 2 && damage < target.Health) return false;
            foreach (var unit in counterattackOrders) orders.Reserve(unit.Id);
            return true;
        }

        bool CounterattackInProgress(ZObject target)
        {
            foreach (var plan in localCounterattacks)
                if (plan.Target == target) return true;
            return false;
        }

        // Spacing runs before counterattack validation. Let the joint plan decide
        // whether its shooters still have a viable approach during this pass.
        bool CommittedToCounterfire(ZObject unit)
        {
            foreach (var plan in localCounterattacks)
            {
                if (world.Time >= plan.FinishBy || !Alive(plan.Target) || !enemies.Contains(plan.Target) ||
                    !SalvageOrder(unit, plan.Target, WpMode.Attack) || Array.IndexOf(plan.Members, unit) < 0) continue;
                if (plan.Members.Length == 1 && StationaryArmorFinish(unit, plan.Target)) return true;
                foreach (var other in plan.Members)
                    if (other != unit && Alive(other) && !other.Stunned &&
                        SalvageOrder(other, plan.Target, WpMode.Attack)) return true;
            }
            return false;
        }

        bool LocalCounterfire(ZObject unit, ZObject target, out Counterfire fire, double squadRemaining = 0)
        {
            fire = default;
            bool continuingSquad = squadRemaining > 0 && SalvageOrder(unit, target, WpMode.Attack);
            double horizon = continuingSquad ? squadRemaining : StationaryArmorFinish(unit, target) ? GroupAttackHorizon : CounterattackHorizon;
            double range = target.RangeTo(unit);
            double radius = Math.Max(range, unit.RangeTo(target)) + 16 + unit.AiTravelSpeed * horizon * ZConst.ROAD_SPEED;
            long distanceSquared = ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY);
            if (distanceSquared > radius * radius) return false;
            if (!Alive(unit) || unit.Owner != team || unit.Stunned || unit.BehaviorDodging || IsFortGuard(unit) ||
                unit == sortieCrew || unit == diversionUnit || unit == bridgeShooter || siegeCrew.Contains(unit) ||
                orders.IsReserved(unit.Id) && !continuingSquad ||
                !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) ||
                ClosingOnProductionFlag(unit) || HoldingSalvageOrder(unit) ||
                unit.AttackObject != null && unit.AttackObject != target ||
                !unit.CanAttackObject(target) || !target.CanAttackObject(unit)) return false;
            if (!target.WithinAttackRadius(unit) && (IsFrontCover(unit) || HoldingFront(unit) ||
                unit.PathMode == WpMode.Move && world.Get(unit.Waypoints[0].refId) is { Type: "flag" } flag &&
                ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) <= 34L * 34)) return false;
            double distance = Math.Sqrt(distanceSquared);
            if (!continuingSquad && distance > range + 20 && contacts.TryGetValue(target.Id, out var motion) &&
                (target.CenterX - unit.CenterX) * motion.Vx + (target.CenterY - unit.CenterY) * motion.Vy >=
                    distance * unit.AiTravelSpeed * .75) return false;

            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) :
                FiringApproach(unit, target, CounterattackRangeMargin);
            bool intercept = false;
            if (!TryShot(unit, horizon, out double launch, out double shot, out double rate) ||
                ExposedCrateOnLeg(unit, x, y, shot + .5) != null ||
                // Once fired, a projectile keeps travelling even if the shooter falls.
                RouteDamage(unit, x, y, launch) >= unit.Health) return false;

            double burst = rate * unit.AttackSpeed, health = unit.Health;
            foreach (var member in unit.Minions)
            {
                if (!Alive(member) || member.Stunned || member.BehaviorDodging ||
                    ZAiGeometry.DistanceSquared(member, unit.CenterX, unit.CenterY) > 60L * 60 ||
                    !TryShot(member, continuingSquad ? horizon : Math.Min(horizon, shot + 1), out double memberLaunch, out _, out double memberRate) ||
                        RouteDamage(member, x, y, memberLaunch) >= member.Health) continue;
                rate += memberRate;
                burst += memberRate * member.AttackSpeed;
                health += member.Health;
            }
            double exposure = SalvageTravel(unit, x, y);
            fire = new Counterfire(unit, x, y, shot, exposure, burst, rate, health, intercept);
            return true;

            bool TryShot(ZObject shooter, double before, out double launch, out double hit, out double firepower)
            {
                launch = hit = double.PositiveInfinity;
                firepower = 0;
                if (!shooter.CanAttackObject(target) || !SafeShot(shooter, target)) return false;
                launch = TimeToFire(shooter, target, before, allowFinishingApproach: true, rangeMargin: CounterattackRangeMargin);
                if (!double.IsFinite(launch) && shooter != unit && StationaryArmorFinish(unit, target) &&
                    shooter.DamageIsMissile && shooter.Damage >= target.Health)
                    launch = AlternativeFiringTime(shooter, target, before, out _, out _);
                if (!double.IsFinite(launch) && shooter == unit && level == ZBotDifficulty.Zod &&
                    IsRobotAgainstTank(shooter, target) && shooter.DamageIsMissile && target.Health <= shooter.Damage &&
                    !shooter.WithinAttackRadius(target))
                {
                    launch = AlternativeFiringTime(shooter, target, before, out x, out y);
                    if (!double.IsFinite(launch) && !sight.HasLimitedInformation &&
                        target.PathMode == WpMode.Attack && world.Get(target.Waypoints[0].refId) is ZObject victim &&
                        victim.Owner == team && victim.IsUnit && !target.WithinAttackRadius(victim) &&
                        world.NearestInRangeSpot(target, victim, target.RangeTo(victim) - CounterattackRangeMargin,
                            out int tx, out int ty, out _) && ObjectiveRoute(target, tx, ty) is { } approach)
                    {
                        int segment = 0;
                        for (double t = tuning.Tactics; t < before; t += tuning.Tactics)
                        {
                            var (px, py) = SampleObjectiveRoute(approach, t, ref segment);
                            var (sx, sy) = FiringApproach(unit, px, py, unit.RangeTo(target) - CounterattackRangeMargin);
                            if (world.EngageBarrierBetween(sx, sy, px, py) ||
                                unit.LosActive && !world.Sight.Clear(sx, sy, world.Sight.ExemptOf(unit), px, py, 0) ||
                                SalvageTravel(unit, sx, sy, before: t) >= t || unit.AiWeaponWait > t) continue;
                            intercept = true;
                            (x, y, launch) = (sx, sy, t);
                            break;
                        }
                    }
                }
                if (!shooter.WithinAttackRadius(target))
                    launch += Math.Min(.8, RetreatTurnTime(shooter, target.CenterX, target.CenterY));
                hit = launch + (shooter.DamageIsMissile ?
                    Math.Min(shooter.RangeTo(target), ZAiGeometry.Distance(shooter, target)) / Math.Max(1, shooter.MissileSpeed) : 0);
                firepower = ExpectedCombatFirepower(shooter, target);
                return hit < before && firepower > 0;
            }
        }

        bool TryCommitLocalCounterattack(ZObject target, out ZObject[] members, ZObject[] previous = null,
            bool preview = false, bool isolateArmor = false)
        {
            members = null;
            if (counterfire.Count < 2) return false;
            if (!isolateArmor && previous == null && !counterfire.Exists(fire => UnsupportedRobotChase(fire.Unit, target) ||
                Engagement(fire.Unit, target, assessDuel: false) < tuning.EngageRatio)) return false;
            counterfire.Sort((a, b) =>
            {
                int order = (b.Burst / (1 + b.Hit)).CompareTo(a.Burst / (1 + a.Hit));
                return order != 0 ? order : a.Unit.Id.CompareTo(b.Unit.Id);
            });
            int limit = level == ZBotDifficulty.Zod ? counterfire.Count : Math.Min(6, counterfire.Count);
            for (int i = 0; i < limit; i++)
                for (int j = i + 1; j < limit; j++)
                {
                    var first = counterfire[i];
                    var second = counterfire[j];
                    if (CounterfireCanWin(target, first, second) && Commit(first, second, default, out members)) return true;
                }
            if (isolateArmor || level < ZBotDifficulty.Skilled) return false;
            for (int i = 0; i < limit; i++)
                for (int j = i + 1; j < limit; j++)
                    for (int k = j + 1; k < limit; k++)
                    {
                        var first = counterfire[i];
                        var second = counterfire[j];
                        var third = counterfire[k];
                        if (CounterfireCanWin(target, first, second, third) && Commit(first, second, third, out members)) return true;
                    }
            return false;

            bool Commit(Counterfire first, Counterfire second, Counterfire third, out ZObject[] committed)
            {
                committed = null;
                var order = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = target.CenterX, y = target.CenterY, attackTo = true };
                bool pair = third.Unit == null;
                var chosen = previous != null && previous.Length == (pair ? 2 : 3) &&
                    Array.IndexOf(previous, first.Unit) >= 0 && Array.IndexOf(previous, second.Unit) >= 0 &&
                    (pair || Array.IndexOf(previous, third.Unit) >= 0) ? previous :
                    pair ? new[] { first.Unit, second.Unit } : new[] { first.Unit, second.Unit, third.Unit };
                counterattackOrders.Clear();
                string reason = isolateArmor ? "Concentrate armor against the isolated tank" :
                    "Counterattack with nearby allies in a shared firing window";
                bool coordinated = level == ZBotDifficulty.Zod && WinningEndgame && !sight.HasLimitedInformation &&
                    IsTankThreat(target) && target == LastMobileOpponent() &&
                    Array.TrueForAll(chosen, u => !formationOf.TryGetValue(u, out var group) ||
                        (group.CombatTarget == null || group.CombatTarget == target) &&
                        (group.Threat == null || group.Threat == target));
                foreach (var unit in chosen)
                {
                    var waypoint = order;
                    if (!world.ValidateAiWaypoint(unit, ref waypoint)) return false;
                    // A veto on a later lane must not cancel an earlier shooter's active mission.
                    if (!preview && !SalvageOrder(unit, target, WpMode.Attack) &&
                        !(coordinated ? orders.SendFormationOrder(unit, order, reason, validateOnly: true, objective: target)
                            : orders.CanSendWaypoint(unit, order, reason, urgent: true))) return false;
                }
                if (preview) return true;
                foreach (var unit in chosen)
                {
                    if (SalvageOrder(unit, target, WpMode.Attack)) continue;
                    if (coordinated ? orders.SendFormationOrder(unit, order, reason, objective: target)
                        : orders.Send(unit, order, urgent: true, reason: reason))
                        counterattackOrders.Add(unit);
                    else
                    {
                        foreach (var issued in counterattackOrders)
                        {
                            orders.Stop(issued, target);
                            orders.ReleaseReservation(issued.Id);
                        }
                        return false;
                    }
                }
                foreach (var unit in chosen)
                {
                    orders.Reserve(unit.Id);
                    withdrawals.Remove(unit.Id);
                    approachRepositions.Remove(unit);
                    coveredRegroups.Remove(unit);
                    advanceRallies.Remove(unit);
                }
                committed = chosen;
                return true;
            }
        }

        bool CounterfireCanWin(ZObject target, Counterfire first, Counterfire second, Counterfire third = default)
        {
            bool pair = third.Unit == null;
            double earliest = Math.Min(first.Hit, second.Hit), latest = Math.Max(first.Hit, second.Hit);
            double exposure = Math.Min(first.Exposure, second.Exposure);
            double outgoing = first.Rate + second.Rate + third.Rate;
            double volley = first.Burst + second.Burst + third.Burst;
            double health = first.Health + second.Health + third.Health;
            double incoming = Math.Max(ExpectedCombatFirepower(target, first.Unit), ExpectedCombatFirepower(target, second.Unit));
            if (!pair)
            {
                earliest = Math.Min(earliest, third.Hit);
                latest = Math.Max(latest, third.Hit);
                exposure = Math.Min(exposure, third.Exposure);
                incoming = Math.Max(incoming, ExpectedCombatFirepower(target, third.Unit));
            }
            if (latest - earliest > (level <= ZBotDifficulty.Alright ? 2 : 3)) return false;

            double finish = latest + Math.Max(0, target.Health * SupportDamageMargin - volley) / outgoing;
            bool stationary = pair && StationaryArmorFinish(first.Unit, target) && StationaryArmorFinish(second.Unit, target);
            if (finish > (stationary ? GroupAttackHorizon : CounterattackHorizon + 2.5) ||
                stationary && CanReachRepairBefore(target, finish)) return false;
            double shellDiameter = target.DamageRadius * 2;
            double separation = Math.Sqrt((double)(first.X - second.X) * (first.X - second.X) +
                (double)(first.Y - second.Y) * (first.Y - second.Y));
            if (pair && first.Intercept && second.Intercept && target.DamageIsMissile && target.MissileSpeed > 0)
            {
                exposure += Math.Min(target.RangeTo(first.Unit), target.RangeTo(second.Unit)) / (double)target.MissileSpeed;
                if (target.DamageRadius > 0) incoming *= 1 + Math.Max(0, 1 - separation / target.DamageRadius);
            }
            else if (separation < shellDiameter) incoming *= 1.5;
            double losses = incoming * Math.Max(0, finish - Math.Max(exposure, target.AiWeaponWait) + .4);
            foreach (var enemy in enemies)
            {
                if (enemy == target || !enemy.IsUnit || enemy.Stunned || !enemy.CanAttack() || enemy.AiWeaponWait >= finish) continue;
                double support = SupportingFire(enemy, first);
                support = Math.Max(support, SupportingFire(enemy, second));
                if (!pair) support = Math.Max(support, SupportingFire(enemy, third));
                losses += support * Math.Max(0, finish - enemy.AiWeaponWait);
            }
            if (level == ZBotDifficulty.Zod && !EmergencyAtHome && losses >= Math.Min(first.Health, second.Health) &&
                CanReachRepairBefore(target, finish)) return false;
            double reference = pair ? CalibrateForecast(first.Unit, target, 1, expectedPartner: second.Unit) : 1;
            return losses <= health * (level <= ZBotDifficulty.Alright ? .63 : .72) * reference;

            double SupportingFire(ZObject enemy, Counterfire post) =>
                CanInterveneInDuel(enemy, post.Unit, post.X, post.Y, Math.Min(2, finish), 0)
                    ? ExpectedCombatFirepower(enemy, post.Unit) : 0;
        }

        void ReleaseLocalAttack(ZObject unit, ZObject target)
        {
            if (Alive(target) && enemies.Contains(target) && unit.CanAttackObject(target) &&
                unit.WithinAttackRadius(target) && SafeShot(unit, target) && UnderActiveFire(unit)) return;
            if (Alive(unit) && unit.Owner == team && !IsFortGuard(unit) && !orders.IsReserved(unit.Id) && unit.CanOverwriteWP() &&
                !unit.BehaviorDodging && SalvageOrder(unit, target, WpMode.Attack) &&
                (!Alive(target) || !enemies.Contains(target) || UnsupportedRobotChase(unit, target) || ShouldWithdraw(unit, target)))
                orders.Stop(unit, target);
        }
    }
}

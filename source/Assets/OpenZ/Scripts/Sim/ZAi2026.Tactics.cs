using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double TurnSafetyMargin = .5;
        readonly Dictionary<int, (int Enemy, int X, int Y, int RetreatX, int RetreatY, double Since, double Delay,
            double Gap, double ReviewedAt)> withdrawals = new();
        readonly Dictionary<ZObject, (ZObject Threat, ZWaypoint Order)> activeWithdrawalMoves = new();
        readonly List<ZObject> finishedWithdrawalMoves = new();
        int firstCombatEvent;

        bool TryGetActiveWithdrawal(ZObject unit, out ZObject threat)
        {
            threat = null;
            if (unit.Waypoints.Count == 0 || !activeWithdrawalMoves.TryGetValue(unit, out var retreat) ||
                !Alive(retreat.Threat) || !enemies.Contains(retreat.Threat) || !MaintainsDefense(unit, retreat.Order))
                return false;
            threat = retreat.Threat;
            return true;
        }

        readonly Dictionary<int, (int Threat, double Until)> recentApproachRetreats = new();

        // Match ProcessMoveWP's flag trigger without invoking CaptureRun or consuming RNG.
        List<(int X, int Y, double Time)> RallyTravelTimes(ZObject unit, int x, int y, List<(int X, int Y, double Time)> route)
        {
            if (!ZWorld.CaptureRunDeviation || !unit.IsRobot || unit.IsEvilZod || unit.ShowDamaged ||
                unit.Stamina <= 0 || !unit.IsRunning && unit.Stamina < .3) return route;
            foreach (var flag in world.Flags)
            {
                if (SquaredDistance(flag.LocX, flag.LocY, x, y) > 32L * 32 ||
                    flag.Owner != unit.Owner && !world.CanCaptureFlag(unit.Owner, flag)) continue;
                double terrain = TravelTerrain(unit, unit.CenterX, unit.CenterY);
                if (terrain <= 0) return route;
                double speed = Math.Max(1, unit.UncoordinatedAiTravelSpeed / terrain);
                double run = world.S.run_unit_speed;
                var timed = new List<(int X, int Y, double Time)>(route.Count) { route[0] };
                double elapsed = 0;
                for (int i = 1; i < route.Count; i++)
                {
                    var from = route[i - 1];
                    var to = route[i];
                    double walk = RushLegTime(unit, from.X, from.Y, to.X, to.Y, speed, unit.AiFormationSpeedLimit);
                    double sprint = RushLegTime(unit, from.X, from.Y, to.X, to.Y, speed * run, unit.AiFormationSpeedLimit);
                    double available = Math.Max(0, unit.Stamina - elapsed);
                    elapsed += sprint <= available ? sprint : available + (1 - available / sprint) * walk;
                    timed.Add((to.X, to.Y, elapsed));
                }
                return timed;
            }
            return route;
        }

        // The last pursuer may have changed orders too recently for a confirmed approach.
        ZObject ReturningIntoArmor(ZObject unit, int x, int y, double eta)
        {
            if (!world.UseAi2026ObservedApproaches || EmergencyAtHome ||
                !recentApproachRetreats.TryGetValue(unit.Id, out var previous) || previous.Until <= world.Time ||
                world.Get(previous.Threat) is not ZObject tank || !enemies.Contains(tank) || !Alive(tank) ||
                tank.Stunned || !tank.CanAttackObject(unit) || HasFireSupport(unit, tank) ||
                !LosesImminentContact(unit, tank, eta)) return null;
            var route = ObjectiveExposureRoute(unit, x, y, false);
            if (route == null || route.Count < 2) return null;
            route = RallyTravelTimes(unit, x, y, route);
            double limit = Math.Min(eta, Math.Min(route[route.Count - 1].Time, ApproachHorizon));
            int segment = 1;
            double gap = ZAiGeometry.DistanceSquared(unit, tank.CenterX, tank.CenterY);
            for (double t = 0; t < limit;)
            {
                t = Math.Min(limit, t + .75);
                var (px, py) = SampleObjectiveRoute(route, t, ref segment);
                if (ZAiGeometry.DistanceSquared(tank, px, py) >= gap) continue;
                if (TimeToThreatenPosition(tank, unit, px, py, t, requireApproach: true) <= t) return tank;
            }
            return null;
        }

        void TrackWithdrawalMove(ZObject unit, ZObject threat)
        {
            var post = unit.Waypoints[0];
            activeWithdrawalMoves[unit] = (threat, post);
            if (level == ZBotDifficulty.Zod && (unit.IsRobot && IsTankThreat(threat) ||
                AfterOpening && world.UseAi2026ObservedApproaches && unit.Kind == ZKind.Vehicle &&
                (!unit.HoverCrewed || world.UseAi2026Hovercraft) && threat.CanAttackObject(unit)))
                recentApproachRetreats[unit.Id] = (threat.Id, world.Time + 8);
            if (withdrawals.TryGetValue(unit.Id, out var withdrawal) && withdrawal.Enemy == threat.Id)
            {
                withdrawal.RetreatX = post.x;
                withdrawal.RetreatY = post.y;
                withdrawals[unit.Id] = withdrawal;
            }
        }

        bool UnderActiveFire(ZObject unit, ZObject recedingShooter = null)
        {
            if (recedingShooter != null && !BreakingPursuit(unit, recedingShooter)) recedingShooter = null;
            double now = world.Time;
            if (HitRecently(unit)) return true;
            foreach (var member in unit.Minions)
                if (Alive(member) && HitRecently(member)) return true;
            for (int i = firstCombatEvent; i < world.Events.Count; i++)
            {
                var shot = world.Events[i];
                if (shot.type is ZEventType.Hitscan or ZEventType.DriverShot or ZEventType.MechHandGun &&
                    world.Get(shot.otherId) is ZObject target && (target.Leader ?? target) == unit &&
                    world.Get(shot.objId) is ZObject shooter && shooter != recedingShooter && !world.AreAllied(unit.Owner, shooter.Owner)) return true;
            }
            foreach (var shot in world.PendingMissiles)
                if (AimedAtSquad(shot)) return true;
            foreach (var shot in world.QueuedMissiles)
                if (AimedAtSquad(shot)) return true;
            return false;

            bool HitRecently(ZObject member) =>
                now - member.LastEnemyHit <= 2 && (member.LastEnemyDamageAt != member.LastEnemyHit ||
                    !ExemptShooter(member.LastEnemyDamageSource)) ||
                now - member.LastEnemyDamageAt <= 2 && !ExemptShooter(member.LastEnemyDamageSource) ||
                now - member.IncomingAt <= 2 && !ExemptShooter(member.IncomingShooterId);
            bool ExemptShooter(int id) => recedingShooter?.Id == id ||
                world.GetAny(id) is ZObject shooter && !Alive(shooter) &&
                sight.CanSee(shooter.CenterX, shooter.CenterY, shooter.IsMobile);
            bool AimedAtSquad(ZMissile shot) => !shot.debris && shot.team != Team.Neutral &&
                !world.AreAllied(unit.Owner, shot.team) && shot.attackerId != recedingShooter?.Id && shot.targetId >= 0 &&
                world.Get(shot.targetId) is ZObject target && (target.Leader ?? target) == unit;
        }

        void StopWithdrawalsUnderFire()
        {
            finishedWithdrawalMoves.Clear();
            foreach (var (unit, retreat) in activeWithdrawalMoves)
            {
                if (!Alive(unit) || unit.Owner != team || unit.Waypoints.Count == 0 ||
                    !MaintainsDefense(unit, retreat.Order))
                {
                    finishedWithdrawalMoves.Add(unit);
                    continue;
                }
                if (!UnderActiveFire(unit, retreat.Threat)) continue;
                if (!AbortWithdrawalUnderFire(unit, retreat.Threat)) continue;
                finishedWithdrawalMoves.Add(unit);
            }
            foreach (var unit in finishedWithdrawalMoves) activeWithdrawalMoves.Remove(unit);
        }

        bool AbortWithdrawalUnderFire(ZObject unit, ZObject threat)
        {
            withdrawals.Remove(unit.Id);
            approachRepositions.Remove(unit);
            coveredRegroups.Remove(unit);
            hitAndRunAssignments.Remove(unit.Id);
            isolationOrders.Remove(unit.Id);
            if (threat != null && enemies.Contains(threat) && unit.CanAttackObject(threat) &&
                unit.WithinAttackRadius(threat) && SafeShot(unit, threat) && StandAndFight(unit, threat, urgent: true)) return true;
            if (!orders.Stop(unit, null)) return false;
            orders.Reserve(unit.Id);
            return true;
        }

        // Leave an already secured flag before a closing tank can pin the Jeep.
        // A faster scout can reach a guarded front before its slower partner.
        // Fall back to the partner's secured flag while it crosses the gap.
        bool RegroupAtSecuredFlag(ZObject runner)
        {
            if (!runner.CanMove || runner.IsMinion || !CanPlanUnit(runner) || IsFortGuard(runner) ||
                HasCommittedFormation(runner) || ClosingOnProductionFlag(runner) ||
                runner.PathMode == WpMode.EnterFort || DecisiveDuelRole(runner) ||
                !enemies.Exists(gun => gun.Kind == ZKind.Cannon && gun.CanAttackObject(runner) &&
                    ZAiGeometry.Distance(gun, runner) < gun.RangeTo(runner) + 200) ||
                units.Exists(u => u != runner && IsTankThreat(u) && ZAiGeometry.Distance(u, runner) < 360))
                return false;
            foreach (var partner in units)
            {
                if (!partner.IsRobot || partner.Waypoints.Count == 0 ||
                    NaturalRushSpeed(partner) >= NaturalRushSpeed(runner) ||
                    world.Get(partner.Waypoints[0].refId) is not { Type: "flag" } next ||
                    world.AreAllied(team, next.Owner) || !GoingToFlag(partner, next) ||
                    ZAiGeometry.Distance(partner, next) <= ZAiGeometry.Distance(runner, next)) continue;
                foreach (var flag in world.Flags)
                {
                    if (flag.Owner != team || ZAiGeometry.Distance(partner, flag) > 160 ||
                        ZAiGeometry.Distance(runner, flag) is < 160 or > 360 ||
                        ZAiGeometry.Distance(flag, next) <= ZAiGeometry.Distance(runner, next)) continue;
                    int x = flag.CenterX, y = flag.CenterY;
                    double eta = SalvageTravel(runner, x, y);
                    if (double.IsFinite(eta) && RouteDamage(runner, x, y, eta) <= 0 &&
                        orders.SendWithdrawal(runner, ZWaypoint.Move(x, y), true, "Regroup before advancing on a guarded flag"))
                    {
                        // Do not leave the slower partner advancing alone into the same defense.
                        double partnerEta = SalvageTravel(partner, x, y);
                        if (CanPlanUnit(partner) && !IsFortGuard(partner) && !HasCommittedFormation(partner) &&
                            !ClosingOnProductionFlag(partner) && !DecisiveDuelRole(partner) &&
                            ZAiGeometry.Distance(partner, flag) < ZAiGeometry.Distance(partner, runner) &&
                            double.IsFinite(partnerEta) && RouteDamage(partner, x, y, partnerEta) <= 0 &&
                            orders.SendDetour(partner, ZWaypoint.Move(x, y), true, "Wait for support at the secured flag"))
                            orders.Reserve(partner.Id);
                        return true;
                    }
                }
            }
            return false;
        }

        void ReviewFlagExits()
        {
            if (level != ZBotDifficulty.Zod || !AfterOpening || EmergencyAtHome ||
                !world.UseAi2026MissionContinuity) return;
            foreach (var jeep in units)
            {
                if (world.Events.Exists(e => e.type == ZEventType.FlagCaptured && e.otherId == jeep.Id) &&
                    RegroupAtSecuredFlag(jeep))
                {
                    orders.Reserve(jeep.Id);
                    continue;
                }
                if (jeep.Type != "jeep" || !CanPlanUnit(jeep) || IsFortGuard(jeep) ||
                    ClosingOnProductionFlag(jeep) ||
                    jeep.PathMode == WpMode.EnterFort) continue;
                if (world.Flags.Exists(flag => flag.Owner == team &&
                    ZAiGeometry.DistanceSquared(jeep, flag.CenterX, flag.CenterY) < 96 * 96) &&
                    TryGetActiveWithdrawal(jeep, out var pursuer) && IsTankThreat(pursuer) &&
                    !HasFireSupport(jeep, pursuer) && !HasImmediateFinishingShot(jeep, pursuer) &&
                    ZAiGeometry.Distance(jeep, pursuer) < pursuer.RangeTo(jeep) + 96)
                {
                    orders.Reserve(jeep.Id);
                    continue;
                }
                if (jeep.Waypoints.Count > 0 && world.Get(jeep.Waypoints[0].refId) is { Type: "flag" } front &&
                    GoingToFlag(jeep, front) && !world.AreAllied(team, front.Owner) && enemies.Exists(t => IsTankThreat(t) && t.CanAttackObject(jeep) &&
                        ZAiGeometry.Distance(t, front) < t.RangeTo(jeep) + 120))
                {
                    // Preserve armor already moving to the same contested objective.
                    foreach (var ally in units)
                        if (IsTankThreat(ally) && CanPlanUnit(ally) && !IsFortGuard(ally) &&
                            GoingToFlag(ally, front) && !UnderActiveFire(ally) && !HasCommittedFormation(ally) &&
                            ZAiGeometry.Distance(ally, jeep) < 280)
                            orders.Reserve(ally.Id);
                }
                if (!world.Flags.Exists(flag => flag.Owner == team &&
                    ZAiGeometry.DistanceSquared(jeep, flag.CenterX, flag.CenterY) < 48 * 48)) continue;
                if (WithdrawalInProgress(jeep)) continue;
                // Regroup on the slower squad's approach immediately on capture.
                // A later heading change can strand the Jeep in the next tank's range.
                if (world.Events.Exists(e => e.type == ZEventType.FlagCaptured && e.otherId == jeep.Id) &&
                    !units.Exists(u => IsTankThreat(u) && ZAiGeometry.Distance(u, jeep) < 360))
                {
                    bool regrouped = false;
                    foreach (var squad in units)
                    {
                        if (!squad.IsRobot || squad.Waypoints.Count == 0 ||
                            world.Get(squad.Waypoints[0].refId) is not { Type: "flag" } flag ||
                            world.AreAllied(team, flag.Owner) || !GoingToFlag(squad, flag) ||
                            ZAiGeometry.Distance(squad, flag) >= ZAiGeometry.Distance(squad, jeep) ||
                            ZAiGeometry.Distance(jeep, flag) > 360 || ZAiGeometry.Distance(jeep, flag) < 160) continue;
                        int x = flag.CenterX, y = flag.CenterY;
                        double eta = SalvageTravel(jeep, x, y);
                        if (!double.IsFinite(eta) || RouteDamage(jeep, x, y, eta) > 0) continue;
                        if (!orders.SendWithdrawal(jeep, ZWaypoint.Move(x, y), true, "Regroup behind the captured flag")) continue;
                        orders.Reserve(jeep.Id);
                        regrouped = true;
                        break;
                    }
                    if (regrouped) continue;
                }
                foreach (var tank in enemies)
                {
                    if (!IsTankThreat(tank) || !tank.CanAttackObject(jeep) ||
                        !IsClosingOn(jeep, tank) && ZAiGeometry.Distance(jeep, tank) > tank.RangeTo(jeep) + 64 ||
                        ZAiGeometry.Distance(jeep, tank) > tank.RangeTo(jeep) + 180 ||
                        HasFireSupport(jeep, tank) || DecisiveDuelRole(jeep)) continue;
                    if (TryRetreat(jeep, tank, true, anticipate: true, reduceExposure: true, urgentExit: true))
                    {
                        orders.Reserve(jeep.Id);
                        break;
                    }
                }
            }
        }

        void ReviewSupportedWithdrawals()
        {
            if (EmergencyAtHome || level < ZBotDifficulty.Skilled || activeWithdrawalMoves.Count == 0) return;
            finishedWithdrawalMoves.Clear();
            foreach (var (unit, retreat) in activeWithdrawalMoves)
            {
                var threat = retreat.Threat;
                if (!Alive(unit) || unit.Owner != team || !CanPlanUnit(unit) || !MaintainsDefense(unit, retreat.Order) ||
                    threat == null || !Alive(threat) || !enemies.Contains(threat) || !unit.CanAttackObject(threat) ||
                    !unit.WithinAttackRadius(threat) || !SafeShot(unit, threat) || !HasFireSupport(unit, threat) ||
                    Engagement(unit, threat) < tuning.ReengageRatio) continue;
                if (StandAndFight(unit, threat, urgent: true)) finishedWithdrawalMoves.Add(unit);
            }
            foreach (var unit in finishedWithdrawalMoves) activeWithdrawalMoves.Remove(unit);
        }

        readonly List<(ZObject Unit, ZObject Target)> fieldDuels = new();
        ZObject focusedDuel;

        void AssignFieldDuels()
        {
            focusedDuel = null;
            if (homeThreatened || WinningEndgame) return;
            fieldDuels.Clear();
            long closest = long.MaxValue;
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || unit.IsMinion || !unit.CanMove || !unit.CanAttack() ||
                    IsFortGuard(unit) || HasMissionOtherThanCombat(unit) || HasCommittedFormation(unit) ||
                    HoldingSalvageOrder(unit) || ClosingOnProductionFlag(unit) || WithdrawalInProgress(unit) ||
                    isolationOrders.ContainsKey(unit.Id) || hitAndRunAssignments.ContainsKey(unit.Id) ||
                    synchronizedAttacks.Exists(a => a.Lanes.Exists(l => l.Unit == unit))) continue;
                long nearest = long.MaxValue;
                ZObject target = null;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsMobile || enemy.IsMinion || !enemy.CanAttackObject(unit) ||
                        !unit.CanAttackObject(enemy)) continue;
                    long distance = ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY);
                    if (distance >= nearest || !unit.WithinAttackRadius(enemy) && !enemy.WithinAttackRadius(unit) ||
                        !SafeShot(unit, enemy)) continue;
                    nearest = distance;
                    target = enemy;
                }
                if (target == null) continue;
                fieldDuels.Add((unit, target));
                if (nearest >= closest) continue;
                closest = nearest;
                focusedDuel = unit;
            }
            foreach (var (unit, target) in fieldDuels)
            {
                if (unit == focusedDuel || !unit.WithinAttackRadius(target) || ShouldWithdraw(unit, target) ||
                    IsFinishingTarget(unit, target) || target == defenseThreat || unit.Waypoints.Count == 0 &&
                    unit.AttackObject == null) continue;
                orders.Reserve(unit.Id);
            }
        }

        bool HandleTactics(ZObject unit)
        {
            if (AfterOpening && unit.PathMode == WpMode.CraneRepair && world.Get(unit.Waypoints[0].refId) is { IsBridge: true } bridge &&
                !CanSafelyReopenBridge(unit, bridge, out _) && orders.Stop(unit, bridge)) return true;
            bool micro = tuning.AdvancedTacticChance > 0 && InMicroFocus(unit);
            if (micro && HandleDriverCrossfire(unit)) return true;
            if (level == ZBotDifficulty.Zod && unit.Type == ZFlameTank.Type && TryFlameStandoff(unit))
            {
                hitAndRunAssignments.Remove(unit.Id);
                return true;
            }
            if (InitialRush && unit.Type == "grunt" && unit.Grenades == 0 && !EmergencyAtHome && !IsFortGuard(unit) &&
                !ClosingOnProductionFlag(unit) && unit.PathMode is WpMode.Move or WpMode.None &&
                !WithdrawalInProgress(unit))
                foreach (var jeep in units)
                {
                    if (jeep.Type != "jeep" || !unit.WithinAttackRadius(jeep)) continue;
                    var rival = jeep.AttackObject ?? (jeep.PathMode == WpMode.Attack ? world.Get(jeep.Waypoints[0].refId) : null);
                    if (rival?.Type == "jeep" && enemies.Contains(rival) && unit.WithinAttackRadius(rival) &&
                        unit.CanAttackObject(rival) &&
                        SafeShot(unit, rival) && Issue(unit, rival, WpMode.Attack, urgent: true,
                            reason: "Support the nearby Jeep in a driver duel")) return true;
                }
            if (TryHitAndRun(unit)) return true;
            if (ReviewApproachingThreat(unit)) return true;
            if ((AfterOpening || level == ZBotDifficulty.Zod) && TryCaptureAttackedFactory(unit)) return true;
            if (unit.PathMode == WpMode.Attack && world.Get(unit.Waypoints[0].refId) is ZObject site &&
                (level == ZBotDifficulty.Zod && site.IsBridge ? !CanCutBridge(unit, site, out _) :
                    (AfterOpening ? IsTerritorialBuilding(site) : site.IsProducer && !site.IsFort) &&
                    !CanBombardSafely(unit, site)))
                orders.Stop(unit, site);
            if (unit.Waypoints.Count > 0)
            {
                var waypoint = unit.Waypoints[0];
                var mode = waypoint.mode;
                if (mode == WpMode.PickupGrenades && world.Get(waypoint.refId) is ZObject box &&
                    GrenadeRunThreat(unit, box) is ZObject grenadeThreat)
                {
                    if (TryRetreat(unit, grenadeThreat, allowCover: true, anticipate: true, reduceExposure: true))
                        return true;
                    if (unit.WithinAttackRadius(grenadeThreat) && CanStandAndFight(unit, grenadeThreat) &&
                        StandAndFight(unit, grenadeThreat, urgent: true)) return true;
                }
                if (level == ZBotDifficulty.Zod && mode == WpMode.UnitRepair &&
                    world.Get(waypoint.refId) is ZObject station && PursuitMakesRepairUnsafe(unit, station, out var pursuer))
                    return BackOut(unit, pursuer);
                if (mode != WpMode.Move && mode != WpMode.Attack && mode != WpMode.Agro) return false;
                if (level == ZBotDifficulty.Zod && unit.Kind == ZKind.Vehicle &&
                    AvoidDriverExposure(unit, waypoint)) return true;
                if (mode == WpMode.Move)
                {
                    if (level == ZBotDifficulty.Noob && waypoint.refId >= 0 &&
                        world.Get(waypoint.refId) is ZObject flag && flag.Type == "flag" &&
                        ThreatOnAdvance(unit, out double arrival) is ZObject intercept && arrival <= 3 &&
                        Occasion(unit.Id, intercept.Id, (int)Tactic.FlagInterception) < .70 &&
                        BackOut(unit, intercept, allowSafeStop: true))
                        return true;
                    if (waypoint.refId < 0 && withdrawals.TryGetValue(unit.Id, out var withdrawal) &&
                        world.Time < withdrawal.Since + withdrawal.Delay &&
                        waypoint.x == withdrawal.RetreatX && waypoint.y == withdrawal.RetreatY)
                    {
                        var threat = world.Get(withdrawal.Enemy);
                        if (threat == null || !enemies.Contains(threat)) return true;
                        if (AllowsTactic(Tactic.ReturnFire, unit.Id, threat.Id) &&
                            unit.WithinAttackRadius(threat) && SafeShot(unit, threat) &&
                            HasFireSupport(unit, threat) && Engagement(unit, threat) >= tuning.ReengageRatio)
                            return StandAndFight(unit, threat, urgent: true);
                        if (world.Time - withdrawal.ReviewedAt >= 1.25 &&
                            !HasRetreatExit(unit, threat, waypoint.x, waypoint.y))
                        {
                            if (TryRetreat(unit, threat, allowCover: true, replaceStalled: true) ||
                                FightInsteadOfFleeing(unit, threat)) return true;
                            withdrawals.Remove(unit.Id);
                            return orders.Stop(unit, null);
                        }
                        if (level != ZBotDifficulty.Zod)
                        {
                            if (CanStandAndFight(unit, threat) && !CanOpenGap(unit, threat))
                                return StandAndFight(unit, threat);
                            return true;
                        }
                        if (world.Time - withdrawal.ReviewedAt >= 1.25)
                        {
                            double gap = ZAiGeometry.Distance(unit, threat);
                            if (threat.WithinAttackRadius(unit) && (gap <= withdrawal.Gap + 1 ||
                                !CanEscapeAlong(unit, threat, waypoint.x, waypoint.y, covered: true)))
                            {
                                if (!CanOpenGap(unit, threat) && unit.WithinAttackRadius(threat) &&
                                    CanStandAndFight(unit, threat) && StandAndFight(unit, threat, urgent: true)) return true;
                                if (TryRetreat(unit, threat, true, replaceStalled: true))
                                {
                                    withdrawal.RetreatX = unit.Waypoints[0].x;
                                    withdrawal.RetreatY = unit.Waypoints[0].y;
                                }
                                else if (gap <= withdrawal.Gap + 1 && unit.WithinAttackRadius(threat) &&
                                    CanStandAndFight(unit, threat))
                                    return StandAndFight(unit, threat, urgent: true);
                            }
                            withdrawal.Gap = gap;
                            withdrawal.ReviewedAt = world.Time;
                            withdrawals[unit.Id] = withdrawal;
                        }
                        return true;
                    }
                }
                else
                {
                    var target = world.Get(waypoint.refId);
                    if (target != null && target.IsUnit && enemies.Contains(target))
                    {
                        if (!EmergencyAtHome && TryPrioritizeIncomingUnit(unit, target)) return true;
                        if (HoldEngagement(unit, target)) return true;
                        if (IsFinishingTarget(unit, target) && double.IsFinite(FinishingShotTime(unit, target)))
                            return true;
                        if (UnsupportedRobotChase(unit, target))
                        {
                            if (micro && TryDriverCrossfire(unit, target)) return true;
                            return BackOut(unit, target);
                        }
                        if (ShouldWithdraw(unit, target) && BackOut(unit, target)) return true;
                    }
                }
            }
            else if (unit.AttackObject is { IsUnit: true } engaged && enemies.Contains(engaged) &&
                (!withdrawals.TryGetValue(unit.Id, out var previousRetreat) || world.Time >= previousRetreat.Since + 60))
            {
                if (!EmergencyAtHome && TryPrioritizeIncomingUnit(unit, engaged)) return true;
                if (HoldEngagement(unit, engaged)) return true;
            }

            if (micro && TryBridge(unit)) return true;
            if (micro && !homeThreatened && TryAssault(unit)) return true;
            if (!unit.CanAttack()) return false;
            if (TryFinishExposedUnit(unit)) return true;
            if (micro && TryStartDriverCrossfire(unit)) return true;
            if (level == ZBotDifficulty.Zod && TryFinishOpposition(unit, VictoryTarget.Fort)) return true;
            if (ChooseLocalAction(unit, micro)) return true;
            if (TrySupportFront(unit)) return true;
            if (micro && TryInterdictInfrastructure(unit)) return true;
            if (TryFinishOpposition(unit)) return true;
            return TryOrdinaryEngagement(unit, micro);
        }

        // A vehicle overlapping blocked ground has no route preview. Take only the
        // escape step, then let normal capture and combat checks reassess the route.
        bool TryClearFlagApproach(ZObject unit, ZReach reach)
        {
            int zone = world.GetZoneIndex(unit.CenterX, unit.CenterY);
            if (zone < 0 || world.Zones[zone].Flag is not { } flag || !IsNearbyFlag(unit, flag) ||
                world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                !sight.CanSee(flag.CenterX, flag.CenterY) || UnderActiveFire(unit)) return false;
            int component = reach.UnitComp(unit, false);
            return component >= 0 &&
                reach.Nearest(unit.CenterX, unit.CenterY, false, false, component, out int px, out int py, 2) &&
                ZAiGeometry.DistanceSquared(flag, px, py) < ZAiGeometry.DistanceSquared(flag, unit.CenterX, unit.CenterY) &&
                !InWithdrawalArea(unit, px, py) &&
                IssueMove(unit, px, py, "Clear a blocked approach to a nearby flag");
        }

        bool TryOrdinaryEngagement(ZObject unit, bool micro)
        {
            ZObject closest = null;
            double distance = Math.Max(180, unit.AttackRadius + 96);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || !unit.CanAttackObject(enemy) || !SafeShot(unit, enemy) ||
                    UnsupportedRobotChase(unit, enemy) &&
                    (tuning.WithdrawalChance == 0 || !enemy.WithinAttackRadius(unit))) continue;
                double d = ZAiGeometry.Distance(unit, enemy);
                if (d >= distance) continue;
                closest = enemy;
                distance = d;
            }
            if (closest == null) return false;
            if (!EmergencyAtHome && TryPrioritizeIncomingUnit(unit, closest)) return true;
            if (UnsupportedGunApproach(unit, closest))
            {
                if (unit.PathMode == WpMode.Move && !closest.WithinAttackRadius(unit) && !UnderActiveFire(unit))
                {
                    var move = unit.Waypoints[0];
                    var route = ObjectiveExposureRoute(unit, move.x, move.y, false);
                    var objective = orders.GroupObjective(unit).Target;
                    int range = closest.RangeTo(unit);
                    // A rally leg can stop outside the arc while its attack objective is still covered.
                    bool coveredAttack = objective != null && enemies.Contains(objective) && unit.CanAttackObject(objective) &&
                        ZAiGeometry.DistanceSquared(closest, objective.CenterX, objective.CenterY) <= (long)range * range;
                    bool movingAway = ZAiGeometry.DistanceSquared(closest, move.x, move.y) >=
                        ZAiGeometry.DistanceSquared(closest, unit.CenterX, unit.CenterY);
                    if ((!coveredAttack || movingAway) && route != null && double.IsPositiveInfinity(RouteTimeWithin(unit, route,
                        closest.CenterX, closest.CenterY, closest.RangeTo(unit)))) return false;
                }
                return BackOut(unit, closest, allowSafeStop: true, anticipate: true);
            }
            if (micro && level >= ZBotDifficulty.Skilled && unit.WithinAttackRadius(closest))
            {
                var priority = SelectFireTarget(unit, closest);
                if (priority != closest && Issue(unit, priority, WpMode.Attack, reason: "Prioritize group fire"))
                    return true;
            }
            bool openingAttack = unit.Waypoints.Count == 0 && !homeThreatened;
            double exchange = Engagement(unit, closest, openingAttack: openingAttack);
            if (!CanCommitAttack(unit, closest, exchange))
            {
                if (distance > closest.RangeTo(unit) + 36 ||
                    !UnsupportedRobotChase(unit, closest) && !ShouldWithdraw(unit, closest, exchange)) return false;
                return BackOut(unit, closest);
            }

            bool standoff = unit.AttackRadius > closest.AttackRadius + 28 &&
                CanOpenGap(unit, closest);
            if (level >= ZBotDifficulty.Skilled && micro && standoff && distance < closest.AttackRadius + 12 && unit.AiWeaponReloading &&
                AllowsTactic(Tactic.Standoff, unit.Id, closest.Id))
                return TryRetreat(unit, closest, false);
            if (level >= ZBotDifficulty.Skilled && micro && standoff && distance > closest.AttackRadius + 38 &&
                AllowsTactic(Tactic.RoadPosition, unit.Id, closest.Id) && TryRoadPosition(unit, closest)) return true;
            if (unit.Waypoints.Count > 0)
            {
                if (!AllowsTactic(Tactic.Retarget, unit.Id, closest.Id)) return false;
                var current = unit.Waypoints[0];
                if (current.mode == WpMode.Attack)
                {
                    if (current.refId == closest.Id) return true;
                    var previous = world.Get(current.refId);
                    if (previous != null && enemies.Contains(previous) && unit.CanAttackObject(previous) &&
                        distance + 70 > ZAiGeometry.Distance(unit, previous)) return true;
                }
                else if (current.mode == WpMode.Move && distance > Math.Max(unit.AttackRadius, closest.AttackRadius) + 14)
                    return false;
            }
            if (distance > unit.AttackRadius && !Reachable(unit, closest.CenterX, closest.CenterY, 6)) return false;
            if (micro && distance > unit.AttackRadius * .75 && exchange > 1.1 && TryCrossfire(unit, closest)) return true;
            if (AfterOpening && closest.Kind == ZKind.Cannon && !unit.WithinAttackRadius(closest) &&
                TryShelteredBuildingRaid(unit, closest, allowWithdrawal: true)) return true;
            if (AfterOpening && !EmergencyAtHome && unit.Waypoints.Count == 0 && closest.IsRobot &&
                IsTankThreat(unit) && !unit.WithinAttackRadius(closest) && world.Pathing?.Reach is { } reach &&
                !reach.BoxFree(unit.LocX, unit.LocY, unit.WidthPix, unit.HeightPix, false, false) &&
                TryClearFlagApproach(unit, reach)) return true;
            return Issue(unit, closest, WpMode.Attack, reason: nameof(HandleTactics));
        }

        void PlanLowRiskFights()
        {
            if (!CanUseCombatTables) return;
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || !MatchesFreshReference(unit) || HasMissionOtherThanCombat(unit) ||
                    HoldingSalvageOrder(unit) || !unit.CanAttack()) continue;
                double quickest = fortResponseDeadline;
                ZObject target = null;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsUnit || enemy.IsMinion || !unit.CanAttackObject(enemy) || !SafeShot(unit, enemy) ||
                        !MatchesFreshReference(enemy)) continue;
                    if (level == ZBotDifficulty.Skilled && enemy.IsMobile && !AllowFieldAttack(unit, enemy) &&
                        !HasFireSupport(unit, enemy) && !FiringAtGroup(enemy, unit)) continue;
                    if (!ReviewApproach(unit, enemy, enemy.CenterX, enemy.CenterY, unit.RangeTo(enemy))) continue;
                    double eta = TimeToFire(unit, enemy, tuning.FightHorizon);
                    if (eta >= tuning.FightHorizon) continue;
                    var (x, y) = unit.WithinAttackRadius(enemy) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, enemy);
                    int terrain = ReferenceTerrain(unit, enemy, x, y);
                    if (terrain < 0 || !ReferenceSides(unit, enemy, x, y, 0, true, out var ally, out var hostile)) continue;
                    if (ally == null && hostile == null && !KnowsDuel(unit, enemy)) continue;
                    bool inverted = false;
                    int result = ally == null && hostile == null
                        ? ZAi2026CombatTables.Solo(terrain, DuelUnitIndex(unit), DuelUnitIndex(enemy), false)
                        : GroupReference(unit, enemy, ally, hostile, x, y, out inverted);
                    if (result == ZAi2026CombatTables.Missing || (inverted ? result >> 4 : result & 15) < 8) continue;

                    double seconds = eta + enemy.Health / Math.Max(1, ExpectedCombatFirepower(unit, enemy));
                    bool higherValue = target != null && PreferCoArrivingTarget(unit, enemy, target);
                    if (seconds >= fortResponseDeadline || (!higherValue && (seconds >= quickest ||
                        target != null && PreferCoArrivingTarget(unit, target, enemy))) ||
                        !CanInterceptLocalTarget(unit, enemy, seconds) ||
                        EvaluateRouteDamage(unit, x, y, seconds, false, out _, out _) > unit.Health * .20)
                        continue;
                    quickest = seconds;
                    target = enemy;
                }
                if (target == null) continue;
                if (SalvageOrder(unit, target, WpMode.Attack)) orders.Reserve(unit.Id);
                else if (!TryPrepareHitAndRun(unit, target))
                    Issue(unit, target, WpMode.Attack, urgent: true, reason: "Take a measured low-risk local fight");
            }
        }

        bool CanInterceptLocalTarget(ZObject unit, ZObject target, double untilDestroyed)
        {
            if (!target.IsMoving || target.PathMode is not (WpMode.Move or WpMode.ForceMove)) return true;
            double dx = target.CenterX - unit.CenterX, dy = target.CenterY - unit.CenterY;
            double gap = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double recession = (target.Dx * dx + target.Dy * dy) / gap;
            if (recession <= 0) return true;
            double available = unit.RangeTo(target) - gap;
            if (available >= recession * untilDestroyed) return true;
            if (recession >= unit.AiTravelSpeed) return false;
            var (pathX, pathY) = target.PathFinalPoint;
            double progress = Math.Min(1, recession * untilDestroyed /
                Math.Max(1, Math.Sqrt(ZAiGeometry.DistanceSquared(target, pathX, pathY))));
            int x = target.CenterX + (int)((pathX - target.CenterX) * progress);
            int y = target.CenterY + (int)((pathY - target.CenterY) * progress);
            double forecastGap = Math.Max(1, Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y)));
            double fraction = Math.Max(0, 1 - unit.RangeTo(target) / forecastGap);
            int fireX = unit.CenterX + (int)((x - unit.CenterX) * fraction);
            int fireY = unit.CenterY + (int)((y - unit.CenterY) * fraction);
            return SalvageTravel(unit, fireX, fireY, before: untilDestroyed) < untilDestroyed &&
                !world.EngageBarrierBetween(fireX, fireY, x, y) &&
                (!unit.LosActive || world.Sight.Clear(fireX, fireY, world.Sight.ExemptOf(unit), x, y, 0));
        }

        bool TryFinishExposedUnit(ZObject unit)
        {
            if (EmergencyAtHome || unit == fortReserve || IsFrontCover(unit) ||
                unit.Waypoints.Count != 0 || unit.AttackObject != null || OpeningIdle(unit)) return false;
            ZObject target = null;
            ZObject flankTarget = null;
            double best = double.PositiveInfinity;
            double nearestFlank = double.PositiveInfinity;
            double approachRange = unit.AttackRadius + Math.Max(96, unit.AiTravelSpeed * (tuning.FightHorizon + 5));
            foreach (var enemy in enemies)
            {
                if (!IsFinishingTarget(unit, enemy) || ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY) >
                    approachRange * approachRange) continue;
                double eta = FinishingShotTime(unit, enemy);
                if (!double.IsFinite(eta) && level == ZBotDifficulty.Zod)
                {
                    double distance = ZAiGeometry.Distance(unit, enemy);
                    if (distance < nearestFlank)
                    {
                        nearestFlank = distance;
                        flankTarget = enemy;
                    }
                }
                if (eta >= best || CommittedFire(unit, enemy, eta) >= enemy.Health) continue;
                target = enemy;
                best = eta;
            }
            if (target == null) return flankTarget != null && TakeSafeFinishingAngle(unit, flankTarget);
            if (unit.WithinAttackRadius(target)) target = SelectFireTarget(unit, target);
            var order = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = target.CenterX,
                y = target.CenterY, attackTo = true };
            return orders.Send(unit, order, reason: "Finish an exposed unit");
        }

        bool TakeSafeFinishingAngle(ZObject unit, ZObject target)
        {
            if (!unit.CanAttackObject(target) || !SafeShot(unit, target)) return false;
            double direction = Math.Atan2(unit.CenterY - target.CenterY, unit.CenterX - target.CenterX);
            int range = Math.Max(1, unit.RangeTo(target) - 6);
            int bestX = 0, bestY = 0;
            double best = tuning.FightHorizon + 5;
            for (int bearing = -5; bearing <= 6; bearing++)
            {
                if (bearing == 0) continue;
                double angle = direction + bearing * Math.PI / 6;
                int x = target.CenterX + (int)(Math.Cos(angle) * range);
                int y = target.CenterY + (int)(Math.Sin(angle) * range);
                if (!unit.InPlannedReach(target, x, y, unit.RangeTo(target)) ||
                    world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                    unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), target)) continue;
                double eta = SalvageTravel(unit, x, y, before: best);
                if (eta >= best || RouteDamage(unit, x, y, eta + unit.AiWeaponWait + .5) >= unit.Health * .12) continue;
                best = eta;
                bestX = x;
                bestY = y;
            }
            if (best < tuning.FightHorizon + 5)
                return IssueMove(unit, bestX, bestY, "Find a safe shot on a wounded enemy");

            int holdRange = target.RangeTo(unit) + 32;
            if (ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) <=
                (long)(holdRange + 32) * (holdRange + 32)) return false;
            for (int bearing = -5; bearing <= 6; bearing++)
            {
                double angle = direction + bearing * Math.PI / 6;
                int x = target.CenterX + (int)(Math.Cos(angle) * holdRange);
                int y = target.CenterY + (int)(Math.Sin(angle) * holdRange);
                double eta = SalvageTravel(unit, x, y, before: best);
                if (eta >= best || ThreatAlongMove(unit, x, y) != null ||
                    RouteDamage(unit, x, y, eta + .5) >= unit.Health * .12) continue;
                best = eta;
                bestX = x;
                bestY = y;
            }
            if (best < tuning.FightHorizon + 5)
                return IssueMove(unit, bestX, bestY, "Stage just outside the wounded target's range");

            double distance = ZAiGeometry.Distance(unit, target);
            double step = Math.Min(distance - holdRange, unit.AiTravelSpeed * 4);
            if (step <= 8) return false;
            double progress = 0;
            for (int bearing = -2; bearing <= 2; bearing++)
            {
                double angle = direction + Math.PI + bearing * Math.PI / 6;
                int x = unit.CenterX + (int)(Math.Cos(angle) * step);
                int y = unit.CenterY + (int)(Math.Sin(angle) * step);
                double gain = distance - Math.Sqrt(ZAiGeometry.DistanceSquared(target, x, y));
                if (gain <= progress || ThreatAlongMove(unit, x, y) != null) continue;
                double eta = SalvageTravel(unit, x, y, before: tuning.FightHorizon + 5);
                if (!double.IsFinite(eta) || RouteDamage(unit, x, y, eta + .5) >= unit.Health * .12) continue;
                progress = gain;
                bestX = x;
                bestY = y;
            }
            return progress > 0 && IssueMove(unit, bestX, bestY, "Advance toward a safe finishing position");
        }

        static bool IsFinishingTarget(ZObject unit, ZObject enemy) => enemy.IsMobile &&
            enemy.Health <= unit.Damage && enemy.Health * 4L <= enemy.MaxHealth;

        double FinishingShotTime(ZObject unit, ZObject target)
        {
            double horizon = tuning.FightHorizon + (level >= ZBotDifficulty.Skilled ? 5 : 0);
            if (!unit.CanAttackObject(target) || !SafeShot(unit, target)) return double.PositiveInfinity;
            double eta = TimeToFire(unit, target, horizon, allowFinishingApproach: true);
            if (eta >= horizon) return double.PositiveInfinity;
            var (x, y) = FiringApproach(unit, target);
            return RouteDamage(unit, x, y, eta + 1) < unit.Health * .12 ? eta : double.PositiveInfinity;
        }

        bool AnticipatesContact(ZObject unit, ZObject threat) =>
            level != ZBotDifficulty.Skilled || !threat.IsMobile || homeThreatened || EmergencyAtHome ||
            IsFortGuard(unit) || threat.WithinAttackRadius(unit) || UnderActiveFire(unit) ||
            AllowsTactic(Tactic.AnticipateContact, unit.Id, threat.Id);

        bool ReviewApproachingThreat(ZObject unit)
        {
            if (tuning.WithdrawalChance <= 0 || unit == fortReserve || HasMissionOtherThanCombat(unit) ||
                !unit.CanAttack()) return false;
            if (HandleDriverCrossfire(unit))
            {
                orders.Reserve(unit.Id);
                return true;
            }
            var threat = NearTankContact(unit, out _);
            if (threat != null && !UnfavorableApproach(unit, threat)) threat = null;
            if (threat == null && unit.PathMode is WpMode.Move or WpMode.Attack)
            {
                var order = unit.Waypoints[0];
                int x = unit.IsMoving && !unit.PathPending ? unit.PathTargetX : order.x;
                int y = unit.IsMoving && !unit.PathPending ? unit.PathTargetY : order.y;
                if (order.mode == WpMode.Attack && world.Get(order.refId) is ZObject target)
                {
                    if (unit.WithinAttackRadius(target)) return false;
                    (x, y) = FiringApproach(unit, target);
                }
                threat = ThreatAlongMove(unit, x, y, includeFixed: order.mode == WpMode.Move,
                    reviewingWithdrawal: order.mode == WpMode.Move && TryGetActiveWithdrawal(unit, out _));
                if (threat != null && ZAiGeometry.Distance(unit, threat) >
                    1.5 * threat.RangeTo(unit) + ContactLeadDistance(unit, threat)) threat = null;
            }
            if (threat == null || !AnticipatesContact(unit, threat) || AlreadyRetreating(unit, threat) ||
                withdrawals.TryGetValue(unit.Id, out var previous) && previous.Enemy == threat.Id &&
                world.Time < previous.Since + previous.Delay) return false;
            if (unit.PathMode == WpMode.Move && world.Get(unit.Waypoints[0].refId) is { Type: "flag" } flag &&
                !world.AreAllied(team, flag.Owner) && world.CanCaptureFlag(team, flag))
            {
                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: 12);
                if (double.IsFinite(eta) && CanCompleteFlagRun(unit, flag, eta))
                {
                    orders.Reserve(unit.Id);
                    return true;
                }
            }
            if (BackOut(unit, threat, requireEscape: true, anticipate: true)) return true;
            if (unit.WithinAttackRadius(threat) && CanStandAndFight(unit, threat) &&
                StandAndFight(unit, threat, urgent: true)) return true;
            if (unit.PathMode is not (WpMode.Move or WpMode.Attack) || threat.WithinAttackRadius(unit) ||
                !orders.Stop(unit, unit.AttackObject)) return false;
            orders.Reserve(unit.Id);
            world.DebugDecision?.Invoke(unit, "AI 2026", "Stop before crossing hostile firing range");
            return true;
        }

        static double ContactLeadDistance(ZObject unit, ZObject threat) =>
            Math.Max(24, Math.Max(0, threat.AiTravelSpeed) + Math.Max(0, unit.AiTravelSpeed)) *
            Math.Max(1, HalfTurnTime(unit) + TurnSafetyMargin);

        ZObject NearTankContact(ZObject unit, out double arrival)
        {
            arrival = 0;
            ZObject threat = null;
            double closest = double.PositiveInfinity;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile || enemy.Stunned || !IsTankThreat(enemy) || !enemy.CanAttackObject(unit)) continue;
                int range = enemy.RangeTo(unit);
                long distanceSquared = ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY);
                double anticipate = Math.Min(1.5 * range, range + ContactLeadDistance(unit, enemy));
                if (distanceSquared <= (long)range * range || distanceSquared > anticipate * anticipate) continue;
                double contact = TimeToThreatenPosition(enemy, unit, unit.CenterX, unit.CenterY, closest);
                if (contact >= closest) continue;
                threat = enemy;
                closest = contact;
            }
            if (threat != null) arrival = closest;
            return threat;
        }

        bool InMicroFocus(ZObject unit) => !sight.ZoomLimited ||
            ZAiGeometry.DistanceSquared(unit, focusX, focusY) <= 470L * 470 || unit.AttackObject != null;

        ZObject SelectFireTarget(ZObject unit, ZObject closest)
        {
            double best = FirePriority(unit, closest) * (level == ZBotDifficulty.Zod ? 1.15 : 1.35);
            ZObject target = closest;
            foreach (var enemy in enemies)
            {
                if (enemy == closest || !enemy.IsUnit || !unit.CanAttackObject(enemy) ||
                    !unit.WithinAttackRadius(enemy) || !SafeShot(unit, enemy) || !CanCommitAttack(unit, enemy)) continue;
                double score = FirePriority(unit, enemy);
                bool higherValue = PreferCoArrivingTarget(unit, enemy, target);
                if (!higherValue && (score <= best || PreferCoArrivingTarget(unit, target, enemy))) continue;
                best = score;
                target = enemy;
            }
            return target;
        }

        bool TryPrioritizeIncomingUnit(ZObject unit, ZObject current)
        {
            if (level == ZBotDifficulty.Zod && unit.IsRobot && unit.DamageIsMissile && unit.Minions.Count == 0 &&
                unit.Damage >= current.Health && unit.WithinAttackRadius(current) && SafeShot(unit, current) &&
                current.CanAttackObject(unit) && current.WithinAttackRadius(unit)) return false;
            double arrival = IncomingTargetEta(current, unit);
            if (arrival > 5) return false;
            ZObject preferred = current;
            foreach (var enemy in enemies)
            {
                if (enemy == current || !enemy.IsUnit || enemy.IsMinion ||
                    !PreferCoArrivingTarget(unit, enemy, preferred) || !unit.CanAttackObject(enemy) ||
                    !SafeShot(unit, enemy) || TimeToFire(unit, enemy, tuning.FightHorizon) >= tuning.FightHorizon ||
                    !CanCommitAttack(unit, enemy)) continue;
                preferred = enemy;
            }
            return preferred != current && Issue(unit, preferred, WpMode.Attack, urgent: true,
                reason: "Prioritize the higher-value enemy in a shared approach");
        }

        bool PreferCoArrivingTarget(ZObject unit, ZObject candidate, ZObject current)
        {
            if (!candidate.IsMobile || !current.IsMobile || EnemyCombatValue(candidate) <= EnemyCombatValue(current) ||
                CommittedFire(unit, candidate, unit.AiWeaponWait + .5) >= candidate.Health) return false;
            double first = IncomingTargetEta(candidate, unit);
            double second = IncomingTargetEta(current, unit);
            return Math.Abs(first - second) <= 2 && Math.Max(first, second) <= 5;
        }

        double IncomingTargetEta(ZObject enemy, ZObject unit)
        {
            if (!enemy.CanAttackObject(unit)) return double.PositiveInfinity;
            if (enemy.AttackObject == unit && enemy.WithinAttackRadius(unit)) return 0;
            double eta = ObservedApproachArrival(enemy, unit, out double confidence);
            return confidence >= .65 ? eta : double.PositiveInfinity;
        }

        double FirePriority(ZObject unit, ZObject enemy)
        {
            double remaining = enemy.Health - CommittedFire(unit, enemy, unit.AiWeaponWait + .5);
            if (remaining <= 0) return .15;
            double danger = ZAiCombat.Firepower(enemy) * (enemy.WithinAttackRadius(unit) ? 1.25 : .85);
            double stopping = Math.Clamp(unit.Damage / Math.Max(1, remaining), .15, 1.3);
            return (1 + danger) * (.5 + stopping);
        }

        double CommittedFire(ZObject unit, ZObject enemy, double deadline)
        {
            double damage = level == ZBotDifficulty.Zod ?
                IncomingFriendlyFire(world.PendingMissiles, enemy, deadline) +
                IncomingFriendlyFire(world.QueuedMissiles, enemy, deadline) : 0;
            foreach (var ally in allies)
                if (ally != unit && !ally.Stunned && ally.AttackObject == enemy &&
                    ally.WithinAttackRadius(enemy) && ally.AiWeaponWait <= deadline)
                    damage += ally.Damage * (ally.DamageIsMissile ? .7 : Math.Clamp(ally.DamageChance, .05, 1));
            return damage;
        }

        double IncomingFriendlyFire(IReadOnlyList<ZMissile> shots, ZObject target, double deadline)
        {
            double damage = 0;
            contacts.TryGetValue(target.Id, out var contact);
            foreach (var shot in shots)
            {
                double time = shot.explodeTime - world.Time;
                if (time < 0 || time > deadline || shot.team == Team.Neutral || !world.AreAllied(team, shot.team) ||
                    shot.debris || shot.onlyId >= 0 && shot.onlyId != target.Id) continue;
                double x = target.CenterX + contact.Vx * time - shot.x;
                double y = target.CenterY + contact.Vy * time - shot.y;
                double radius = shot.radius + Math.Min(target.WidthPix, target.HeightPix) * .5;
                double distance = Math.Sqrt(x * x + y * y);
                if (radius > 0 && distance < radius) damage += shot.damage * (1 - distance / radius);
            }
            return damage;
        }

        double Engagement(ZObject unit, ZObject target, bool assessDuel = true, bool openingAttack = false)
        {
            double weight = tuning.ApproachSupportWeight;
            double exchange = ZAiCombat.Exchange(unit, target, level >= ZBotDifficulty.Skilled);
            if (assessDuel) exchange = JudgeDuel(unit, target, exchange, openingAttack);
            if (level == ZBotDifficulty.Zod)
                exchange = exchange * GrenadeFirepowerMultiplier(unit, target) / GrenadeFirepowerMultiplier(target, unit);
            if (weight == 0) return exchange;
            double support = LocalSupport(unit, target);
            if (level == ZBotDifficulty.Zod && support > 1 && IsRobotAgainstTank(unit, target) &&
                target.Type != ZFlameTank.Type && ScreenCovers(unit))
                support *= support;
            exchange *= 1 + weight * (support - 1);
            return double.IsFinite(StandoffControlTime(unit, target)) ? Math.Max(1.3, exchange) : exchange;
        }

        double GrenadeFirepowerMultiplier(ZObject unit, ZObject target)
        {
            if (!unit.IsRobot || (unit.Grenades <= 0 && (unit.Leader?.Grenades ?? 0) <= 0) ||
                ZWorld.GrenadeRuleDeviation && target.IsRobot && unit.Type != "grunt") return 1;
            double burst = world.S.grenade_damage * ZConst.MAX_UNIT_HEALTH * (target.IsMobile ? .42 : .60) /
                Math.Max(.2, world.S.grenade_attack_speed);
            return Math.Clamp(burst / Math.Max(1, ZAiCombat.Firepower(unit)), 1, 24);
        }

        bool CanCommitAttack(ZObject unit, ZObject target) => CanCommitAttack(unit, target, Engagement(unit, target));

        // A badly damaged mobile unit still fires at full strength. Its reduced value
        // affects the price of pursuit, never its actual firepower or defensive threat.
        bool DamagedWithoutRepair(ZObject unit) => DamagedWithoutRepair(unit, unit.Health);

        bool DamagedWithoutRepair(ZObject unit, double health) => unit.IsMobile && health * 4 <= unit.MaxHealth &&
            (unit.Kind != ZKind.Vehicle || !objectives.Exists(site => site.CanRepairUnit(unit.Owner)));

        bool RiskToArmorTooHigh(ZObject unit, ZObject target, double remaining)
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !IsTankThreat(unit) || !IsTankThreat(target))
                return false;
            // Trading away a healthy tank's future mobility to finish an already crippled tank
            // is a poor exchange. A screen that can disengage without taking damage is still useful.
            return remaining <= 0 || remaining < unit.Health && unit.Health * 4L > unit.MaxHealth &&
                DamagedWithoutRepair(unit, remaining) && DamagedWithoutRepair(target);
        }

        bool AvoidUnsupportedChase(ZObject unit, ZObject target)
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !target.IsMobile ||
                unit.WithinAttackRadius(target) || target.WithinAttackRadius(unit) ||
                !target.CanAttackObject(unit)) return false;
            if (!DamagedWithoutRepair(unit) && !(IsTankThreat(unit) && DamagedWithoutRepair(target))) return false;
            if (HasFireSupport(unit, target) || target.AttackObject is ZObject ally &&
                ally != unit && ally.Owner == team && target.WithinAttackRadius(ally)) return false;
            return target.RangeTo(unit) >= unit.RangeTo(target) &&
                (target.Damage >= unit.Health || IsTankThreat(target) && target.AiWeaponWait <= tuning.Tactics);
        }

        bool CanCommitAttack(ZObject unit, ZObject target, double exchange)
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiDuels);
            if (AvoidKnownKite(unit, target) || AvoidUnsupportedChase(unit, target) ||
                UnsupportedGunApproach(unit, target)) return false;
            bool control = double.IsFinite(StandoffControlTime(unit, target));
            if (!control && IsRobotAgainstTank(unit, target) && !unit.WithinAttackRadius(target)) return false;
            if (!control && level >= ZBotDifficulty.Skilled && target.IsUnit && !unit.WithinAttackRadius(target) &&
                (CoveredApproach(unit, target) || target.Health > unit.Damage &&
                    ZAiCombat.Power(target) > 1.65 * ZAiCombat.Power(unit) && !HasFireSupport(unit, target)))
                return false;
            if (withdrawals.TryGetValue(unit.Id, out var withdrawal) &&
                world.Time < withdrawal.Since + 60 &&
                (withdrawal.Enemy == target.Id ||
                    NearWithdrawalPoint(withdrawal.X, withdrawal.Y, target.CenterX, target.CenterY)))
                return world.Time >= withdrawal.Since + withdrawal.Delay && exchange >= tuning.ReengageRatio;
            return exchange >= tuning.EngageRatio || Occasion(unit.Id, target.Id, 3) < tuning.BadFight ||
                CanPressSupportedFight(unit, target, exchange, tuning.EngageRatio);
        }

        bool CoveredApproach(ZObject unit, ZObject target)
        {
            var (x, y) = FiringApproach(unit, target);
            double opposition = 0;
            foreach (var guard in enemies)
            {
                if (guard == target || !guard.CanAttackObject(unit)) continue;
                int range = guard.RangeTo(unit) + (guard.IsMobile ? Math.Min(56, guard.MoveSpeed * 4) : 0);
                if (ZAiGeometry.DistanceSquared(guard, x, y) <= (long)range * range)
                    opposition += ZAiCombat.Power(guard);
            }
            double support = ZAiCombat.Power(unit);
            if (opposition <= support * 1.15) return false;
            foreach (var ally in allies)
            {
                if (ally == unit || ally.Stunned || !ally.CanAttack() ||
                    ally.AttackObject != null && ally.AttackObject != target) continue;
                int reach = ally.AttackRadius + 40;
                if (ZAiGeometry.DistanceSquared(ally, x, y) <= (long)reach * reach)
                    support += ZAiCombat.Power(ally) * .8;
            }
            return opposition > support * 1.15;
        }

        bool ShouldWithdraw(ZObject unit, ZObject target) => tuning.WithdrawalChance > 0 &&
            ShouldWithdraw(unit, target, Engagement(unit, target));

        // Spend a field advantage only if it survives the exchange and the reinforcements
        // that can actually get to this fight before it ends.
        bool CanAbsorbLoss(ZObject target, double cost, double finish)
        {
            double margin = friendlyFieldPower - hostileFieldPower - cost;
            if (margin <= 0 || !double.IsFinite(finish) || finish > ForecastHorizon) return false;
            foreach (var reinforcement in reinforcements)
            {
                if (TimeUntilReady(reinforcement) > finish ||
                    !ForecastContact(reinforcement, target, out double arrival, out double power) ||
                    arrival > finish) continue;
                margin -= power;
                if (margin <= 0) return false;
            }
            return true;
        }

        bool CanReachRepairBefore(ZObject tank, double finish)
        {
            if (!IsTankThreat(tank)) return false;
            foreach (var site in objectives)
            {
                if (!site.CanRepairUnit(tank.Owner)) continue;
                if (tank.OnRepairPad(site.Id)) return true;
                if (site.RepairingUnit ? site.RepairTime - world.Time >= finish : site.BayTakenFor(tank)) continue;
                if (!site.GetRepairEntrance(out int x, out int y)) continue;
                if (SalvageTravel(tank, x, y, boarding: true, before: finish) < finish) return true;
            }
            return false;
        }

        bool CanPressSupportedFight(ZObject unit, ZObject target, double exchange, double threshold)
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || sight.HasLimitedInformation ||
                !unit.IsRobot || !target.IsUnit || exchange < threshold * .8 ||
                friendlyFieldPower <= hostileFieldPower || !unit.WithinAttackRadius(target) ||
                !unit.CanAttackObject(target) || !HasFireSupport(unit, target) || !SafeShot(unit, target)) return false;
            double finish = SalvageFireTime(unit, target, ZAiGeometry.Distance(unit, target), 0);
            return finish <= GroupAttackHorizon && !CanReachRepairBefore(target, finish) &&
                CanAbsorbLoss(target, SquadPowerAtRisk(unit), finish);
        }

        static double SquadPowerAtRisk(ZObject unit)
        {
            double cost = ZAiCombat.Power(unit);
            foreach (var member in unit.Minions)
                if (Alive(member)) cost += ZAiCombat.Power(member);
            return cost;
        }

        bool ShouldWithdraw(ZObject unit, ZObject target, double exchange) =>
            Occasion(unit.Id, target.Id, 20) < tuning.WithdrawalChance &&
            exchange < tuning.HoldRatio && Occasion(unit.Id, target.Id, 3) >= tuning.BadFight &&
            !CanPressSupportedFight(unit, target, exchange, tuning.HoldRatio);

        static bool FiringAtGroup(ZObject unit, ZObject target) =>
            unit.AttackObject is ZObject firingAt && (firingAt.Leader ?? firingAt) == (target.Leader ?? target);

        static bool HasFiringContact(ZObject unit, ZObject target)
        {
            if (!FiringAtGroup(unit, target)) return false;
            if (unit.Waypoints.Count != 0 && unit.Waypoints[0].mode is not (WpMode.Attack or WpMode.Agro)) return false;
            int reach = unit.RangeTo(target);
            return ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) <= (long)reach * reach;
        }

        bool LosingFiringExchange(ZObject unit, ZObject target) =>
            tuning.WithdrawalChance > 0 &&
            (unit.Health <= unit.MaxHealth * .45 || (long)unit.Damage * 8 < target.Damage) &&
            ShouldWithdraw(unit, target, ZAiCombat.Exchange(unit, target, level >= ZBotDifficulty.Skilled));

        bool HoldEngagement(ZObject unit, ZObject target)
        {
            if (!HasFiringContact(unit, target) || !Alive(target) || !unit.CanAttackObject(target) ||
                !unit.WithinAttackRadius(target) || !SafeShot(unit, target)) return false;

            // A firing unit keeps its order unless a bad live exchange warrants a viable escape.
            if (target.CanAttackObject(unit) && target.WithinAttackRadius(unit) && LosingFiringExchange(unit, target))
                BackOut(unit, target, requireEscape: true);
            return true;
        }

        static bool IsTankThreat(ZObject target) => target.Kind == ZKind.Vehicle &&
            (target.Type is "light" or "medium" or "heavy" or ZMTank.Type or ZFlameTank.Type || ZBigTanks.Is(target.Type));

        internal static bool IsRobotAgainstTank(ZObject unit, ZObject target) => unit.IsRobot && IsTankThreat(target);

        bool UnsupportedRobotChase(ZObject unit, ZObject target) =>
            IsRobotAgainstTank(unit, target) && !unit.WithinAttackRadius(target) &&
            double.IsPositiveInfinity(StandoffControlTime(unit, target));

        double StandoffControlTime(ZObject unit, ZObject target)
        {
            if (level != ZBotDifficulty.Zod || !unit.IsElectroWeapon || unit.Damage <= 0 || !target.CanBeStunned() ||
                !unit.CanAttackObject(target) || !target.CanAttackObject(unit)) return double.PositiveInfinity;
            int reach = unit.RangeTo(target), retaliation = target.RangeTo(unit);
            if (reach - retaliation < 8) return double.PositiveInfinity;
            double distance = ZAiGeometry.Distance(unit, target);
            if (distance <= retaliation + 3 || distance > reach + tuning.FightHorizon * unit.AiTravelSpeed)
                return double.PositiveInfinity;

            double finish = Math.Max(0, Math.Ceiling(target.Health / (double)unit.Damage) - 1) * ZElectro.CycleTicks;
            if (finish > 0 && ZElectro.CycleTicks >= ZElectro.StunTicks ||
                ZElectro.StunChainMaxTicks > 0 && finish >= ZElectro.StunChainMaxTicks ||
                ZElectro.StunGraceTicks > 0 && target.StunCount > 0) return double.PositiveInfinity;

            double shift = Math.Max(0, distance - (reach - 4)) / distance;
            int x = unit.CenterX + (int)((target.CenterX - unit.CenterX) * shift);
            int y = unit.CenterY + (int)((target.CenterY - unit.CenterY) * shift);
            double travel = shift > 0 ? SalvageTravel(unit, x, y, before: tuning.FightHorizon) : 0;
            double recharge = unit.ElPhase == ElectroPhase.Recharging
                ? ZElectro.Seconds(Math.Max(0, unit.ElReadyTick - world.TickIndex)) : 0;
            double windup = unit.ElPhase == ElectroPhase.Windup
                ? ZElectro.Seconds(Math.Max(0, unit.ElReleaseTick - world.TickIndex)) : ZElectro.Seconds(ZElectro.WindupTicks);
            double release = Math.Max(travel, recharge) + windup;
            if (release > tuning.FightHorizon || world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                !unit.AiSalvageLine(x, y, target)) return double.PositiveInfinity;

            contacts.TryGetValue(target.Id, out var motion);
            double lookAhead = target.Stunned ? 0 : Math.Min(2, release);
            double dx = target.CenterX + lookAhead * motion.Vx - x;
            double dy = target.CenterY + lookAhead * motion.Vy - y;
            double firingGap = dx * dx + dy * dy;
            if (firingGap <= (long)(retaliation + 3) * (retaliation + 3) || firingGap > (long)reach * reach)
                return double.PositiveInfinity;

            // Stun stops movement. Guns with a shot from their current position can still fire.
            double incoming = RouteDamage(unit, x, y, release) + IncomingSalvageDamage(unit, x, y, target) *
                Math.Min(6, finish * ZConst.TICK);
            return incoming < unit.Health * .45 ? release : double.PositiveInfinity;
        }

        bool CanOpenGap(ZObject unit, ZObject threat)
        {
            double speed = unit.AiTravelSpeed;
            if (speed <= threat.AiTravelSpeed * 1.05) return false;
            foreach (var enemy in enemies)
            {
                if (enemy == threat) continue;
                int reach = enemy.RangeTo(unit) + 36;
                long distanceSquared = ZAiGeometry.DistanceSquared(enemy, unit.CenterX, unit.CenterY);
                if (reach < 0 || distanceSquared > (long)reach * reach) continue;
                double enemySpeed = enemy.AiTravelSpeed;
                if (speed > enemySpeed * 1.05) continue;
                bool pursuing = enemy.AttackObject == unit || enemy.AttackObject?.Leader == unit ||
                    contacts.TryGetValue(enemy.Id, out var contact) &&
                    (unit.CenterX - contact.X) * contact.Vx + (unit.CenterY - contact.Y) * contact.Vy >
                        Math.Sqrt(distanceSquared) * enemySpeed * .35;
                if (pursuing && enemy.CanAttackObject(unit)) return false;
            }
            return true;
        }

        bool CanStandAndFight(ZObject unit, ZObject threat) => unit.CanAttackObject(threat) && SafeShot(unit, threat) &&
            (unit.WithinAttackRadius(threat) || !IsRobotAgainstTank(unit, threat) &&
                threat.WithinAttackRadius(unit) && Reachable(unit, threat.CenterX, threat.CenterY, 6) &&
                (level != ZBotDifficulty.Zod || TimeToFire(unit, threat, tuning.FightHorizon) <= tuning.FightHorizon));

        bool TryFlameStandoff(ZObject unit)
        {
            var threat = unit.AttackObject;
            if (threat == null || !threat.IsUnit || !enemies.Contains(threat) || !threat.CanAttackObject(unit) ||
                !unit.WithinAttackRadius(threat) || HasMissionOtherThanCombat(unit)) return false;
            if (unit.Waypoints.Count != 0 && unit.Waypoints[0].mode != WpMode.Attack) return false;

            int retaliation = threat.RangeTo(unit), reach = unit.RangeTo(threat);
            double gap = ZAiGeometry.Distance(unit, threat);
            if (gap < 1 || gap > retaliation + 10 || reach < retaliation + 28) return false;
            if (threat.CanMove && !CanOpenGap(unit, threat) &&
                (gap <= retaliation || unit.AiTravelSpeed < threat.AiTravelSpeed)) return false;
            double step = reach - 12 - gap;
            int x = unit.CenterX + (int)((unit.CenterX - threat.CenterX) * step / gap);
            int y = unit.CenterY + (int)((unit.CenterY - threat.CenterY) * step / gap);
            double travel = SalvageTravel(unit, x, y);
            return x >= 0 && y >= 0 && x < world.Map.WidthPix && y < world.Map.HeightPix &&
                !world.EngageBarrierBetween(x, y, threat.CenterX, threat.CenterY) &&
                (!unit.LosActive || world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), threat)) &&
                double.IsFinite(travel) && RouteDamage(unit, x, y, travel) < unit.Health * .45 &&
                IssueMove(unit, x, y, "Keep firing while backing out of enemy range");
        }

        // An unsupported short-range shooter must live long enough to fire again.
        bool UnsupportedGunApproach(ZObject unit, ZObject gun)
        {
            bool leadsInfantry = unit.IsRobot && !unit.IsMinion &&
                !(world.UseAi2026TacticalGroups && WinningEndgame && AllFlagsControlled);
            if (gun.Kind != ZKind.Cannon || !(IsTankThreat(unit) || leadsInfantry) || EmergencyAtHome || gun.Stunned || !gun.DamageIsMissile ||
                !gun.CanAttackObject(unit) || !unit.DamageIsMissile || unit.WithinAttackRadius(gun) ||
                unit.Health > 2 * gun.Damage || unit.Damage >= gun.Health || HasFireSupport(unit, gun))
                return false;
            // Count only the exposed part of the approach. A ready gun can fire on entry.
            double gap = Math.Min(ZAiGeometry.Distance(unit, gun), gun.RangeTo(unit)) - unit.RangeTo(gun);
            if (gap <= 0 || gun.AttackSpeed <= 0 || gun.AttackObject != null && gun.AttackObject != unit &&
                gun.WithinAttackRadius(gun.AttackObject)) return false;
            double exposed = gap / Math.Max(1, unit.AiTravelSpeed);
            // Destroying the gun after its next launch cannot recall the incoming shell.
            double secondLaunch = gun.AiWeaponWait + gun.AttackSpeed;
            double impact = exposed + unit.AttackSpeed + unit.RangeTo(gun) / Math.Max(1d, unit.MissileSpeed);
            return impact + tuning.Tactics >= secondLaunch && !unit.HasOtherGunAttacker(gun) &&
                !HasTimelyCoveringFire(unit, gun, secondLaunch);
        }

        // A finishing shot still requires reaching firing range before the gun neutralizes the tank.
        bool LethalGunApproach(ZObject unit, ZObject threat) =>
            level == ZBotDifficulty.Zod && threat.Kind == ZKind.Cannon && IsTankThreat(unit) &&
            threat.CanAttackObject(unit) && !unit.WithinAttackRadius(threat) &&
            threat.RangeTo(unit) >= unit.RangeTo(threat) && !EmergencyAtHome &&
            !threat.WithinAttackRadius(unit) && TimeBeforeNeutralized(unit, threat) <
                TimeToFire(unit, threat, tuning.FightHorizon, allowFinishingApproach: true, rangeMargin: 0);

        bool StandAndFight(ZObject unit, ZObject threat, bool urgent = false)
        {
            if (LethalHoverDuel(unit, threat) && !threat.WithinAttackRadius(unit) &&
                (unit.HoldPosition || unit.PathMode == WpMode.Move && AlreadyRetreating(unit, threat)))
            {
                orders.Reserve(unit.Id);
                return true;
            }
            if (LethalGunApproach(unit, threat))
            {
                if (TryRetreat(unit, threat, allowCover: true, anticipate: true)) return true;
                if (!unit.HoldPosition && !orders.Stop(unit, threat, hold: true)) return false;
                orders.Reserve(unit.Id);
                return true;
            }
            if (unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack &&
                unit.Waypoints[0].refId == threat.Id) return true;
            if (!Issue(unit, threat, WpMode.Attack, urgent: urgent)) return false;
            withdrawals.Remove(unit.Id);
            return true;
        }

        bool CanApproachFlag(ZObject unit, ZObject flag) =>
            Occasion(unit.Id, flag.Id, 22) >= tuning.FlagCheckChance ||
            DangerousFor(flag) is not ZObject threat || CanCommitAttack(unit, threat);

        ZObject RecentDriverThreat(ZObject unit)
        {
            if (level != ZBotDifficulty.Zod || unit.Kind != ZKind.Vehicle || !unit.CanBeSnipedFlag ||
                !withdrawals.TryGetValue(unit.Id, out var withdrawal) || world.Time >= withdrawal.Since + withdrawal.Delay ||
                world.Get(withdrawal.Enemy) is not ZObject threat || !Alive(threat) || !enemies.Contains(threat) ||
                !threat.CanSnipe || !threat.CanAttackObject(unit) || CanOpenGap(unit, threat)) return null;
            return threat;
        }

        bool ReturnsThroughDriverFire(ZObject unit, ZObject flag, ZObject threat)
        {
            double dx = flag.CenterX - unit.CenterX, dy = flag.CenterY - unit.CenterY;
            double lengthSquared = dx * dx + dy * dy;
            if (lengthSquared < 1) return false;
            double ex = threat.CenterX - unit.CenterX, ey = threat.CenterY - unit.CenterY;
            double horizon = Math.Min(1, 3 * unit.AiTravelSpeed / Math.Sqrt(lengthSquared));
            double along = Math.Clamp((ex * dx + ey * dy) / lengthSquared, 0, horizon);
            if (along <= 0) return false;
            int x = unit.CenterX + (int)(dx * along), y = unit.CenterY + (int)(dy * along);
            int range = threat.RangeTo(unit);
            return ZAiGeometry.DistanceSquared(threat, x, y) <= (long)range * range &&
                !world.EngageBarrierBetween(threat.CenterX, threat.CenterY, x, y);
        }

        static bool NearWithdrawalPoint(int x, int y, int px, int py) =>
            (long)(x - px) * (x - px) + (long)(y - py) * (y - py) <= 180L * 180;

        bool InWithdrawalArea(ZObject unit, int x, int y) =>
            withdrawals.TryGetValue(unit.Id, out var withdrawal) && world.Time < withdrawal.Since + withdrawal.Delay &&
            NearWithdrawalPoint(withdrawal.X, withdrawal.Y, x, y) &&
            ZAiGeometry.DistanceSquared(unit, withdrawal.X, withdrawal.Y) >
                (long)(withdrawal.X - x) * (withdrawal.X - x) + (long)(withdrawal.Y - y) * (withdrawal.Y - y);

        bool AvoidDriverExposure(ZObject unit, ZWaypoint waypoint)
        {
            bool exposed = unit.CanBeSniped();
            var target = waypoint.mode is WpMode.Attack or WpMode.Agro ? world.Get(waypoint.refId) : null;
            bool openingLid = !exposed && unit.HasLid && unit.CanBeSnipedFlag && unit.Drivers.Count != 0 &&
                target?.CanSnipe == true && unit.AttackObject != target;
            if (!exposed && !openingLid) return false;

            double maxAdvance = target == null ? double.PositiveInfinity : Math.Max(0,
                ZAiGeometry.Distance(unit, target) - unit.RangeTo(target) + 10);
            int x = target?.CenterX ?? waypoint.x, y = target?.CenterY ?? waypoint.y;
            double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y));
            double speed = Math.Max(1, unit.AiTravelSpeed);
            const double horizon = 3;
            double travel = Math.Min(maxAdvance, Math.Min(distance, speed * horizon));
            x = unit.CenterX + (int)((x - unit.CenterX) * travel / Math.Max(1, distance));
            y = unit.CenterY + (int)((y - unit.CenterY) * travel / Math.Max(1, distance));
            EvaluateRouteDamage(unit, x, y, horizon, openingLid, out double crewDamage, out var threat, crewOnly: true);
            if (threat == null || crewDamage < unit.Drivers[0] * (openingLid ? .9 : .7)) return false;
            // A retreat already taking the crew out of danger can finish under its current order.
            if (AlreadyRetreating(unit, threat)) return false;
            if (!BackOut(unit, threat, allowSafeStop: true)) return false;
            world.DebugDecision?.Invoke(unit, "AI 2026", $"Reassess advance under driver fire from #{threat.Id}");
            return true;
        }

        bool BackOut(ZObject unit, ZObject threat, bool allowSafeStop = false, bool requireEscape = false,
            bool anticipate = false, bool urgentExit = false)
        {
            if (HasImmediateFinishingShot(unit, threat)) return StandAndFight(unit, threat, urgent: true);
            if (UnderActiveFire(unit, threat))
                return unit.WithinAttackRadius(threat) && FightInsteadOfFleeing(unit, threat);
            bool close = ZAiGeometry.Distance(unit, threat) <= threat.RangeTo(unit) + 36;
            bool lastResort = LastResortWithdrawal(unit, threat);
            bool canWithdraw = (close || anticipate || lastResort) && tuning.WithdrawalChance > 0;
            bool leaving = canWithdraw && TryRetreat(unit, threat, true,
                    requireEscape: requireEscape && !anticipate, useReference: anticipate || !allowSafeStop && !requireEscape,
                    anticipate: anticipate, urgentExit: urgentExit);
            if (!leaving && canWithdraw && urgentExit && BreakingPursuit(unit, threat))
                leaving = BreakFiringContact(unit, threat);
            if (!leaving)
            {
                bool safeStop = allowSafeStop && !threat.WithinAttackRadius(unit);
                if (lastResort && !safeStop)
                    return FightInsteadOfFleeing(unit, threat);
                if (requireEscape) return false;
                if (close && !safeStop && CanStandAndFight(unit, threat)) return StandAndFight(unit, threat);
                if (level == ZBotDifficulty.Zod && close && !safeStop && !threat.Stunned &&
                    threat.CanAttackObject(unit) && unit.CanAttackObject(threat) && SafeShot(unit, threat) &&
                    !IsRobotAgainstTank(unit, threat) && TimeToFire(unit, threat, 4) <= 4)
                    return StandAndFight(unit, threat);
                if (unit.Waypoints.Count == 0) return false;
                var mode = unit.Waypoints[0].mode;
                if (!(mode is WpMode.Attack or WpMode.Agro || safeStop && mode == WpMode.Move) ||
                    !orders.Stop(unit, unit.AttackObject)) return false;
            }
            orders.Reserve(unit.Id);
            RememberWithdrawal(unit, threat);
            return true;
        }

        void RememberWithdrawal(ZObject unit, ZObject threat)
        {
            if (HasProductionRaidOrder(unit)) return;
            // Recheck the exchange before retreating beyond supporting fire.
            if (level == ZBotDifficulty.Skilled) nextTactics = Math.Min(nextTactics, world.Time + tuning.Tactics);
            double delay = 8;
            if (withdrawals.TryGetValue(unit.Id, out var previous) && world.Time < previous.Since + 60 &&
                (previous.Enemy == threat.Id || NearWithdrawalPoint(previous.X, previous.Y, threat.CenterX, threat.CenterY)))
                delay = Math.Min(48, previous.Delay * 2);
            var retreat = unit.Waypoints.Count > 0 ? unit.Waypoints[0] : ZWaypoint.Cleared;
            withdrawals[unit.Id] = (threat.Id, threat.CenterX, threat.CenterY, retreat.x, retreat.y, world.Time, delay,
                ZAiGeometry.Distance(unit, threat), world.Time);
        }

        bool TryRegroupUnderThreat(ZObject unit, ZObject threat)
        {
            if (UnderActiveFire(unit)) return false;
            if (world.UseAi2026TacticalGroups && coveredRegroups.TryGetValue(unit, out var rally) &&
                rally.Threat == threat && world.Time < rally.Until && MaintainsDefense(unit, rally.Post)) return false;
            double best = 8;
            int bestX = 0, bestY = 0;
            ZObject bestAnchor = null;
            double opposition = ZAiCombat.Power(threat);
            foreach (var anchor in allies)
            {
                if (!ProvidesFireSupport(anchor, unit, threat) || world.UseAi2026TacticalGroups && anchor.IsMoving ||
                    anchor.Health < anchor.MaxHealth * .40 ||
                    ZAiGeometry.DistanceSquared(unit, anchor.CenterX, anchor.CenterY) > 360L * 360) continue;
                double dx = anchor.CenterX - threat.CenterX, dy = anchor.CenterY - threat.CenterY;
                double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                if (length < threat.RangeTo(anchor) || length > threat.RangeTo(anchor) + anchor.RangeTo(threat) + 60)
                    continue;
                double supportingPower = ZAiCombat.Power(anchor);
                foreach (var partner in allies)
                    if (partner != anchor && ProvidesFireSupport(partner, unit, threat) &&
                        ZAiGeometry.DistanceSquared(partner, anchor.CenterX, anchor.CenterY) <= 96L * 96)
                        supportingPower += ZAiCombat.Power(partner);
                if (supportingPower <= opposition * 1.15) continue;

                double side = unit.Id % 2 == 0 ? 28 : -28;
                int x = anchor.CenterX + (int)((dx * 40 - dy * side) / length);
                int y = anchor.CenterY + (int)((dy * 40 + dx * side) / length);
                if (world.UseAi2026TacticalGroups && ExposedCrateOnLeg(unit, x, y, 4) != null) continue;
                if (ZAiGeometry.DistanceSquared(threat, x, y) <=
                    ZAiGeometry.DistanceSquared(threat, unit.CenterX, unit.CenterY)) continue;
                double turn = RetreatTurnTime(unit, x, y);
                double eta = SalvageTravel(unit, x, y, before: best - turn) + turn;
                bool lastResort = LastResortWithdrawal(unit, threat);
                if (eta >= best || (lastResort
                    ? !CanRallyBeforePursuer(unit, threat, anchor, x, y, eta)
                    : !CanEscapeAfterTurning(unit, threat, x, y, covered: true, turn))) continue;
                best = eta;
                bestX = x;
                bestY = y;
                bestAnchor = anchor;
            }
            return bestAnchor != null && SendCoveredRegroup(unit, threat, bestAnchor, ZWaypoint.Move(bestX, bestY),
                best, moving: false);
        }

        double LocalSupport(ZObject unit, ZObject target)
        {
            if (!target.IsUnit) return 1;
            double own = Math.Max(1, ZAiCombat.Power(unit)), enemy = Math.Max(1, ZAiCombat.Power(target));
            double friendly = own, hostile = enemy;
            double dx = target.CenterX - unit.CenterX, dy = target.CenterY - unit.CenterY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double approach = Math.Max(0, 1 - Math.Max(0, unit.RangeTo(target) - 16) / distance);
            double endX = dx * approach, endY = dy * approach;
            double lengthSquared = endX * endX + endY * endY;
            foreach (var o in allies)
                if (o != unit && o.CanAttackObject(target) && o.WithinAttackRadius(target) &&
                    (o.AttackObject == null || o.AttackObject == target) &&
                    (level != ZBotDifficulty.Zod || target.Type != ZFlameTank.Type ||
                        TimeToFire(o, target, tuning.FightHorizon) <= tuning.FightHorizon))
                    friendly += ZAiCombat.Power(o);
            foreach (var o in enemies)
            {
                if (o == target || !o.IsUnit || !o.CanAttack() || !o.CanAttackObject(unit)) continue;
                double offsetX = o.CenterX - unit.CenterX, offsetY = o.CenterY - unit.CenterY;
                double step = lengthSquared > 0 ? Math.Clamp((offsetX * endX + offsetY * endY) / lengthSquared, 0, 1) : 0;
                double x = offsetX - step * endX, y = offsetY - step * endY;
                double range = o.RangeTo(unit) + Math.Min(96, o.MoveSpeed * 3);
                if (x * x + y * y <= range * range) hostile += ZAiCombat.Power(o);
            }
            return Math.Sqrt(friendly * enemy / (own * hostile));
        }

        bool SafeShot(ZObject unit, ZObject enemy) => SafeShot(unit, enemy.CenterX, enemy.CenterY);

        bool SafeShot(ZObject unit, int x, int y, int scatter = 0)
        {
            if (!world.SkirmishFriendlyFire || unit.DamageRadius <= 0) return true;
            scatter = Math.Max(scatter, world.HowitzerScatterRadius(unit.Type));
            int r = unit.DamageRadius + 12 + scatter;
            foreach (var friend in allies)
                if ((friend != unit || scatter > 0) && ZAiGeometry.DistanceSquared(friend, x, y) <= (long)r * r)
                    return false;
            return true;
        }

        bool AlreadyRetreating(ZObject unit, ZObject threat) =>
            unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move &&
            !unit.Waypoints[0].attackTo && unit.Waypoints[0].refId < 0 &&
            ZAiGeometry.DistanceSquared(threat, unit.Waypoints[0].x, unit.Waypoints[0].y) >
            ZAiGeometry.DistanceSquared(threat, unit.CenterX, unit.CenterY) + 1600;

        bool ProvidesFireSupport(ZObject ally, ZObject unit, ZObject threat) =>
            ally != unit && !ally.Stunned && ally.CanAttackObject(threat) &&
            (ally.AttackObject == null || ally.AttackObject == threat) && SafeShot(ally, threat);

        bool HasFireSupport(ZObject unit, ZObject threat)
        {
            foreach (var ally in allies)
                if (ProvidesFireSupport(ally, unit, threat) && ally.WithinAttackRadius(threat)) return true;
            return false;
        }

        bool TryRetreat(ZObject unit, ZObject threat, bool allowCover, bool replaceStalled = false,
            bool requireEscape = false, bool useReference = false, bool anticipate = false, bool reduceExposure = false,
            bool reloadManeuver = false, bool urgentExit = false, bool hoverEscape = false)
        {
            if (!reloadManeuver && (!hoverEscape && UnderActiveFire(unit, threat) || HasImmediateFinishingShot(unit, threat))) return false;
            bool clearFlag = level == ZBotDifficulty.Zod && world.UseAi2026MissionContinuity && !reloadManeuver &&
                IsTankThreat(threat) && !threat.WithinAttackRadius(unit) && IsClosingOn(unit, threat) &&
                unit.MoveSpeed > threat.MoveSpeed && !DecisiveDuelRole(unit) &&
                world.Flags.Exists(f => ZAiGeometry.DistanceSquared(unit, f.CenterX, f.CenterY) < 96 * 96 &&
                    (GoingToFlag(unit, f) || f.Owner == team));
            bool lastResort = !reloadManeuver && LastResortWithdrawal(unit, threat);
            if (allowCover && !reloadManeuver && !replaceStalled)
            {
                if (coveredRegroups.TryGetValue(unit, out var regroup) && regroup.Threat == threat &&
                    world.Time < regroup.Until && MaintainsDefense(unit, regroup.Post)) return true;
                if (TryMovingCoveredRegroup(unit, threat) || (anticipate || lastResort) && TryRegroupUnderThreat(unit, threat))
                    return true;
            }
            bool lethalApproach = !reloadManeuver && threat.CanAttackObject(unit) && unit.Health <= threat.Damage &&
                !unit.WithinAttackRadius(threat) && !threat.WithinAttackRadius(unit);
            int refugeX = 0, refugeY = 0;
            bool refuge = !reloadManeuver && !replaceStalled && !AlreadyRetreating(unit, threat) &&
                FindHoverRefuge(unit, threat, out refugeX, out refugeY);
            if (!refuge && !lethalApproach && !reloadManeuver && (requireEscape || level != ZBotDifficulty.Zod && !reduceExposure) &&
                !CanOpenGap(unit, threat)) return false;
            bool checkEscape = lethalApproach || lastResort || anticipate || requireEscape || level == ZBotDifficulty.Zod;
            if (!reloadManeuver && !replaceStalled && AlreadyRetreating(unit, threat) &&
                HasRetreatExit(unit, threat, unit.Waypoints[0].x, unit.Waypoints[0].y) && (!checkEscape ||
                (lastResort
                    ? LastResortEscape(unit, threat, unit.Waypoints[0].x, unit.Waypoints[0].y)
                    : CanEscapeAlong(unit, threat, unit.Waypoints[0].x, unit.Waypoints[0].y, covered: true)))) return true;

            bool checkSafety = Occasion(unit.Id, threat.Id, 24) < tuning.RetreatSafetyChance;
            bool seekCover = allowCover && AllowsTactic(Tactic.RetreatCover, unit.Id, threat.Id);

            double dx = unit.CenterX - threat.CenterX, dy = unit.CenterY - threat.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            dx /= length;
            dy /= length;
            int bestX = 0, bestY = 0;
            double best = double.NegativeInfinity;
            double leastExposure = double.PositiveInfinity;
            bool bestCanEscape = false;
            double retreatLength = reloadManeuver ? Math.Max(unit.AiTravelSpeed * HitAndRunReload(unit), unit.WidthPix) : 92;
            // Alternating threats on opposite sides can reverse every ordinary retreat.
            // Try their shared exit first, keeping the normal candidates as fallbacks.
            ZObject previous = null;
            double sharedX = 0, sharedY = 0;
            if (!reloadManeuver && !replaceStalled && TryGetActiveWithdrawal(unit, out previous) &&
                previous != threat && previous.CanAttackObject(unit) && AlreadyRetreating(unit, previous) &&
                !AlreadyRetreating(unit, threat))
            {
                double distance = Math.Max(1, ZAiGeometry.Distance(unit, previous));
                sharedX = dx + (unit.CenterX - previous.CenterX) / distance;
                sharedY = dy + (unit.CenterY - previous.CenterY) / distance;
            }
            double sharedLength = Math.Sqrt(sharedX * sharedX + sharedY * sharedY);
            const int sharedExit = -2;
            for (int turn = sharedLength > 0 && sharedLength < 1 ? sharedExit : -1; !refuge && turn <= 1; turn++)
            {
                int x = unit.CenterX + (int)((dx - dy * turn * (52d / 92)) * retreatLength);
                int y = unit.CenterY + (int)((dy + dx * turn * (52d / 92)) * retreatLength);
                if (turn == sharedExit)
                {
                    x = unit.CenterX + (int)(sharedX * retreatLength / sharedLength);
                    y = unit.CenterY + (int)(sharedY * retreatLength / sharedLength);
                    if (ZAiGeometry.DistanceSquared(previous, x, y) <= ZAiGeometry.DistanceSquared(previous, unit.CenterX, unit.CenterY) ||
                        RetreatExposure(unit, threat, x, y) > 0 ||
                        !CanEscapeAlong(unit, previous, x, y, covered: false)) continue;
                }
                if (replaceStalled && unit.Waypoints.Count != 0 && Math.Abs(unit.Waypoints[0].x - x) <= 16 &&
                    Math.Abs(unit.Waypoints[0].y - y) <= 16) continue;
                bool cover = false;
                if (seekCover)
                {
                    foreach (var ally in allies)
                        if (ProvidesFireSupport(ally, unit, threat) && ZAiGeometry.DistanceSquared(ally, x, y) <= 72L * 72 &&
                            ZAiGeometry.DistanceSquared(ally, unit.CenterX, unit.CenterY) > 100L * 100)
                        {
                            cover = true;
                            break;
                        }
                }
                if (!Reachable(unit, x, y) || !HasRetreatExit(unit, threat, x, y)) continue;
                if (reloadManeuver && !CanResumeHitAndRun(unit, threat, x, y)) continue;
                if (lastResort && !LastResortEscape(unit, threat, x, y)) continue;
                double turnTime = anticipate ? RetreatTurnTime(unit, x, y) : 0;
                bool canEscape = !checkEscape && turn != sharedExit || CanEscapeAfterTurning(unit, threat, x, y, cover, turnTime);
                if (hoverEscape && !canEscape) continue;
                if (!canEscape)
                {
                    if (turn == sharedExit || lastResort || !anticipate || bestCanEscape) continue;
                    double eta = SalvageTravel(unit, x, y, before: reloadManeuver ? double.PositiveInfinity : 8);
                    if (!double.IsFinite(eta)) continue;
                    double damage = RouteDamage(unit, x, y, eta) +
                        RouteDamage(unit, unit.CenterX, unit.CenterY, turnTime);
                    if (damage >= unit.Health * .50 && (!reduceExposure ||
                        damage >= RouteDamage(unit, unit.CenterX, unit.CenterY, eta + turnTime))) continue;
                }
                double value = ZAiGeometry.DistanceSquared(threat, x, y) / 1000d
                    - Math.Sqrt(ZAiGeometry.DistanceSquared(home, x, y)) / 28;
                if (cover) value += 25;
                if (!unit.IsRobot) value += 8 * TravelTerrain(unit, x, y);
                // Avoid sending two retreating squads into the same blast. The escape
                // and exposure checks below still take precedence over spacing.
                if (level == ZBotDifficulty.Zod && unit.IsRobot && threat.DamageRadius > 0 &&
                    !reloadManeuver && formationOf.TryGetValue(unit, out var formation))
                {
                    foreach (var partner in formation.Members)
                    {
                        if (partner == unit || !partner.IsRobot || !Alive(partner) ||
                            partner.PathMode != WpMode.Move || DetachedFromFormation(partner)) continue;
                        var partnerPost = partner.Waypoints[0];
                        if (partnerPost.refId >= 0 || ZAiGeometry.DistanceSquared(threat, partnerPost.x, partnerPost.y) <=
                            ZAiGeometry.DistanceSquared(threat, partner.CenterX, partner.CenterY)) continue;
                        double separation = Math.Sqrt(SquaredDistance(x, y, partnerPost.x, partnerPost.y));
                        if (separation < threat.DamageRadius)
                            value -= 25 * (1 - separation / threat.DamageRadius);
                    }
                }
                // The straight-line trial can rank viable routes. It cannot veto a live, covered escape.
                if (turn == 0 && !cover && useReference)
                {
                    int reference = EscapeReference(unit, threat);
                    if (reference != ZAi2026CombatTables.Missing) value += reference >= CombatReferenceBand ? 8 : -8;
                }
                double exposure = checkSafety || reduceExposure || clearFlag ? RetreatExposure(unit, threat, x, y) : 0;
                if (canEscape == bestCanEscape && (exposure > leastExposure ||
                    exposure == leastExposure && value <= best)) continue;
                bestCanEscape = canEscape;
                leastExposure = exposure;
                best = value; bestX = x; bestY = y;
                if (turn == sharedExit) break;
            }

            if (refuge)
            {
                bestX = refugeX; bestY = refugeY;
                bestCanEscape = true;
            }
            else if (best == double.NegativeInfinity) return false;
            // A short step can end inside the pursuer's range by the time it reaches the flag.
            if (!refuge && clearFlag && leastExposure == 0)
            {
                int fartherX = 2 * bestX - unit.CenterX, fartherY = 2 * bestY - unit.CenterY;
                if (Reachable(unit, fartherX, fartherY) && RetreatExposure(unit, threat, fartherX, fartherY) == 0 &&
                    HasRetreatExit(unit, threat, fartherX, fartherY) &&
                    double.IsFinite(SalvageTravel(unit, fartherX, fartherY, before: 14)))
                {
                    bestX = fartherX;
                    bestY = fartherY;
                }
            }
            var post = ZWaypoint.Move(bestX, bestY);
            // A retry of a stalled withdrawal is not a new emergency. Recheck formation commitments.
            bool escapeConfirmed = !replaceStalled && !reloadManeuver && checkEscape && (bestCanEscape ||
                clearFlag && leastExposure == 0 && Math.Sqrt(ZAiGeometry.DistanceSquared(threat, bestX, bestY)) >
                    ZAiGeometry.Distance(threat, unit) + 64) &&
                threat.CanAttackObject(unit) && !unit.WithinAttackRadius(threat) &&
                (clearFlag || unit.Health <= threat.Damage || ExposedToArmor(unit, threat) || TimeBeforeNeutralized(unit, threat) <
                    TimeToFire(unit, threat, tuning.FightHorizon)) &&
                ZAiGeometry.DistanceSquared(threat, bestX, bestY) >
                    ZAiGeometry.DistanceSquared(threat, unit.CenterX, unit.CenterY);
            bool urgent = clearFlag || replaceStalled || reduceExposure || urgentExit || escapeConfirmed;
            string reason = refuge ? "Withdraw beyond shore fire" : reduceExposure ? "Move out of approaching fire" : nameof(TryRetreat);
            if (!(reloadManeuver ? SendHitAndRunMove(unit, threat, post, "Withdraw while reloading for hit and run") :
                orders.SendWithdrawal(unit, post, urgent, reason, escapeConfirmed, threat: threat)))
                return false;
            if (reloadManeuver) activeWithdrawalMoves.Remove(unit);
            else TrackWithdrawalMove(unit, threat);
            unit.Disengage();
            foreach (var member in unit.Minions) member.Disengage();
            return true;
        }

        bool CanResumeHitAndRun(ZObject unit, ZObject threat, int x, int y)
        {
            double gap = Math.Sqrt(ZAiGeometry.DistanceSquared(threat, x, y));
            int range = unit.RangeTo(threat);
            double step = Math.Max(0, gap - range) / Math.Max(1, gap);
            int fireX = x + (int)((threat.CenterX - x) * step), fireY = y + (int)((threat.CenterY - y) * step);
            double returnTime = step == 0 ? 0 : RouteTimeFrom(unit, x, y, fireX, fireY);
            return double.IsFinite(returnTime) && !world.EngageBarrierBetween(x, y, threat.CenterX, threat.CenterY) &&
                (!unit.LosActive || world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), threat));
        }

        bool HasImmediateFinishingShot(ZObject unit, ZObject threat) =>
            IsFinishingTarget(unit, threat) && FinishingShotTime(unit, threat) <=
            Math.Min(1.5, TimeBeforeNeutralized(unit, threat));

        static bool LastResortWithdrawal(ZObject unit, ZObject threat) =>
            threat.CanAttackObject(unit) && ZAiGeometry.Distance(unit, threat) <= threat.RangeTo(unit) * 1.20;

        bool HasRetreatExit(ZObject unit, ZObject threat, int x, int y)
        {
            double dx = x - threat.CenterX, dy = y - threat.CenterY;
            double gap = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            for (int side = -1; side <= 1; side++)
            {
                int forward = side == 0 ? 96 : 44;
                int nextX = x + (int)((dx * forward - dy * side * 84) / gap);
                int nextY = y + (int)((dy * forward + dx * side * 84) / gap);
                if (!MovesAway(TimedRouteFrom(unit, x, y, nextX, nextY)))
                    continue;
                for (int bend = -1; bend <= 1; bend++)
                {
                    int onward = bend == 0 ? 80 : 28;
                    int exitX = nextX + (int)((dx * onward - dy * bend * 94) / gap);
                    int exitY = nextY + (int)((dy * onward + dx * bend * 94) / gap);
                    if (MovesAway(TimedRouteFrom(unit, nextX, nextY, exitX, exitY))) return true;
                }
            }
            return false;

            bool MovesAway(List<(int X, int Y, double Time)> route)
            {
                if (route == null) return false;
                for (int i = 1; i < route.Count; i++)
                {
                    var from = route[i - 1];
                    var to = route[i];
                    double along = (double)(from.X - threat.CenterX) * (to.X - from.X) +
                        (double)(from.Y - threat.CenterY) * (to.Y - from.Y);
                    if (along < 0) return false;
                }
                return true;
            }
        }

        bool LastResortEscape(ZObject unit, ZObject threat, int x, int y)
        {
            double turn = RetreatTurnTime(unit, x, y);
            if (!CanEscapeAfterTurning(unit, threat, x, y, covered: false, turn)) return false;
            double dx = unit.CenterX - threat.CenterX, dy = unit.CenterY - threat.CenterY;
            double lx = x - unit.CenterX, ly = y - unit.CenterY;
            double leg = Math.Sqrt(lx * lx + ly * ly);
            bool referenceLine = lx * dx + ly * dy > 0 && Math.Abs(dx * ly - dy * lx) <=
                Math.Sqrt(dx * dx + dy * dy) * leg * .15 && Math.Abs(leg - 92) <= 16;
            if (referenceLine)
            {
                int band = EscapeReference(unit, threat);
                if (band != ZAi2026CombatTables.Missing) return band >= 7;
            }
            double travel = SalvageTravel(unit, x, y, before: 12);
            if (!double.IsFinite(travel)) return false;
            double damage = RouteDamage(unit, x, y, travel) + RouteDamage(unit, unit.CenterX, unit.CenterY, turn)
                + IncomingEscapeBlast(world.PendingMissiles, unit, x, y, travel + turn)
                + IncomingEscapeBlast(world.QueuedMissiles, unit, x, y, travel + turn);
            // Do not charge a hypothetical lethal volley to a wounded squad when the pursuer
            // cannot catch it after the turn and the entire escape predicts zero damage.
            bool safeScreen = level == ZBotDifficulty.Zod && unit.IsRobot && unit.Health < unit.MaxHealth &&
                LethalContact(unit, threat);
            if ((threat.Kind == ZKind.Cannon || safeScreen) && !threat.WithinAttackRadius(unit) && damage == 0 &&
                ZAiGeometry.DistanceSquared(threat, x, y) > ZAiGeometry.DistanceSquared(threat, unit.CenterX, unit.CenterY))
                return true;
            // A route outside the reference grid's conditions uses live damage and timing.
            double burst = ZAiCombat.Firepower(threat) * Math.Max(.25, threat.AttackSpeed);
            return damage * 1.30 + burst < unit.Health;
        }

        bool CanRallyBeforePursuer(ZObject unit, ZObject threat, ZObject anchor, int x, int y, double arrival)
        {
            if (!HasRetreatExit(unit, threat, x, y) || RouteDamage(unit, x, y, arrival) +
                IncomingEscapeBlast(world.PendingMissiles, unit, x, y, arrival) +
                IncomingEscapeBlast(world.QueuedMissiles, unit, x, y, arrival) >= unit.Health * .7) return false;
            double pursuit = SalvageTravel(threat, x, y);
            double gap = Math.Sqrt(ZAiGeometry.DistanceSquared(threat, x, y));
            double closes = pursuit * Math.Max(0, 1 - threat.RangeTo(unit) / Math.Max(1, gap));
            return arrival + .75 < closes && anchor.CanAttackObject(threat) &&
                !world.EngageBarrierBetween(anchor.CenterX, anchor.CenterY, x, y);
        }

        bool FightInsteadOfFleeing(ZObject unit, ZObject threat)
        {
            if (!unit.CanAttack()) return false;
            withdrawals.Remove(unit.Id);
            if (TryHitAndRun(unit)) return true;
            return unit.CanAttackObject(threat) && SafeShot(unit, threat) &&
                StandAndFight(unit, threat, urgent: true);
        }

        static double RetreatTurnTime(ZObject unit, int x, int y)
        {
            double halfTurn = HalfTurnTime(unit);
            if (!unit.IsMoving && !unit.BehaviorHeadingSet) return halfTurn + TurnSafetyMargin;
            double dx = x - unit.CenterX, dy = y - unit.CenterY;
            double facing = unit.BehaviorHeadingSet ? unit.BehaviorHeading : Math.Atan2(unit.Dy, unit.Dx);
            return Math.Acos(Math.Cos(Math.Atan2(dy, dx) - facing)) * (halfTurn / Math.PI) + TurnSafetyMargin;
        }

        static double HalfTurnTime(ZObject unit)
        {
            if (unit.Behavior is not ZBehaviorValues movement || !movement.On(ZBehaviorKey.Enabled)) return 1.5;
            if (movement.On(ZBehaviorKey.Lateral) && !movement.On(ZBehaviorKey.TurnFirst)) return 0;
            double rate = movement[ZBehaviorKey.TurnRate];
            if (rate <= 0) return 0;
            double acceleration = movement[ZBehaviorKey.TurnAcceleration];
            if (acceleration <= 0) return 180 / rate;
            double accelerationAngle = rate * rate / (2 * acceleration);
            return accelerationAngle >= 180 ? Math.Sqrt(360 / acceleration) : 180 / rate + rate / (2 * acceleration);
        }

        bool CanEscapeAlong(ZObject unit, ZObject threat, int x, int y, bool covered) =>
            CanEscapeAfterTurning(unit, threat, x, y, covered, 0);

        bool CanEscapeAfterTurning(ZObject unit, ZObject threat, int x, int y, bool covered, double turnTime)
        {
            if (!HasRetreatExit(unit, threat, x, y)) return false;
            double eta = SalvageTravel(unit, x, y);
            if (double.IsInfinity(eta)) return false;
            double damageBudget = unit.Health * .85;
            double routeDamage = RouteDamage(unit, x, y, eta) +
                (turnTime > 0 ? RouteDamage(unit, unit.CenterX, unit.CenterY, turnTime) : 0);
            eta += turnTime;
            if (routeDamage >= damageBudget || level == ZBotDifficulty.Zod &&
                routeDamage + IncomingEscapeBlast(world.PendingMissiles, unit, x, y, eta) +
                IncomingEscapeBlast(world.QueuedMissiles, unit, x, y, eta) >= damageBudget) return false;
            if (!threat.CanMove || threat.Stunned) return true;
            double pursuerEta = SalvageTravel(threat, x, y);
            if (double.IsInfinity(pursuerEta)) return true;
            double destinationGap = Math.Sqrt(ZAiGeometry.DistanceSquared(threat, x, y));
            double projectedGap = destinationGap * Math.Max(0, 1 - (eta + .75) / Math.Max(.01, pursuerEta));
            double safeGap = Math.Min(threat.RangeTo(unit) + 12, ZAiGeometry.Distance(threat, unit) + 12);
            if (projectedGap >= safeGap) return true;
            if (!covered) return false;
            double deadline = Math.Min(eta, TimeBeforeNeutralized(unit, threat));
            double damage = 0;
            foreach (var ally in allies)
            {
                if (!ProvidesFireSupport(ally, unit, threat) || !ally.WithinAttackRadius(threat)) continue;
                double shot = ally.AiWeaponWait + (ally.DamageIsMissile ?
                    ZAiGeometry.Distance(ally, threat) / Math.Max(1, ally.MissileSpeed) : 0);
                damage += ReliefDamage(ally, threat, shot, ExpectedCombatFirepower(ally, threat), deadline);
                if (damage >= threat.Health * SupportDamageMargin) return true;
            }
            return false;
        }

        double IncomingEscapeBlast(IReadOnlyList<ZMissile> shots, ZObject unit, int x, int y, double eta)
        {
            double damage = 0;
            foreach (var shot in shots)
            {
                double time = shot.explodeTime - world.Time;
                if (time < 0 || time > eta || shot.radius <= 0 || shot.onlyId >= 0 && shot.onlyId != unit.Id ||
                    !world.SkirmishFriendlyFire && shot.team != Team.Neutral && world.AreAllied(team, shot.team)) continue;
                double progress = time / eta;
                double dx = unit.CenterX + progress * (x - unit.CenterX) - shot.x;
                double dy = unit.CenterY + progress * (y - unit.CenterY) - shot.y;
                double distanceSquared = dx * dx + dy * dy;
                if (distanceSquared < (double)shot.radius * shot.radius)
                    damage += shot.damage * (1 - Math.Sqrt(distanceSquared) / shot.radius);
            }
            return damage;
        }

        double RetreatExposure(ZObject unit, ZObject pursuer, int x, int y)
        {
            double dx = x - unit.CenterX, dy = y - unit.CenterY;
            double lengthSquared = dx * dx + dy * dy;
            double exposure = 0;
            foreach (var enemy in enemies)
            {
                if (enemy == pursuer || !enemy.CanAttackObject(unit) || !enemy.CanAttack()) continue;
                double ex = enemy.CenterX - unit.CenterX, ey = enemy.CenterY - unit.CenterY;
                double range = enemy.RangeTo(unit), start = ex * ex + ey * ey;
                if (range <= 0) continue;
                double t = Math.Clamp((ex * dx + ey * dy) / Math.Max(1, lengthSquared), 0, 1);
                double sx = ex - t * dx, sy = ey - t * dy;
                double closest = sx * sx + sy * sy;
                // Already exposed units can still take an exit that increases separation.
                double addedDepth = Math.Min(range, Math.Sqrt(start)) - Math.Min(range, Math.Sqrt(closest));
                if (addedDepth > 0) exposure += addedDepth * Math.Max(1, ZAiCombat.Power(enemy));
            }
            return exposure;
        }

        enum ObjectivePriority { Ordinary, Building, Factory, Radar, ContestedFlag, SafeFlag }

        ZObject PickObjective(ZObject unit, out WpMode mode, bool nearbyBuildingsOnly = false)
        {
            mode = WpMode.None;
            ZObject best = null;
            double bestScore = 0;
            int bestTerritory = int.MaxValue;
            var bestPriority = ObjectivePriority.Ordinary;
            int currentZone = world.GetZoneIndex(unit.CenterX, unit.CenterY);
            var driverThreat = RecentDriverThreat(unit);
            foreach (var target in objectives)
            {
                if (nearbyBuildingsOnly && (!IsTerritorialBuilding(target) ||
                    !AreAdjacentTerritories(currentZone, target.ZoneIndex))) continue;
                if (target == sortieCannon || IsEnemyDedicatedOpeningFlag(target) ||
                    InitialRush && pendingRouteStops.Contains(target.Id) ||
                    InWithdrawalArea(unit, target.CenterX, target.CenterY)) continue;
                assigned.TryGetValue(target.Id, out int commitments);
                if (commitments > 0 && (target.Type == "flag" || target.Type == "grenades" || target.CanBeEntered() || target.Type == "repair")) continue;
                int territory = level == ZBotDifficulty.Zod && AfterOpening ? 0 : TerritorySteps(unit, target);
                if (territory > bestTerritory) continue;
                int x = target.CenterX, y = target.CenterY;
                double eta = double.PositiveInfinity, pressure = 0;
                double value;
                var priority = ObjectivePriority.Ordinary;
                WpMode option;
                if (target.Type == "flag" && !world.AreAllied(team, target.Owner) && world.CanCaptureFlag(team, target))
                {
                    if (!ReviewFlagCandidate(unit, target)) continue;
                    if (territory == bestTerritory && (!AfterOpening || bestPriority == ObjectivePriority.SafeFlag))
                    {
                        double minimum = OptimisticFlagTime(unit, target, NaturalRushSpeed(unit));
                        double benefit = level == ZBotDifficulty.Noob ? 5 :
                            AfterOpening ? CaptureObjectiveValue(target, minimum) : FlagImportance(target);
                        if ((64 + benefit + (unit.Type == "jeep" ? 10 : 0)) / (1 + minimum / 7) <= bestScore) continue;
                    }
                    if (!CanReachTerritory(unit, target, x, y, out eta) ||
                        !CanCompleteFlagRun(unit, target, eta) ||
                        (driverThreat != null && ReturnsThroughDriverFire(unit, target, driverThreat))) continue;
                    if (AfterOpening) priority = CanTakeFlagAndExit(unit, target, eta, out _)
                        ? ObjectivePriority.SafeFlag : ObjectivePriority.ContestedFlag;
                    option = WpMode.Move;
                    value = 64;
                    if (level > ZBotDifficulty.Noob)
                    {
                        double territoryWeight = level switch
                        {
                            ZBotDifficulty.Alright => .65,
                            _ => 1
                        };
                        double capture = Math.Max(eta, world.FlagChangedAt(target) + world.FlagHoldSec - world.Time);
                        value += (AfterOpening ? CaptureObjectiveValue(target, capture) : FlagImportance(target)) * territoryWeight;
                    }
                    else if (world.Time < 90 && eta <= 160 / RushSpeed(unit))
                        value += 5;
                    if (unit.Type == "jeep") value += 10;
                }
                else if (unit.IsRobot && !unit.NoAutoEnter && (target.CanBeEntered() || target.Owner == team && NeedsPassengers(target, unit)))
                {
                    if (target.Type == "crane" || contestedSalvage.Contains(target.Id) ||
                        Occasion(target.Id, 0, 4) < tuning.MissVehicle) continue;
                    option = WpMode.Enter;
                    value = target.Type == "apc" && target.Owner == team ? 52 : 79;
                }
                else if (target.Type == "grenades" && unit.CanPickupGrenades())
                {
                    if (unit.PathUnreachable(target) || Occasion(target.Id, 0, 5) < tuning.MissGrenades) continue;
                    if (!AssessTerritorialRoute(unit, target, x, y, out eta, out pressure) || eta > 340 / RushSpeed(unit) ||
                        ExposedCrateOnLeg(unit, x, y, eta + 3) != null && !ValuableGrenadeRush(unit, target)) continue;
                    option = WpMode.PickupGrenades;
                    value = 67;
                }
                else if (target.Type == "repair" && unit.CanBeRepaired() && !target.RepairingUnit && target.CanRepairUnit(team) &&
                    level > ZBotDifficulty.Noob && DangerousFor(target) == null && SafeRepairApproach(unit, target) &&
                    unit.Health < unit.MaxHealth * (level == ZBotDifficulty.Alright ? .62 : .72))
                {
                    option = WpMode.UnitRepair;
                    if (!target.GetRepairEntrance(out x, out y)) continue;
                    value = 190 * (1 - (double)unit.Health / unit.MaxHealth);
                }
                else if (unit.Type == "crane" && target.IsBridge && target.Destroyed &&
                    AllowsTactic(Tactic.RepairBridge, unit.Id, target.Id) && (AfterOpening
                        ? CanSafelyReopenBridge(unit, target, out _)
                        : target.CanBeRepairedByCrane(team) && DangerousFor(target) == null && SafeRepairApproach(unit, target)))
                {
                    option = WpMode.CraneRepair;
                    if (!target.GetCraneEntrance(out x, out y, out _, out _)) continue;
                    value = 55;
                    if (level >= ZBotDifficulty.Skilled)
                        value += Math.Clamp(CrossingBalance(target) * .2, -35, 18);
                    foreach (var ally in allies)
                        if (ally != unit && ally.CanMove && ZAiGeometry.DistanceSquared(ally, target.CenterX, target.CenterY) <= 180L * 180)
                        { value += 15; break; }
                }
                else if ((AfterOpening ? IsTerritorialBuilding(target) && AreAdjacentTerritories(currentZone, target.ZoneIndex) :
                        target.IsProducer && !target.IsFort && AllowsTactic(Tactic.RaidFactory, unit.Id, target.Id) &&
                        unit.AttackRadius >= 175 && DangerousFor(target) == null) &&
                    unit.CanAttackObject(target) &&
                    !world.AreAllied(team, target.Owner) && target.Owner != Team.Neutral && SafeShot(unit, target) &&
                    CanBombardSafely(unit, target, out x, out y))
                {
                    option = WpMode.Attack;
                    if (AfterOpening)
                    {
                        priority = target.Type == "radar" ? ObjectivePriority.Radar :
                            target.IsProducer ? ObjectivePriority.Factory : ObjectivePriority.Building;
                    }
                    value = 42;
                }
                else continue;
                if (territory == bestTerritory && (priority < bestPriority ||
                    priority == bestPriority && value / (1 + (double.IsFinite(eta) ? eta : 0) / 7) <= bestScore)) continue;
                if ((!double.IsFinite(eta) || target.Type == "flag") &&
                    !AssessTerritorialRoute(unit, target, x, y, out eta, out pressure)) continue;
                value /= (1 + eta / 7) * (1 + pressure);
                if (territory == bestTerritory && (priority < bestPriority || priority == bestPriority && value <= bestScore)) continue;
                best = target; mode = option; bestScore = value; bestPriority = priority; bestTerritory = territory;
            }
            return best;
        }

        bool NeedsPassengers(ZObject target, ZObject unit) => target.Type == "apc" &&
            (unit.Type == "sniper" || unit.Type == "pyro" || unit.Type == "laser") && target.CanTakePassengers(unit) &&
            ZAiGeometry.DistanceSquared(target, unit.CenterX, unit.CenterY) <= 280L * 280 &&
            AllowsTactic(Tactic.UseApc, unit.Id, target.Id);

        bool SafeRepairApproach(ZObject unit, ZObject site) =>
            Occasion(unit.Id, site.Id, 25) >= tuning.RetreatSafetyChance ||
            RetreatExposure(unit, null, site.CenterX, site.CenterY) <= 0 &&
            (level != ZBotDifficulty.Zod || !PursuitMakesRepairUnsafe(unit, site, out _));

        bool PursuitMakesRepairUnsafe(ZObject unit, ZObject station, out ZObject pursuer)
        {
            pursuer = null;
            if (world.Time - unit.LastEnemyHit > 4 || !station.GetRepairEntrance(out int x, out int y)) return false;
            double highestFirepower = 0;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                int reach = enemy.RangeTo(unit) + 32;
                if (ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY) > (long)reach * reach) continue;
                bool engaged = enemy.AttackObject == unit || enemy.AttackObject?.Leader == unit;
                if (!engaged && !sight.HasLimitedInformation && enemy.Waypoints.Count != 0)
                {
                    var order = enemy.Waypoints[0];
                    engaged = (order.mode is WpMode.Attack or WpMode.Agro) && order.refId == unit.Id;
                }
                if (!engaged) continue;
                double firepower = ExpectedCombatFirepower(enemy, unit);
                if (firepower <= highestFirepower) continue;
                highestFirepower = firepower;
                pursuer = enemy;
            }
            if (pursuer == null) return false;
            double arrival = SalvageTravel(unit, x, y);
            double deadline = TimeBeforeNeutralized(unit, pursuer);
            if (arrival + SupportSafetyMargin(arrival) < deadline) return false;
            return !CanEscapeAlong(unit, pursuer, x, y, covered: true);
        }

        ZObject DangerousFor(ZObject position)
        {
            foreach (var enemy in enemies)
                if (enemy.IsUnit && enemy.CanAttack() &&
                    ZAiGeometry.DistanceSquared(enemy, position.CenterX, position.CenterY) <= 240L * 240) return enemy;
            return null;
        }

        bool TryBridge(ZObject unit)
        {
            if (!unit.CanAttack() || unit.Damage <= 0) return false;
            foreach (var bridge in objectives)
            {
                if (!bridge.IsBridge || bridge.Destroyed || !unit.WithinAttackRadius(bridge) ||
                    !unit.CanAttackObject(bridge) || !SafeShot(unit, bridge)) continue;
                int enemyOn = 0;
                foreach (var e in enemies) if (e.IsMobile && e.IntersectsObject(bridge)) enemyOn++;
                bool friendlyOn = false;
                foreach (var ally in allies)
                    if (ally.IsMobile && ally.IntersectsObject(bridge)) { friendlyOn = true; break; }
                if (friendlyOn || !AllowsTactic(Tactic.BridgeAmbush, unit.Id, bridge.Id)) continue;
                if (enemyOn > 0 && bridge.Health <= unit.Damage)
                    return Issue(unit, bridge, WpMode.Attack);
                if (enemyOn == 0 && level == ZBotDifficulty.Zod && bridge.Health <= unit.Damage &&
                    homeThreatened && CrossingBalance(bridge) < -50 &&
                    ZAiGeometry.DistanceSquared(home, bridge.CenterX, bridge.CenterY) < 400L * 400)
                    return Issue(unit, bridge, WpMode.Attack, reason: "Cut threatened home crossing");
                if (enemyOn == 0 && TryPrepareBridge(unit, bridge)) return true;
            }
            return false;
        }

        double CrossingBalance(ZObject bridge)
        {
            double value = 0;
            int Side(ZObject unit) => bridge.Type == "bridge_horz"
                ? Math.Sign(unit.CenterX - bridge.CenterX) : Math.Sign(unit.CenterY - bridge.CenterY);
            int homeSide = Side(home);
            foreach (var ally in allies)
                if (ally.IsMobile && ZAiGeometry.DistanceSquared(ally, bridge.CenterX, bridge.CenterY) < 280L * 280)
                    value += ZAiCombat.Power(ally) * (Side(ally) == homeSide ? .65 : 1.1);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile || Side(enemy) == homeSide ||
                    ZAiGeometry.DistanceSquared(enemy, bridge.CenterX, bridge.CenterY) >= 300L * 300 ||
                    !contacts.TryGetValue(enemy.Id, out var contact)) continue;
                double closing = contact.Vx * (bridge.CenterX - contact.X) + contact.Vy * (bridge.CenterY - contact.Y);
                if (closing > 0) value -= ZAiCombat.Power(enemy);
            }
            return value;
        }

        readonly List<(double Arrival, double Power, int Actors)> crossingForce = new();

        bool CanSafelyReopenBridge(ZObject crane, ZObject bridge, out double approach)
        {
            approach = double.PositiveInfinity;
            if (!bridge.Destroyed || !bridge.CanBeRepairedByCrane(team) ||
                !bridge.GetCraneEntrance(out int x1, out int y1, out int x2, out int y2) ||
                !crane.TryGetCraneWorkEntrance(bridge, out int workX, out int workY)) return false;
            approach = SalvageTravel(crane, workX, workY, boarding: true);
            if (!double.IsFinite(approach)) return false;

            bool atBank = crane.CraneLandEndOn(bridge) && crane.CraneLandEndDry(bridge, workX, workY);
            double work = crane.CraneBridgeRoundTrip(bridge, workX, workY);
            if (atBank) work = Math.Clamp(work, ZWorld.CraneFixSeconds, ZWorld.CraneLandEndMaxSeconds);
            double opened = approach + work;
            double margin = opened + 3;
            if (RouteDamage(crane, workX, workY, approach) > 0) return false;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(crane)) continue;
                if (TimeToThreatenPosition(enemy, crane, workX, workY, margin) <= margin || !atBank &&
                    TimeToThreatenPosition(enemy, crane, bridge.CenterX, bridge.CenterY, margin) <= margin)
                    return false;
            }

            double deadline = opened + 60;
            return StrongerCrossingForce(x1, y1, x2, y2) || StrongerCrossingForce(x2, y2, x1, y1);

            bool StrongerCrossingForce(int nearX, int nearY, int farX, int farY)
            {
                crossingForce.Clear();
                int exitX = farX + 48 * Math.Sign(farX - nearX);
                int exitY = farY + 48 * Math.Sign(farY - nearY);
                if (exitX < 0 || exitY < 0 || exitX >= world.Map.WidthPix || exitY >= world.Map.HeightPix) return false;
                foreach (var ally in allies)
                {
                    if (!ally.IsMobile || ally.IsMinion || ally.Stunned || !ally.CanAttack() ||
                        ally.AttackObject != null || HasMissionOtherThanCombat(ally)) continue;
                    double eta = SalvageTravel(ally, nearX, nearY, before: deadline);
                    if (!double.IsFinite(eta)) continue;
                    double alreadyAcross = SalvageTravel(ally, exitX, exitY, before: deadline);
                    using var repaired = world.Path.PreviewRepairedBridge(bridge);
                    var crossing = TimedRouteFrom(ally, nearX, nearY, exitX, exitY);
                    if (crossing == null || !UsesDeck(crossing)) continue;
                    double crossTime = crossing[crossing.Count - 1].Time;
                    double across = Math.Max(opened, eta) + crossTime;
                    if (across > deadline || alreadyAcross <= across + 3) continue;
                    if (ally.Waypoints.Count != 0 && !double.IsFinite(RouteTimeFrom(ally, exitX, exitY,
                        ally.Waypoints[0].x, ally.Waypoints[0].y))) continue;
                    double strength = ZAiCombat.Power(ally);
                    int actors = 1;
                    foreach (var member in ally.Minions)
                        if (Alive(member) && !member.Stunned && member.CanAttack() &&
                            ZAiGeometry.DistanceSquared(member, ally.CenterX, ally.CenterY) <= 64L * 64)
                        {
                            strength += ZAiCombat.Power(member);
                            actors++;
                        }
                    crossingForce.Add((across, strength, actors));
                }
                if (crossingForce.Count == 0) return false;
                crossingForce.Sort((a, b) => a.Arrival.CompareTo(b.Arrival));
                double opposing = 0;
                double firstAcross = crossingForce[0].Arrival;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsUnit || enemy.IsMinion || enemy.Stunned || !enemy.CanAttack()) continue;
                    if (TimeToThreatenPosition(enemy, crane, farX, farY, deadline) <= deadline ||
                        TimeToThreatenPosition(enemy, crane, exitX, exitY, deadline) <= deadline ||
                        enemy.IsMobile && SalvageTravel(enemy, nearX, nearY, before: firstAcross) <= firstAcross)
                    {
                        opposing += ZAiCombat.Power(enemy);
                        foreach (var member in enemy.Minions)
                            if (Alive(member) && !member.Stunned && member.CanAttack())
                                opposing += ZAiCombat.Power(member);
                    }
                }
                double power = 0;
                int actorsInWindow = 0, next = 0;
                foreach (var first in crossingForce)
                {
                    while (next < crossingForce.Count && crossingForce[next].Arrival <= first.Arrival + 8)
                    {
                        power += crossingForce[next].Power;
                        actorsInWindow += crossingForce[next].Actors;
                        next++;
                    }
                    if (actorsInWindow >= 2 && power > opposing * 1.25) return true;
                    power -= first.Power;
                    actorsInWindow -= first.Actors;
                }
                return false;
            }

            bool UsesDeck(List<(int X, int Y, double Time)> route)
            {
                for (int i = 1; i < route.Count; i++)
                    if (CrossesBridgeDeck(bridge, route[i - 1].X, route[i - 1].Y, route[i].X, route[i].Y)) return true;
                return false;
            }
        }
    }

    public sealed partial class ZObject
    {
        internal double AiFormationSpeedLimit = double.PositiveInfinity;
        internal double AiTravelSpeed => Math.Min(UncoordinatedAiTravelSpeed, AiFormationSpeedLimit);

        internal double UncoordinatedAiTravelSpeed
        {
            get
            {
                if (!CanMove) return 0;
                double speed = IsHovercraft && World.UseAi2026Hovercraft ? MoveSpeed * ChassisPace(World.Map) * DamagedSpeed() : BehaviorBaseMoveSpeed;
                double x = speed, y = 0;
                CripplingCommand(ref x, ref y);
                return x;
            }
        }

        internal (int Target, double ReloadUntil) AiLastVolley;
        internal bool AiWeaponReloading => World.Time < nextDamageTime;
        internal double AiWeaponWait => Math.Max(0, nextDamageTime - World.Time);
        internal double AiReloadUntil => nextDamageTime;
    }
}

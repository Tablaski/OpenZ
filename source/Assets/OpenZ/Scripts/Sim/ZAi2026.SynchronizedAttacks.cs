using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public sealed partial class ZBot
    {
        internal bool FinishingVolleyCrossing(ZObject lead) => modern != null && modern.FinishingVolleyCrossing(lead);
    }

    internal sealed partial class ZAi2026
    {
        double GroupAttackHorizon => level == ZBotDifficulty.Zod ? ZAiOrders.SynchronizedAttackSeconds : 8;
        const double InterceptionWaitLimit = 3;
        const double GroupForecastStep = .2;
        double[] groupImpacts = Array.Empty<double>();

        sealed class SynchronizedAttack
        {
            internal string ReportId;
            internal ZObject Target;
            internal ZObject Fort;
            internal bool OpeningInterception;
            internal bool FormationOpportunity;
            internal NearbyFormation Formation;
            internal bool FormationVolleyStarted;
            internal bool MobileScreen, ScreenDrewFire;
            internal bool DirectVolley;
            internal bool Interception => Fort != null || OpeningInterception || FormationOpportunity;
            internal double Deadline = double.PositiveInfinity;
            internal readonly List<AttackLane> Lanes = new(MaxGroupUnits);
            internal double StartedAt;
            internal int TargetX, TargetY, GoalX, GoalY;
            internal double TargetArrival;
            internal List<(int X, int Y, double Time)> HostileRoute;
            // Each pursuit tries multiple screens against the same target path and shooter positions.
            internal Dictionary<(ZObject Unit, int X, int Y), AttackLane> PursuitLanes;

            internal (int X, int Y) EnemyAt(double time)
            {
                if (HostileRoute == null || time >= TargetArrival) return (TargetX, TargetY);
                int segment = 0;
                return SampleObjectiveRoute(HostileRoute, time, ref segment);
            }
        }

        sealed class AttackLane
        {
            internal ZObject Unit;
            internal readonly List<(double Time, int X, int Y)> Route = new(5);
            internal double Entry, Ready, Delay;
            internal bool ExposedAtStart, Started, Released, Independent, Screen;
            internal ZWaypoint? Assembly;

            internal (double X, double Y) Position(double time)
            {
                time -= Delay;
                for (int i = 1; i < Route.Count; i++)
                {
                    var end = Route[i];
                    if (end.Time < time) continue;
                    var start = Route[i - 1];
                    double fraction = Math.Clamp((time - start.Time) / Math.Max(.001, end.Time - start.Time), 0, 1);
                    return (start.X + (end.X - start.X) * fraction, start.Y + (end.Y - start.Y) * fraction);
                }
                return (Route[Route.Count - 1].X, Route[Route.Count - 1].Y);
            }

            internal ZWaypoint Post => ZWaypoint.Move(Route[Route.Count - 1].X, Route[Route.Count - 1].Y);
        }

        readonly List<SynchronizedAttack> synchronizedAttacks = new(2);
        readonly List<(ZObject Unit, double Score)> attackCandidates = new(8);
        readonly List<(ZObject Unit, double Value)> attackTargets = new(12);
        double nextSynchronizedAttack;

        // Replacement cost and intact weapon capability remain relevant even on a damaged hull.
        double EnemyCombatValue(ZObject unit)
        {
            double cost = world.S.Unit(unit.Type)?.build_time ?? 1;
            return Math.Max(1, cost) * (1 + ZAiCombat.Firepower(unit) / 30) * (1 + unit.AttackRadius / 300d);
        }

        bool IndependentGroupFire(ZObject unit, ZObject target) =>
            hitAndRunAssignments.TryGetValue(unit.Id, out var hnr) && hnr.Target == target.Id && !hnr.Withdrawing &&
            unit.WithinAttackRadius(target) && SafeShot(unit, target);

        internal bool FinishingVolleyCrossing(ZObject lead)
        {
            foreach (var attack in synchronizedAttacks)
                if (attack.DirectVolley && Alive(attack.Target) && EngagingGroupTarget(lead, attack.Target))
                    foreach (var lane in attack.Lanes)
                        if (lane.Unit == lead && lane.Started && !lane.Released)
                        {
                            return (lead.IsMoving || lead.WithinAttackRadius(attack.Target)) &&
                                !world.ColdWetTile(lane.Post.x >> 4, lane.Post.y >> 4);
                        }
            return false;
        }

        double nextProductionGunReview;

        void ReviewProductionGuns()
        {
            // Preserve a direct assault before transit and local combat can assign conflicting orders.
            foreach (var volley in synchronizedAttacks)
                if (volley.DirectVolley && Alive(volley.Target) && enemies.Contains(volley.Target))
                    foreach (var lane in volley.Lanes)
                        if (lane.Started && Alive(lane.Unit) && EngagingGroupTarget(lane.Unit, volley.Target))
                            orders.Reserve(lane.Unit.Id);
            if (world.Time < nextProductionGunReview || AllFlagsControlled || sight.HasLimitedInformation) return;
            nextProductionGunReview = world.Time + 1;
            foreach (var gun in enemies)
            {
                if (gun.Kind != ZKind.Cannon || !gun.CanAttack() || ProductionFlagUnderGun(gun) == null ||
                    synchronizedAttacks.Exists(a => a.Target == gun)) continue;
                int nearby = 0;
                foreach (var u in units)
                    if (u.IsRobot && CanJoinSynchronizedAttack(u, gun) &&
                        GroupApproachEstimate(u, gun, GroupAttackHorizon) < GroupAttackHorizon && ++nearby == 2) break;
                if (nearby < 2) continue;
                int previews = int.MaxValue;
                if (!TryDirectProductionVolley(gun)) TrySynchronizedAttack(gun, ref previews);
            }
        }

        // Use the attack route itself when a squad can shoot on the approach.
        bool TryDirectProductionVolley(ZObject gun)
        {
            var attack = new SynchronizedAttack { Target = gun, StartedAt = world.Time,
                TargetX = gun.CenterX, TargetY = gun.CenterY, DirectVolley = true };
            var volley = new ZWaypoint { mode = WpMode.Attack, refId = gun.Id, x = gun.CenterX, y = gun.CenterY, attackTo = true };
            foreach (var unit in units)
            {
                if (!unit.IsRobot || hitAndRunAssignments.ContainsKey(unit.Id) || !CanJoinSynchronizedAttack(unit, gun) ||
                    world.ColdSwimLive && (unit.ColdTicks >= OzColdSwim.RetreatTicks ||
                        unit.Minions.Exists(m => Alive(m) && m.ColdTicks >= OzColdSwim.RetreatTicks)) ||
                    ZAiGeometry.Distance(unit, gun) > gun.RangeTo(unit) + 128 ||
                    enemies.Exists(e => IsTankThreat(e) && e.CanAttackObject(unit) && IsClosingOn(unit, e) &&
                        ZAiGeometry.Distance(e, unit) <= e.RangeTo(unit) + ContactLeadDistance(unit, e)) ||
                    !orders.CanSendWaypoint(unit, volley, "Clear a defended production flag", urgent: true)) continue;
                var route = ObjectiveRoute(unit, gun.CenterX, gun.CenterY, boarding: true);
                if (route == null || route.Count == 0) continue;
                var lane = new AttackLane { Unit = unit, ExposedAtStart = gun.WithinAttackRadius(unit) };
                foreach (var p in route) lane.Route.Add((p.Time,p.X,p.Y));
                double range = unit.RangeTo(gun);
                for (double t = 0; t <= GroupAttackHorizon; t += GroupForecastStep)
                {
                    var p = lane.Position(t);
                    int x = (int)p.X, y = (int)p.Y;
                    if (world.ColdSwimLive && world.ColdWetTile(x >> 4, y >> 4) ||
                        ZAiGeometry.DistanceSquared(gun, x, y) > range * range ||
                        world.EngageBarrierBetween(x, y, gun.CenterX, gun.CenterY) ||
                        unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), gun)) continue;
                    lane.Route.RemoveAll(point => point.Time >= t);
                    lane.Route.Add((t,x,y));
                    lane.Ready = t + tuning.Tactics;
                    lane.Entry = FirstExposure(attack, lane);
                    // A nearby tank can cover the battery before the squads arrive, even while busy elsewhere.
                    if (!enemies.Exists(e => IsTankThreat(e) && !e.Stunned && e.CanAttackObject(unit) &&
                        ZAiGeometry.Distance(e, gun) <= e.RangeTo(unit) + e.AiTravelSpeed * SupportHorizon) &&
                        ExposedCrateOnLeg(unit, x, y, t) == null && !OpportunityRouteDrawsOtherFire(attack, lane))
                        attack.Lanes.Add(lane);
                    break;
                }
                if (attack.Lanes.Count == MaxGroupUnits) break;
            }
            // With only two squads, prefer spaced lanes unless cold water can interrupt the approach.
            if (attack.Lanes.Count < (world.ColdSwimLive ? 2 : 3) || !ForecastSynchronizedAttack(attack)) return false;
            if (!ContinueSynchronizedAttack(attack))
            {
                CancelSynchronizedAttack(attack);
                return false;
            }
            attack.ReportId = world.AllocateAiDecisionGroupId();
            synchronizedAttacks.Add(attack);
            return true;
        }

        // A gun covering a capturable factory can be a better target than the factory itself.
        // Offer nearby squads to the existing lane and damage forecast before committing them.
        bool CanClearProductionGun(ZObject unit, ZObject gun, ZObject engaged)
        {
            if (level != ZBotDifficulty.Zod || gun.Kind != ZKind.Cannon || !unit.IsRobot || sight.HasLimitedInformation ||
                !AfterOpening || HasCommittedFormation(unit) || engaged != null && !engaged.IsProducer ||
                (unit.PathMode == WpMode.Move ? unit.Waypoints[0].refId >= 0 : engaged == null) ||
                ZAiGeometry.Distance(unit, gun) > gun.RangeTo(unit) + 128) return false;
            return ProductionFlagUnderGun(gun, engaged) != null;
        }

        ZObject ProductionFlagUnderGun(ZObject gun, ZObject engaged = null)
        {
            if (level != ZBotDifficulty.Zod || sight.HasLimitedInformation || gun.Kind != ZKind.Cannon) return null;
            foreach (var site in objectives)
            {
                if (!site.IsProducer || site.IsFort || site.Destroyed || site.Owner != gun.Owner ||
                    engaged != null && engaged != site || world.ZoneOf(site)?.Flag is not ZObject flag ||
                    world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag)) continue;
                if (CannonProvidesCoverage(gun, flag.CenterX, flag.CenterY)) return flag;
            }
            return null;
        }

        bool CanJoinSynchronizedAttack(ZObject unit, ZObject target, bool lastMobile = false)
        {
            if (level == ZBotDifficulty.Zod && target.Kind == ZKind.Cannon && unit.IsRobot &&
                unit.Health <= target.Damage && !unit.WithinAttackRadius(target) &&
                !unit.Minions.Exists(m => Alive(m) && !m.Stunned && m.CanAttackObject(target)) &&
                ProductionFlagUnderGun(target) != null) return false;
            if (unit == armorSupport.Anchor || synchronizedAttacks.Exists(attack => attack.Lanes.Exists(lane => lane.Unit == unit))) return false;
            if (hitAndRunAssignments.ContainsKey(unit.Id)) return IndependentGroupFire(unit, target);
            var engaged = unit.PathMode is WpMode.Attack or WpMode.Agro
                ? world.Get(unit.Waypoints[0].refId) : unit.AttackObject;
            bool retarget = engaged != null && engaged != target && enemies.Contains(engaged) &&
                PreferCoArrivingTarget(unit, target, engaged);
            if (!retarget) retarget = CanClearProductionGun(unit, target, engaged);
            return (unit.PathMode == WpMode.None || EngagingGroupTarget(unit, target) || retarget ||
                unit.PathMode == WpMode.Move && prioritizeArmor && IsTankThreat(target) &&
                (IsTankThreat(unit) || lastMobile && unit.HasExplosives()) &&
                !HasCommittedFormation(unit) && (unit.Waypoints[0].refId < 0 ||
                    world.Get(unit.Waypoints[0].refId) is { Type: "flag" } flag &&
                    ZAiGeometry.Distance(unit, flag) > 64 && ZAiGeometry.Distance(target, flag) <= target.AttackRadius)) &&
                AvailableGroupShooter(unit, target, retarget);
        }

        static bool EngagingGroupTarget(ZObject unit, ZObject target) =>
            unit.AttackObject == target || unit.Waypoints.Count != 0 &&
            unit.PathMode is WpMode.Attack or WpMode.Agro && unit.Waypoints[0].refId == target.Id;

        bool prioritizeArmor;

        (ZObject Shooter, ZObject Anchor, ZObject Target, ZWaypoint Post, double Until) armorSupport;

        double SupportHorizon => level switch
        {
            ZBotDifficulty.Noob => 2,
            ZBotDifficulty.Alright => 4,
            _ => GroupAttackHorizon
        };

        // A short radial distance can hide a long approach around a building.
        static bool ReserveClosing(ZObject helper, ZObject target, ZWaypoint post) =>
            ZAiGeometry.Distance(helper, target) <= helper.RangeTo(target) + 60 &&
            ZAiGeometry.DistanceSquared(helper, post.x, post.y) <= 100 * 100;

        // Meet a closing tank with ready squads before transit orders spread them out.
        void ReviewClosingVolley(ZObject tank)
        {
            if (!tank.IsMoving || synchronizedAttacks.Exists(a => a.Target == tank)) return;
            ZObject first = null;
            foreach (var unit in units)
            {
                if (!unit.IsRobot || !unit.HasExplosives() || !IsClosingOn(unit, tank) ||
                    unit.AiWeaponWait > tuning.Tactics || !CanJoinSynchronizedAttack(unit, tank, true) ||
                    ZAiGeometry.Distance(unit, tank) > unit.RangeTo(tank) + Math.Min(80, tank.AiTravelSpeed * 4) ||
                    world.EngageBarrierBetween(unit.CenterX, unit.CenterY, tank.CenterX, tank.CenterY) ||
                    enemies.Exists(other => other != tank && other.CanAttackObject(unit) &&
                        other.WithinAttackRadius(unit))) continue;
                if (first == null) { first = unit; continue; }
                if ((first.Damage + unit.Damage) * 2 < tank.Health) continue;
                ReturnArmorFire(tank, first, approaching: true);
                return;
            }
        }

        bool AdditionalArmorNear(ZObject target)
        {
            foreach (var other in enemies)
            {
                if (other == target || !IsTankThreat(other) || other.Stunned) continue;
                double reach = other.AttackRadius + other.AiTravelSpeed * SupportHorizon;
                if (ZAiGeometry.DistanceSquared(other, target.CenterX, target.CenterY) <= reach * reach) return true;
            }
            return false;
        }

        // Preserve the short lateral move until a firing opportunity opens.
        ZWaypoint lureOrder;
        bool closeReserve;

        bool DrawPursuit(ZObject helper, ZObject lead, ZObject threat)
        {
            if (level != ZBotDifficulty.Zod || !EngagingGroupTarget(threat, lead) ||
                !closeReserve ||
                helper.WithinAttackRadius(threat) || lead.WithinAttackRadius(threat) || threat.WithinAttackRadius(lead) ||
                WithdrawalInProgress(lead) || UnderActiveFire(lead) || lead.HumanDirectOrder ||
                IsFortGuard(lead) || HasMissionOtherThanCombat(lead) || ClosingOnProductionFlag(lead) ||
                lead.Waypoints.Count > 0 && lead.Waypoints[0].humanOrder ||
                enemies.Exists(e => lead.WithinAttackRadius(e) && lead.CanAttackObject(e) && SafeShot(lead, e)) ||
                !CanPlanUnit(lead) || lead.BehaviorDodging || !lead.CanMove ||
                hitAndRunAssignments.ContainsKey(lead.Id)) return false;
            if (lead.PathMode == WpMode.Move && lead.Waypoints[0].Equals(lureOrder))
            {
                orders.Reserve(lead.Id);
                return true;
            }
            double d = Math.Max(1, ZAiGeometry.Distance(lead, threat));
            double dx = (lead.CenterX - threat.CenterX) / d, dy = (lead.CenterY - threat.CenterY) / d;
            // Travel one blast radius back and one across, opposite the reserve.
            double side = (helper.CenterY - lead.CenterY) * dx - (helper.CenterX - lead.CenterX) * dy;
            double offset = threat.DamageRadius * (side > 0 ? -1 : 1);
            int x = lead.CenterX + (int)Math.Round(dx * threat.DamageRadius - dy * offset);
            int y = lead.CenterY + (int)Math.Round(dy * threat.DamageRadius + dx * offset);
            if (ZAiGeometry.DistanceSquared(threat, x, y) <= ZAiGeometry.DistanceSquared(threat, lead.CenterX, lead.CenterY) ||
                !FlankLegIsClear(lead, lead.CenterX, lead.CenterY, x, y, threat) ||
                SalvageTravel(lead, x, y, before: SupportHorizon) >= SupportHorizon) return false;
            if (!orders.Send(lead, ZWaypoint.Move(x, y), urgent: true,
                reason: "Draw the pursuing tank toward supporting fire", objective: threat)) return false;
            lureOrder = lead.Waypoints[0];
            orders.Reserve(lead.Id);
            return true;
        }

        void StageArmorSupport()
        {
            var (helper, lead, threat, post, _) = armorSupport;
            if (DrawPursuit(helper, lead, threat)) return;
            if (!CanPlanUnit(lead) || IsFortGuard(lead) || HasMissionOtherThanCombat(lead) ||
                lead.WithinAttackRadius(threat) || hitAndRunAssignments.ContainsKey(lead.Id) || ReserveClosing(helper, threat, post)) return;

            bool contested = level >= ZBotDifficulty.Skilled && AdditionalArmorNear(threat);
            if (threat.WithinAttackRadius(lead))
            {
                if (contested && !WithdrawalInProgress(lead) && !UnderActiveFire(lead) &&
                    BackOut(lead, threat, requireEscape: true, anticipate: true, urgentExit: true))
                    orders.Reserve(lead.Id);
                return;
            }
            if (contested && !WithdrawalInProgress(lead) && lead.PathMode != WpMode.Move &&
                ZAiGeometry.Distance(helper, lead) > 96 && ZAiGeometry.Distance(lead, threat) < threat.RangeTo(lead) + 64)
            {
                // Assemble toward the incoming reserve, off the exposed approach.
                int mx = (lead.CenterX + 2 * helper.CenterX) / 3;
                int my = (lead.CenterY + 2 * helper.CenterY) / 3;
                if (ZAiGeometry.DistanceSquared(threat, mx, my) > Math.Pow(threat.RangeTo(lead) + 40, 2) &&
                    FlankLegIsClear(lead, lead.CenterX, lead.CenterY, mx, my, threat) &&
                    SalvageTravel(lead, mx, my, before: SupportHorizon) < SupportHorizon &&
                    orders.Send(lead, ZWaypoint.Move(mx, my), urgent: true,
                        reason: "Meet the supporting tank outside enemy range", objective: threat))
                {
                    orders.Reserve(lead.Id);
                    return;
                }
            }
            if (level >= ZBotDifficulty.Skilled && lead.PathMode is WpMode.None or WpMode.Agro &&
                ZAiGeometry.Distance(lead, threat) < threat.RangeTo(lead) + 48)
            {
                double bearing = Math.Atan2(lead.CenterY - threat.CenterY, lead.CenterX - threat.CenterX);
                int x = threat.CenterX + (int)(Math.Cos(bearing) * (threat.RangeTo(lead) + 80));
                int y = threat.CenterY + (int)(Math.Sin(bearing) * (threat.RangeTo(lead) + 80));
                if (FlankLegIsClear(lead, lead.CenterX, lead.CenterY, x, y, threat))
                    orders.Send(lead, ZWaypoint.Move(x, y), urgent: true,
                        reason: "Draw the pursuer toward supporting fire", objective: threat);
            }
            orders.Reserve(lead.Id);
        }

        void ReviewArmorSupport(bool incomingOnly = false)
        {
            var (shooter, anchor, target, post, until) = armorSupport;
            if (shooter != null)
            {
                if (world.Time < until && Alive(shooter) && Alive(anchor) && !IsFortGuard(anchor) &&
                    shooter.Owner == team && anchor.Owner == team &&
                    enemies.Contains(target) && Alive(target) && !IsFortGuard(shooter) &&
                    !WithdrawalInProgress(shooter) && !HasMissionOtherThanCombat(shooter))
                {
                    if (shooter.BehaviorDodging || orders.IsReserved(shooter.Id)) return;
                    bool contested = level >= ZBotDifficulty.Skilled && AdditionalArmorNear(target);
                    // Do not turn a rescue into a second isolated duel if the lead disengages.
                    if (contested && !shooter.WithinAttackRadius(target) && !anchor.WithinAttackRadius(target) &&
                        !target.WithinAttackRadius(anchor) && MaintainsDefense(shooter, post) &&
                        !IsClosingOn(anchor, target) && !EngagingGroupTarget(anchor, target) &&
                        ZAiGeometry.Distance(anchor, shooter) < shooter.RangeTo(target) &&
                        ZAiGeometry.Distance(anchor, target) > ZAiGeometry.Distance(shooter, target) &&
                        !HasTimelyFireCover(shooter, target, tuning.Tactics) &&
                        orders.StopForFormation(shooter, target))
                    {
                        orders.Reserve(shooter.Id);
                        armorSupport = default;
                        return;
                    }
                    if (contested && !shooter.WithinAttackRadius(target) &&
                        ZAiGeometry.Distance(anchor, target) > target.RangeTo(anchor) + 60 &&
                        ZAiGeometry.Distance(anchor, shooter) > anchor.RangeTo(target) && !IsClosingOn(anchor, target) &&
                        !EngagingGroupTarget(anchor, target) && ZAiCombat.Exchange(shooter, target, true) < tuning.HoldRatio &&
                        !HasTimelyFireCover(shooter, target, tuning.Tactics))
                    {
                        if (MaintainsDefense(shooter, post)) orders.StopForFormation(shooter, target);
                        armorSupport = default;
                        return;
                    }
                    if (enemies.Exists(other => other != target && CanInterveneInDuel(other, shooter, post.x, post.y, 3, 0)))
                    {
                        if (MaintainsDefense(shooter, post)) orders.StopForFormation(shooter, target);
                        if (level >= ZBotDifficulty.Skilled && CanPlanUnit(anchor) && !WithdrawalInProgress(anchor) &&
                            !HasMissionOtherThanCombat(anchor) && !HasImmediateFinishingShot(anchor, target) &&
                            !shooter.WithinAttackRadius(target) && ZAiGeometry.Distance(anchor, target) <= target.RangeTo(anchor) + 60)
                            BackOut(anchor, target, requireEscape: true, anticipate: true);
                        armorSupport = default;
                        return;
                    }
                    // Release both tanks from staging when they can deliver a common volley.
                    if (contested && AvailableSupportTank(anchor) &&
                        AvailableSupportTank(shooter) && ReserveClosing(shooter, target, post) &&
                        !hitAndRunAssignments.ContainsKey(anchor.Id) && !hitAndRunAssignments.ContainsKey(shooter.Id) &&
                        TryPairedAttack(shooter, anchor, target))
                    {
                        armorSupport = default;
                        return;
                    }
                    if (contested && AvailableSupportTank(anchor) &&
                        !anchor.WithinAttackRadius(target) && !shooter.WithinAttackRadius(target) &&
                        !hitAndRunAssignments.ContainsKey(anchor.Id) && !IsClosingOn(anchor, target) &&
                        EngagingGroupTarget(anchor, target) && !ReserveClosing(shooter, target, post) &&
                        orders.StopForFormation(anchor, target))
                        orders.Reserve(anchor.Id);
                    if (!contested && (level != ZBotDifficulty.Zod || !EngagingGroupTarget(target, anchor) ||
                        shooter.WithinAttackRadius(target)) && AvailableSupportTank(anchor) && !target.WithinAttackRadius(anchor) &&
                        !EngagingGroupTarget(anchor, target) && ReserveClosing(shooter, target, post) &&
                        !anchor.WithinAttackRadius(target) && !hitAndRunAssignments.ContainsKey(anchor.Id))
                        ApplyGroupAttack(anchor, target);

                    if (shooter.WithinAttackRadius(target) && SafeShot(shooter, target))
                    {
                        if (!TryHitAndRunFromGroupLane(shooter, target)) ApplyGroupAttack(shooter, target);
                        armorSupport = default;
                        return;
                    }
                    // Recalculate sooner if the enemy has walked out of reach of the planned lane.
                    int tolerance = ZAiGeometry.Distance(shooter, target) > shooter.RangeTo(target) + 24 ? 12 : 3;
                    if (MaintainsDefense(shooter, post) &&
                        ZAiGeometry.DistanceSquared(shooter, post.x, post.y) > tolerance * tolerance)
                    {
                        shooter.AiFormationSpeedLimit = double.PositiveInfinity;
                        orders.Reserve(shooter.Id);
                        return;
                    }
                }
                armorSupport = default;
            }

            foreach (var enemy in enemies)
            {
                if (!IsTankThreat(enemy) || !enemy.CanAttack() ||
                    synchronizedAttacks.Exists(attack => attack.Target == enemy)) continue;
                foreach (var lead in units)
                {
                    if (incomingOnly && !EngagingGroupTarget(enemy, lead) ||
                        !IsTankThreat(lead) || IsFortGuard(lead) || HasCommittedFormation(lead) ||
                        !EngagingGroupTarget(lead, enemy) && (sight.HasLimitedInformation || level < ZBotDifficulty.Skilled ||
                            !EngagingGroupTarget(enemy, lead) && !SalvageOrder(enemy, lead, WpMode.Attack)) ||
                        !lead.CanAttackObject(enemy) || HasMissionOtherThanCombat(lead) || ClosingOnProductionFlag(lead) ||
                        ZAiGeometry.Distance(lead, enemy) > enemy.RangeTo(lead) * 2) continue;
                    double best = SupportHorizon;
                    ZObject helper = null;
                    double bearing = Math.Atan2(lead.CenterY - enemy.CenterY, lead.CenterX - enemy.CenterX);
                    foreach (var ally in units)
                    {
                        if (ally == lead || ally.HumanDirectOrder || ally.Waypoints.Count > 0 && ally.Waypoints[0].humanOrder ||
                            !AvailableSupportTank(ally) || !CanJoinSynchronizedAttack(ally, enemy) ||
                            ally.WithinAttackRadius(enemy) || GroupApproachEstimate(ally, enemy, best) >= best) continue;
                        // A mobile lead can vacate its approach while an aligned reserve moves up.
                        double approach = Math.Atan2(ally.CenterY - enemy.CenterY, ally.CenterX - enemy.CenterX);
                        bool aligned = level == ZBotDifficulty.Zod && Math.Cos(bearing - approach) > Math.Cos(Math.PI / 6) &&
                            lead.CanMove && !lead.Stunned && !lead.WithinAttackRadius(enemy) && !enemy.WithinAttackRadius(lead);
                        int radius = ally.RangeTo(enemy) - (aligned ? FormationScreenPostTolerance : 8);
                        bool splitLanes = aligned && enemy.Damage >= lead.Health / 2.0 &&
                            !units.Exists(u => (u.IsRobot || u.Type == "jeep" && EngagingGroupTarget(u, enemy)) && CanPlanUnit(u) &&
                                !IsFortGuard(u) && !HasMissionOtherThanCombat(u) && !WithdrawalInProgress(u) &&
                                ZAiGeometry.Distance(u, enemy) <= enemy.RangeTo(u) + 96);
                        int spread = level == ZBotDifficulty.Zod ? 5 : 2;
                        for (int j = -spread; j <= spread; j++)
                        {
                            // Two tanks entering on the same bearing share a shell's blast.
                            if (splitLanes && Math.Abs(j) < 2) continue;
                            double angle = bearing + j * Math.PI / 12;
                            int x = enemy.CenterX + (int)(Math.Cos(angle) * radius);
                            int y = enemy.CenterY + (int)(Math.Sin(angle) * radius);
                            if (world.EngageBarrierBetween(x, y, enemy.CenterX, enemy.CenterY) ||
                                !aligned && ZAiGeometry.DistanceSquared(lead, x, y) < 48 * 48) continue;
                            double cap = ally.AiFormationSpeedLimit;
                            ally.AiFormationSpeedLimit = double.PositiveInfinity;
                            double travel;
                            try
                            {
                                var route = MeasureObjectiveRoute(ally, x, y, false);
                                if (route == null) continue;
                                travel = route[^1].Time;
                                if (travel >= best || ExposedCrateOnLeg(ally, x, y, travel + tuning.Tactics) != null ||
                                    !FlankLegIsClear(ally, ally.CenterX, ally.CenterY, x, y, enemy) ||
                                    enemies.Exists(other => other != enemy && CanInterveneInDuel(other, ally, x, y, 3, 0))) continue;
                            }
                            finally { ally.AiFormationSpeedLimit = cap; }
                            double score = travel + Math.Abs(j) * .35;
                            if (score >= best) continue;
                            best = score;
                            helper = ally;
                            post = ZWaypoint.Move(x, y);
                        }
                    }
                    if (helper == null || !orders.Send(helper, post, urgent: true,
                        reason: "Cover an engaged tank from a separate lane", objective: enemy)) continue;
                    closeReserve = ZAiGeometry.Distance(helper, lead) <= lead.RangeTo(enemy);
                    armorSupport = (helper, lead, enemy, post, world.Time + SupportHorizon);
                    helper.AiFormationSpeedLimit = double.PositiveInfinity;
                    orders.Reserve(helper.Id);
                    if (level == ZBotDifficulty.Zod) PlanScoutCapture(armorSupport.Target, armorSupport.Anchor, armorSupport.Shooter);
                    return;
                }
            }
        }

        bool CanReplaceArmor(string type)
        {
            foreach (var factory in producers)
                if (!factory.Destroyed)
                    foreach (var available in world.ProductionUnits(factory))
                        if (available == type) return true;
            return false;
        }

        bool CanTradeForArmor(ZObject target, ZObject loss, double priorLoss = 0, double finish = double.PositiveInfinity) =>
            level == ZBotDifficulty.Zod && !EmergencyAtHome && IsTankThreat(target) &&
            !sight.HasLimitedInformation && (WinningEndgame || prioritizeArmor &&
                friendlyFieldPower > hostileFieldPower * 1.5 &&
                CanReplaceArmor(loss.Type)) &&
            !CanReachRepairBefore(target, Math.Min(finish, GroupAttackHorizon)) &&
            (double.IsFinite(finish) || !objectives.Exists(site => site.IsProducer && site.Owner == target.Owner &&
                !site.Destroyed && site.Building && site.ProductionTimeLeft < GroupAttackHorizon)) &&
            CanAbsorbLoss(target, priorLoss + SquadPowerAtRisk(loss), Math.Min(finish, GroupAttackHorizon));

        double GroupApproachEstimate(ZObject unit, ZObject target, double limit, bool alternate = true)
        {
            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
            double travel = SalvageTravel(unit, x, y, before: limit);
            if (!alternate || travel < limit || !prioritizeArmor || !IsTankThreat(target) ||
                unit.Kind != ZKind.Vehicle) return travel;
            // A building may block only the radial post. FindAttackLane checks alternate posts and actual travel.
            double lowerBound = Math.Max(0, ZAiGeometry.Distance(unit, target) - unit.RangeTo(target)) /
                Math.Max(1, unit.UncoordinatedAiTravelSpeed * ZConst.ROAD_SPEED);
            return lowerBound < limit ? lowerBound : double.PositiveInfinity;
        }

        void ReviewSynchronizedAttacks()
        {
            for (int i = synchronizedAttacks.Count - 1; i >= 0; i--)
            {
                var attack = synchronizedAttacks[i];
                if (attack.Fort != null || attack.StartedAt == world.Time ||
                    world.UseAi2026FormationCommitment && attack.FormationOpportunity) continue;
                if (world.UseAi2026TacticalGroups && ContinueSynchronizedAttack(attack)) continue;
                CancelSynchronizedAttack(attack);
                synchronizedAttacks.RemoveAt(i);
            }
            if (!world.UseAi2026TacticalGroups || EmergencyAtHome || world.Time < nextSynchronizedAttack ||
                level != ZBotDifficulty.Zod && synchronizedAttacks.Count >= tuning.FrontCapacity || units.Count < 2) return;

            nextSynchronizedAttack = world.Time + Math.Max(1, tuning.Tactics);
            var lastMobileFocus = prioritizeArmor && WinningEndgame ? LastMobileOpponent() : null;
            attackTargets.Clear();
            foreach (var target in enemies)
            {
                if (target == armorSupport.Target || !target.IsUnit || target.IsMinion || !target.CanAttack() ||
                    CounterattackInProgress(target) ||
                    synchronizedAttacks.Exists(attack => attack.Target == target)) continue;
                int nearby = 0;
                foreach (var unit in units)
                {
                    if (!CanJoinSynchronizedAttack(unit, target, target == lastMobileFocus)) continue;
                    if (GroupApproachEstimate(unit, target, GroupAttackHorizon) >= GroupAttackHorizon) continue;
                    if (++nearby == 2) break;
                }
                if (nearby == 2) attackTargets.Add((target,
                    target == lastMobileFocus ? double.PositiveInfinity : EnemyCombatValue(target)));
            }
            attackTargets.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : a.Unit.Id.CompareTo(b.Unit.Id));
            // Reuse the per-review route cache across targets and firing lanes.
            int previews = level == ZBotDifficulty.Zod ? int.MaxValue : 4;
            int attempts = level == ZBotDifficulty.Zod ? attackTargets.Count : Math.Min(3, attackTargets.Count);
            for (int i = 0; i < attempts; i++)
                if (TrySynchronizedAttack(attackTargets[i].Unit, ref previews,
                    lastMobile: attackTargets[i].Unit == lastMobileFocus)) break;
        }

        bool TrySynchronizedAttack(ZObject target, ref int previews, ZObject fort = null,
            double deadline = double.PositiveInfinity, bool openingInterception = false, ZObject requiredShooter = null,
            NearbyFormation formation = null, bool lastMobile = false, bool gateVolley = false)
        {
            bool interception = fort != null || openingInterception;
            if (level == ZBotDifficulty.Skilled && !interception && !gateVolley &&
                !AllowsTactic(Tactic.SynchronizedAttack, target.Id)) return false;
            attackCandidates.Clear();
            bool engaged = false;
            foreach (var unit in units)
            {
                if (!(formation != null ? formationActors.Contains(unit) && AvailableGroupShooter(unit, target) &&
                    !synchronizedAttacks.Exists(a => a.Lanes.Exists(l => l.Unit == unit)) :
                    fort != null ? CanJoinFortInterception(unit, target) :
                    openingInterception ? CanJoinOpeningFight(unit, true) && AvailableGroupShooter(unit, target) :
                    gateVolley ? unit.CanMove && !unit.IsMinion && !HasCommittedFormation(unit) &&
                        !hitAndRunAssignments.ContainsKey(unit.Id) && AvailableGroupShooter(unit, target) &&
                        !synchronizedAttacks.Exists(a => a.Lanes.Exists(l => l.Unit == unit)) :
                    CanJoinSynchronizedAttack(unit, target, lastMobile))) continue;
                bool committed = EngagingGroupTarget(unit, target) || IndependentGroupFire(unit, target);
                double travel = GroupApproachEstimate(unit, target, Math.Min(GroupAttackHorizon, deadline - world.Time),
                    alternate: formation == null && !interception);
                if (!double.IsFinite(travel)) continue;
                engaged |= committed;
                double score = unit == requiredShooter ? double.PositiveInfinity :
                    Math.Sqrt(EnemyCombatValue(unit)) / (1 + travel * .35) + (committed ? 2 : 0);
                attackCandidates.Add((unit, score));
            }
            if (attackCandidates.Count < (fort == null ? 2 : 1) ||
                fort == null && level == ZBotDifficulty.Noob && !engaged) return false;
            bool armor = prioritizeArmor && !interception && formation == null && IsTankThreat(target);
            attackCandidates.Sort((a, b) =>
            {
                if (armor && IsTankThreat(a.Unit) != IsTankThreat(b.Unit)) return IsTankThreat(a.Unit) ? -1 : 1;
                return b.Score != a.Score ? b.Score.CompareTo(a.Score) : a.Unit.Id.CompareTo(b.Unit.Id);
            });
            int tx = target.CenterX, ty = target.CenterY;
            double targetArrival = 0;
            if (interception && target.IsMoving)
            {
                foreach (var (unit, _) in attackCandidates)
                    if (TryRendezvousAlongRoute(unit, target, hostile: true, Math.Min(GroupAttackHorizon, deadline - world.Time),
                        out _, out targetArrival, out tx, out ty)) break;
                if (!double.IsFinite(targetArrival)) return false;
            }
            else if (formation == null && level >= ZBotDifficulty.Skilled && contacts.TryGetValue(target.Id, out var motion))
            {
                tx += (int)Math.Clamp(motion.Vx, -32, 32);
                ty += (int)Math.Clamp(motion.Vy, -32, 32);
            }

            var attack = new SynchronizedAttack { Target = target, StartedAt = world.Time,
                TargetX = tx, TargetY = ty, Fort = fort, OpeningInterception = openingInterception,
                FormationOpportunity = formation != null, Formation = formation,
                Deadline = deadline, TargetArrival = targetArrival,
                GoalX = target.PathTargetX, GoalY = target.PathTargetY };
            int minimumLanes = fort != null && fortCover.Exists(gun => gun.CanAttackObject(target) &&
                CannonProvidesCoverage(gun, tx, ty)) ? 1 : 2;
            if (gateVolley && attackCandidates.Count < MaxGroupUnits) return false;
            // Separate firing lanes so that a single impact cannot reach the whole group.
            int limit = level == ZBotDifficulty.Zod ? attackCandidates.Count :
                level == ZBotDifficulty.Noob && fort != null ? 2 : 3;
            bool viable = false;
            if (gateVolley) limit = Math.Min(limit, units.Count / 2);
            for (int i = 0; i < attackCandidates.Count && attack.Lanes.Count < limit; i++)
            {
                var unit = attackCandidates[i].Unit;
                var lane = FindAttackLane(attack, unit, ref previews);
                if (lane == null) continue;
                attack.Lanes.Add(lane);
                if (attack.Lanes.Count < minimumLanes || requiredShooter != null &&
                    !attack.Lanes.Exists(candidate => candidate.Unit == requiredShooter)) continue;
                if (fort == null && !attack.Lanes.Exists(candidate =>
                    candidate.Post.x != candidate.Unit.CenterX || candidate.Post.y != candidate.Unit.CenterY ||
                    !EngagingGroupTarget(candidate.Unit, target))) continue;
                // More than one movement cell may contribute, but stop as soon as the attack works.
                if (!ScheduleGroupEntry(attack))
                {
                    if (lane.Unit != requiredShooter && !lane.Screen) attack.Lanes.Remove(lane);
                    continue;
                }
                if (!ForecastSynchronizedAttack(attack)) continue;
                viable = true;
                break;
            }
            if (!viable && formation != null && level >= ZBotDifficulty.Skilled &&
                target.Kind == ZKind.Cannon && target.DamageRadius > 0 && target.DamageIsMissile &&
                target.MissileSpeed > 0 && !target.IsMoving)
                viable = TryMobileScreen(attack, ref previews);
            if (!viable) return false;
            if (formation != null) return StartFormationOpportunity(formation, attack);
            if (level == ZBotDifficulty.Zod && !attack.Interception && target.Kind == ZKind.Cannon &&
                attack.Lanes.Count >= 3 && ProductionFlagUnderGun(target) != null &&
                attack.Lanes.TrueForAll(l => l.Unit.IsRobot && !l.Independent && l.Delay == 0))
            {
                var volley = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = tx, y = ty, attackTo = true };
                attack.DirectVolley = attack.Lanes.TrueForAll(l =>
                    orders.CanSendWaypoint(l.Unit, volley, "Clear a defended production flag", urgent: true));
            }
            if (fort != null)
                foreach (var lane in attack.Lanes)
                {
                    withdrawals.Remove(lane.Unit.Id);
                    activeWithdrawalMoves.Remove(lane.Unit);
                    hitAndRunAssignments.Remove(lane.Unit.Id);
                }
            if (!ContinueSynchronizedAttack(attack))
            {
                CancelSynchronizedAttack(attack);
                return false;
            }
            attack.ReportId = world.AllocateAiDecisionGroupId();
            synchronizedAttacks.Add(attack);
            world.DebugDecision?.Invoke(attack.Lanes[0].Unit, "AI 2026",
                openingInterception ? $"Intercept a powerful opening unit: {target.Type} {target.Id}" :
                    fort == null ? $"Coordinate a spread attack against {target.Type} {target.Id} with staggered entry" :
                        $"Coordinate separate firing lanes to intercept {target.Type} {target.Id} before fort entry");
            return true;
        }

        // A vehicle can draw the first shell only if a partner can exploit that reload.
        bool MobileScreenHasSupport(SynchronizedAttack attack, AttackLane lead)
        {
            double firstShot = Math.Max(lead.Entry + lead.Delay, attack.Target.AiWeaponWait);
            double deadline = firstShot + attack.Target.AttackSpeed - tuning.Tactics;
            foreach (var lane in attack.Lanes)
            {
                if (lane == lead || lane.Screen || !Alive(lane.Unit) || lane.Unit.Stunned ||
                    !lane.Unit.CanAttackObject(attack.Target)) continue;
                double launch = Math.Max(attack.TargetArrival, Math.Max(lane.Ready + lane.Delay, lane.Unit.AiWeaponWait));
                if (launch <= deadline) return true;
            }
            return false;
        }

        // A slow shell can be drawn by a mobile vehicle while the rest take separate firing posts.
        // Never order a wounded squad into range first merely because it has the shortest route.
        bool TryMobileScreen(SynchronizedAttack attack, ref int previews)
        {
            var gun = attack.Target;
            attack.MobileScreen = true;
            attack.PursuitLanes = new Dictionary<(ZObject, int, int), AttackLane>();
            foreach (var (vehicle, _) in attackCandidates)
            {
                if (vehicle.Kind != ZKind.Vehicle || vehicle.Health < vehicle.MaxHealth / 2 ||
                    gun.WithinAttackRadius(vehicle) || !vehicle.CanMove ||
                    vehicle.UncoordinatedAiTravelSpeed * gun.RangeTo(vehicle) / gun.MissileSpeed < gun.DamageRadius) continue;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (!TryScreenWith(vehicle, attempt != 0, ref previews)) continue;
                    attack.PursuitLanes = null;
                    return true;
                }
            }
            return false;

            bool TryScreenWith(ZObject vehicle, bool flank, ref int remaining)
            {
                attack.Lanes.Clear();
                var lead = UnpacedLane(vehicle, flank, ref remaining);
                if (lead == null || !double.IsFinite(lead.Entry) || lead.Entry < gun.AiWeaponWait) return false;
                // A cached route may have been evaluated as a follower in a previous attempt.
                lead.Delay = 0;
                lead.Assembly = null;
                attack.Lanes.Add(lead);
                foreach (var (member, _) in attackCandidates)
                {
                    if (member == vehicle || gun.WithinAttackRadius(member)) continue;
                    var lane = UnpacedLane(member, false, ref remaining);
                    if (lane == null) continue;
                    lane.Delay = Math.Max(0, lead.Entry + 2 * tuning.Tactics - lane.Entry);
                    if (lane.Ready + lane.Delay > GroupAttackHorizon) continue;
                    lane.Assembly = null;
                    if (ZAiGeometry.Distance(member, gun) < gun.RangeTo(member) + gun.DamageRadius)
                    {
                        // Leave the screen a clear path through the group. A stationary squad
                        // on the range boundary can otherwise get pushed into the first shell.
                        double bearing = Math.Atan2(member.CenterY - gun.CenterY, member.CenterX - gun.CenterX);
                        double turn = Math.Atan2(lane.Post.y - gun.CenterY, lane.Post.x - gun.CenterX) - bearing;
                        bearing += Math.Clamp(Math.Atan2(Math.Sin(turn), Math.Cos(turn)), -.18, .18);
                        int radius = gun.RangeTo(member) + gun.DamageRadius;
                        int x = gun.CenterX + (int)(radius * Math.Cos(bearing));
                        int y = gun.CenterY + (int)(radius * Math.Sin(bearing));
                        double cap = member.AiFormationSpeedLimit;
                        member.AiFormationSpeedLimit = double.PositiveInfinity;
                        try
                        {
                            double travel = SalvageTravel(member, x, y, before: lead.Entry);
                            if (double.IsFinite(travel) && RouteDamage(member, x, y, travel) == 0)
                                lane.Assembly = ZWaypoint.Move(x, y);
                        }
                        finally { member.AiFormationSpeedLimit = cap; }
                    }
                    attack.Lanes.Add(lane);
                    lead.Screen = true;
                    bool supported = (level != ZBotDifficulty.Zod || MobileScreenHasSupport(attack, lead)) &&
                        ForecastSynchronizedAttack(attack);
                    lead.Screen = false;
                    if (!supported) attack.Lanes.Remove(lane);
                }
                if (attack.Lanes.Count < 2) return false;
                lead.Screen = true;
                return true;
            }

            AttackLane UnpacedLane(ZObject member, bool flank, ref int remaining)
            {
                double cap = member.AiFormationSpeedLimit;
                member.AiFormationSpeedLimit = double.PositiveInfinity;
                try { return FindAttackLane(attack, member, ref remaining, flank: flank); }
                finally { member.AiFormationSpeedLimit = cap; }
            }
        }

        bool CanJoinFortInterception(ZObject unit, ZObject target) =>
            CanPlanUnit(unit) && unit.CanMove && !IsFortGuard(unit) && unit != sortieCrew && unit != bridgeShooter &&
            !HasMissionOtherThanCombat(unit) && !HoldingSalvageOrder(unit) &&
            !synchronizedAttacks.Exists(attack => attack.Lanes.Exists(lane => lane.Unit == unit)) &&
            unit.CanAttackObject(target) && SafeShot(unit, target) &&
            ZAiGeometry.DistanceSquared(unit, home.CenterX, home.CenterY) <=
                LocalFortDefenseRadius * LocalFortDefenseRadius;

        AttackLane FindAttackLane(SynchronizedAttack attack, ZObject unit, ref int previews,
            ZObject entrant = null, int gateX = 0, bool flank = false)
        {
            var target = attack.Target;
            int range = unit.RangeTo(target);
            int tx = attack.TargetX, ty = attack.TargetY;
            bool independent = attack.Fort == null && IndependentGroupFire(unit, target);
            double best = double.PositiveInfinity;
            AttackLane result = null;
            double facing = Math.Atan2(unit.CenterY - ty, unit.CenterX - tx);
            int angles = independent ? 1 : attack.MobileScreen && level == ZBotDifficulty.Zod ? 33 :
                level == ZBotDifficulty.Zod && (attack.FormationOpportunity || entrant != null) ? 17 :
                level >= ZBotDifficulty.Skilled ? 8 : 6;
            for (int i = 0; i < angles; i++)
            {
                int turn = i % 2 == 0 ? i / 2 : -(i / 2);
                double angle = facing + turn * Math.PI / (angles == 33 ? 16 : 8);
                double stayRange = Math.Max(12, range - (attack.MobileScreen ? FormationScreenPostTolerance : 12));
                int x = i == 0 ? unit.CenterX : tx + (int)(Math.Cos(angle) * stayRange);
                int y = i == 0 ? unit.CenterY : ty + (int)(Math.Sin(angle) * stayRange);
                if (entrant != null)
                {
                    int clearance = GroupBlastClearance(target, entrant, unit);
                    if (Math.Abs(x - gateX) <= clearance || (x - gateX) * (target.CenterX - gateX) < 0 ||
                        gateDiversions.Exists(pair => SquaredDistance(x, y, pair.Lane.Post.x, pair.Lane.Post.y) <
                            (double)clearance * clearance)) continue;
                }
                if (!attack.Interception && !unit.InPlannedReach(target, x, y, range) ||
                    SquaredDistance(x, y, tx, ty) > (double)range * range ||
                    world.EngageBarrierBetween(x, y, tx, ty) ||
                    unit.LosActive && !(!attack.Interception
                        ? world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), target)
                        : world.Sight.Clear(x, y, world.Sight.ExemptOf(unit), tx, ty, world.Sight.ExemptOf(target))) ||
                    !SafeShot(unit, target)) continue;

                AttackLane lane;
                var cache = attack.PursuitLanes;
                if (cache == null || !cache.TryGetValue((unit, x, y), out lane))
                {
                    lane = TraceAttackLane(attack, unit, x, y, ref previews);
                    if (lane != null && world.UseAi2026GroupOpportunities && attack.Fort == null &&
                        !attack.OpeningInterception && OpportunityRouteDrawsOtherFire(attack, lane)) lane = null;
                    if (cache != null) cache[(unit, x, y)] = lane;
                }
                if (lane == null || attack.Interception && !attack.FormationOpportunity && !unit.WithinAttackRadius(target) &&
                    attack.TargetArrival - lane.Ready > (level == ZBotDifficulty.Zod ? GroupAttackHorizon : InterceptionWaitLimit)) continue;
                lane.Independent = independent;
                if (attack.MobileScreen && attack.Lanes.Count > 0 &&
                    lane.Ready + Math.Max(0, attack.Lanes[0].Entry + 2 * tuning.Tactics - lane.Entry) > GroupAttackHorizon) continue;
                double score = lane.Ready;
                if (!attack.Interception && prioritizeArmor && IsTankThreat(target) &&
                    IsTankThreat(unit) && double.IsFinite(lane.Entry))
                    score += 2 * Math.Max(0, lane.Ready - lane.Entry);
                if (attack.MobileScreen && !flank)
                {
                    foreach (var guard in enemies)
                        if (guard != target && CanInterveneInDuel(guard, unit, x, y, 3, 0))
                            score += GroupAttackHorizon;
                }
                if (attack.FormationOpportunity && attack.Lanes.Count > 0 && attack.Lanes[0].Screen &&
                    (lane.Entry < attack.Lanes[0].Entry || lane.Ready > attack.TargetArrival + tuning.Tactics)) continue;
                foreach (var other in attack.Lanes)
                {
                    int clearance = GroupBlastClearance(target, unit, other.Unit);
                    var end = other.Post;
                    double separation = Math.Sqrt(SquaredDistance(x, y, end.x, end.y));
                    bool blast = target.DamageRadius > 0 && attack.Fort == null &&
                        (target.Kind == ZKind.Cannon || !attack.Interception && prioritizeArmor && IsTankThreat(target));
                    if ((attack.FormationOpportunity || blast) && separation < clearance) { score = double.PositiveInfinity; break; }
                    if (blast && !independent && !other.Independent)
                    {
                        double bearing = Math.Atan2(y - ty, x - tx);
                        double otherBearing = Math.Atan2(end.y - ty, end.x - tx);
                        if (Math.Cos(bearing - otherBearing) > Math.Cos(Math.PI / 6)) score += GroupAttackHorizon;
                    }
                    if (separation < clearance) score += 12 + (clearance - separation) * .1;
                    else score -= Math.Min(1.5, (separation - clearance) / 55);
                    for (int sample = 1; sample <= 3; sample++)
                    {
                        double time = Math.Max(lane.Entry, other.Entry) + sample * .25;
                        var a = lane.Position(time);
                        var b = other.Position(time);
                        if (SquaredDistance(a.X, a.Y, b.X, b.Y) < (double)clearance * clearance) score += 1.5;
                    }
                }
                if (attack.Fort != null && target.AttackObject is { Kind: ZKind.Cannon } gun && fortCover.Contains(gun))
                {
                    int clearance = GroupBlastClearance(target, unit, gun);
                    double separation = Math.Sqrt(SquaredDistance(x, y, gun.CenterX, gun.CenterY));
                    if (attack.FormationOpportunity && separation < clearance) { score = double.PositiveInfinity; break; }
                    if (separation < clearance) score += clearance - separation;
                }
                if (score >= best) continue;
                best = score;
                result = lane;
            }
            return result;
        }

        AttackLane TraceAttackLane(SynchronizedAttack attack, ZObject unit, int x, int y, ref int previews)
        {
            int sx = unit.CenterX, sy = unit.CenterY;
            var lane = new AttackLane { Unit = unit, Entry = double.PositiveInfinity };
            using var knownRocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            if (level != ZBotDifficulty.Zod && (sx != x || sy != y) && !world.Path.DirectPathPossible(sx, sy, x, y, unit.IsRobot, false))
            {
                if (--previews < 0) return null;
            }
            var points = ObjectiveRoute(unit, x, y);
            if (points == null) return null;
            foreach (var point in points) lane.Route.Add((point.Time, point.X, point.Y));

            double travel = lane.Route[lane.Route.Count - 1].Time;
            if (travel > GroupAttackHorizon || ExposedCrateOnLeg(unit, x, y, travel + tuning.Tactics) != null)
                return null;
            lane.Ready = travel + (travel > 0 ? tuning.Tactics : 0);
            lane.ExposedAtStart = attack.Target.WithinAttackRadius(unit);
            lane.Entry = FirstExposure(attack, lane);
            return lane;
        }

        double FirstExposure(SynchronizedAttack attack, AttackLane lane)
        {
            if (lane.ExposedAtStart) return 0;
            int enemyRange = attack.Target.RangeTo(lane.Unit);
            double until = Math.Max(attack.TargetArrival, lane.Ready + lane.Delay);
            for (double t = 0; t <= until + GroupForecastStep; t += GroupForecastStep)
            {
                var p = lane.Position(t);
                var enemy = attack.EnemyAt(t);
                if (SquaredDistance(enemy.X, enemy.Y, p.X, p.Y) > (double)enemyRange * enemyRange) continue;
                if (attack.HostileRoute != null && world.EngageBarrierBetween(enemy.X, enemy.Y, (int)p.X, (int)p.Y)) continue;
                return t;
            }
            return double.PositiveInfinity;

        }

        static double SquaredDistance(double x, double y, double tx, double ty) =>
            (x - tx) * (x - tx) + (y - ty) * (y - ty);

        int GroupBlastClearance(ZObject target, ZObject a, ZObject b) =>
            Math.Max((a.WidthPix + b.WidthPix) / 2,
                target.DamageRadius + world.HowitzerScatterRadius(target.Type) + 2 * FormationScreenPostTolerance);

        bool ScheduleGroupEntry(SynchronizedAttack attack)
        {
            var target = attack.Target;
            AttackLane screen = null;
            foreach (var lane in attack.Lanes)
            {
                lane.Delay = 0;
                if (!attack.FormationOpportunity || attack.HostileRoute == null) lane.Screen = false;
            }
            if (world.UseAi2026GroupOpportunities && attack.Fort == null && attack.HostileRoute == null)
                foreach (var lane in attack.Lanes)
                {
                    if (!EntersGroupDanger(lane, target) ||
                        target.Kind == ZKind.Cannon && lane.Unit.Health <= target.Damage &&
                        lane.Ready > lane.Entry + target.AiWeaponWait ||
                        !attack.Lanes.Exists(other =>
                        GroupScreenCost(other.Unit) > GroupScreenCost(lane.Unit))) continue;
                    if (screen == null || GroupScreenCost(lane.Unit) < GroupScreenCost(screen.Unit)) screen = lane;
                }
            if (screen != null) screen.Screen = true;
            attack.Lanes.Sort((a, b) =>
            {
                bool aScreens = a.Screen || a == screen, bScreens = b.Screen || b == screen;
                if (aScreens != bScreens) return aScreens ? -1 : 1;
                double aSurvival = a.Unit.Health / Math.Max(1, ExpectedCombatFirepower(target, a.Unit));
                double bSurvival = b.Unit.Health / Math.Max(1, ExpectedCombatFirepower(target, b.Unit));
                return aSurvival != bSurvival ? bSurvival.CompareTo(aSurvival) : a.Unit.Id.CompareTo(b.Unit.Id);
            });
            // Delaying a stationary firing post cannot delay an oncoming target.
            if (attack.HostileRoute != null && attack.Lanes[0].Screen)
            {
                var first = attack.Lanes[0];
                // Delay departure only while cover at the origin still holds. The pursuer keeps moving.
                double original = first.Entry;
                for (double wait = 0; wait <= attack.TargetArrival - original; wait += tuning.Tactics)
                {
                    first.Delay = wait;
                    double contact = FirstExposure(attack, first);
                    if (!double.IsFinite(contact) || contact < wait || contact > attack.TargetArrival) continue;
                    first.Entry = contact - wait;
                    if (ScreenHasFollowUp(attack, first)) return true;
                }
                first.Entry = original;
                first.Delay = 0;
                return ScreenHasFollowUp(attack, first);
            }
            // Use the same spacing for the shared deadline and individual delays.
            double spacing = world.UseAi2026GroupOpportunities && attack.Fort == null &&
                !attack.FormationOpportunity && screen == null ? 0 : tuning.Tactics;
            double entry = 0;
            int index = 0;
            foreach (var lane in attack.Lanes)
            {
                if (!EntersGroupDanger(lane, target)) continue;
                entry = Math.Max(entry, lane.Entry - index * spacing);
                index++;
            }
            if (world.UseAi2026GroupOpportunities && attack.Lanes.Count > 1)
            {
                var first = attack.Lanes[0];
                if (first.Screen || first == screen)
                    entry = Math.Max(entry, target.AiWeaponWait);
            }
            index = 0;
            foreach (var lane in attack.Lanes)
            {
                if (!EntersGroupDanger(lane, target)) continue;
                double desired = entry + index++ * spacing;
                if (lane.ExposedAtStart || lane.Independent)
                {
                    if (desired > Math.Max(1, tuning.Tactics * 2)) return false;
                    continue;
                }
                lane.Delay = Math.Max(0, desired - lane.Entry);
                double waitLimit = level == ZBotDifficulty.Zod ? GroupAttackHorizon :
                    attack.Interception ? InterceptionWaitLimit : RendezvousWaitLimit;
                if (lane.Delay > waitLimit || lane.Delay + lane.Ready > GroupAttackHorizon + tuning.Tactics) return false;
            }
            var designated = attack.Lanes.Find(lane => lane.Screen);
            if (designated == null || ScreenHasFollowUp(attack, designated)) return true;
            if (attack.FormationOpportunity && attack.HostileRoute != null) return false;
            if (level != ZBotDifficulty.Zod || attack.Lanes.Count == 2 ||
                !attack.Interception && ProductionFlagUnderGun(target) != null)
            {
                // A failed screen is not permission to sacrifice a member. The simultaneous
                // alternative must still win the full forecast with its actual exposure times.
                foreach (var lane in attack.Lanes)
                {
                    lane.Screen = false;
                    lane.Delay = 0;
                }
                return true;
            }
            // Only add screens that arrive before the stronger shooters and cost less than the target together.
            double cost = GroupScreenCost(designated.Unit);
            foreach (var lane in attack.Lanes)
            {
                if (lane.Screen || !EntersGroupDanger(lane, target) ||
                    lane.Entry + lane.Delay < designated.Entry + designated.Delay ||
                    cost + GroupScreenCost(lane.Unit) >= GroupScreenCost(target) ||
                    !attack.Lanes.Exists(other => !other.Screen && GroupScreenCost(other.Unit) > GroupScreenCost(lane.Unit) &&
                        target.RangeTo(other.Unit) > other.Unit.RangeTo(target))) continue;
                lane.Screen = true;
                cost += GroupScreenCost(lane.Unit);
                if (ScreenHasFollowUp(attack, designated)) return true;
            }
            return false;
        }

        static bool EntersGroupDanger(AttackLane lane, ZObject target) =>
            double.IsFinite(lane.Entry) && (lane.Screen || lane.Unit.RangeTo(target) <= target.RangeTo(lane.Unit));

        bool ForecastSynchronizedAttack(SynchronizedAttack attack)
        {
            int steps = (int)Math.Ceiling((GroupAttackHorizon + tuning.FightHorizon) / GroupForecastStep) + 1;
            int count = attack.Lanes.Count;
            int stride = count + 1;
            int size = steps * stride;
            if (groupImpacts.Length < size) groupImpacts = new double[size];
            Span<double> impacts = groupImpacts.AsSpan(0, size);
            Span<double> health = stackalloc double[count];
            Span<double> reload = stackalloc double[count];
            impacts.Clear();
            var target = attack.Target;
            double targetHealth = target.Health;
            var productionFlag = attack.Interception ? null : ProductionFlagUnderGun(target);
            double hostileReady = target.AiWeaponWait;
            Span<double> fortSupport = stackalloc double[steps];
            fortSupport.Clear();
            if (attack.Fort != null)
                ForecastFortInterceptionSupport(attack, fortSupport);
            int focus = -1;
            for (int i = 0; i < count; i++)
            {
                var lane = attack.Lanes[i];
                health[i] = lane.Unit.Health;
                // Close squad members can take over if their leader dies. Discount shared blast exposure.
                if (productionFlag != null && lane.Unit.IsRobot)
                    foreach (var member in lane.Unit.Minions)
                        if (Alive(member) && !member.Stunned && member.CanAttackObject(target) &&
                            ZAiGeometry.DistanceSquared(member, lane.Unit.CenterX, lane.Unit.CenterY) <= 64L * 64)
                            health[i] += member.Health * .5;
                reload[i] = Math.Max(attack.TargetArrival, Math.Max(lane.Ready + lane.Delay, lane.Unit.AiWeaponWait));
                if (target.AttackObject == lane.Unit) focus = i;
                var post = lane.Post;
                foreach (var guard in enemies)
                    if (guard != target && guard.IsUnit && !guard.Stunned && guard.AiWeaponWait < reload[i] + 1 &&
                        CanInterveneInDuel(guard, lane.Unit, post.x, post.y, Math.Min(3, reload[i] + 1), 0))
                        health[i] -= ExpectedCombatFirepower(guard, lane.Unit) * Math.Max(.2, guard.AttackSpeed);
            }

            for (int step = 0; step < steps; step++)
            {
                double time = step * GroupForecastStep;
                if (!attack.FormationOpportunity && world.Time + time >= attack.Deadline) return false;
                targetHealth -= impacts[step * stride + count] + fortSupport[step];
                for (int i = 0; i < count; i++) health[i] -= impacts[step * stride + i];
                if (targetHealth <= 0)
                {
                    double lost = 0, lostPower = 0;
                    int lostSquads = 0;
                    for (int i = 0; i < count; i++)
                    {
                        var participant = attack.Lanes[i].Unit;
                        if (level == ZBotDifficulty.Zod && IsTankThreat(participant) && IsTankThreat(target))
                        {
                            // Shells already in flight still land after the shooter is destroyed.
                            double remaining = health[i];
                            for (int pending = step + 1; pending < steps; pending++)
                                remaining -= impacts[pending * stride + i];
                            if (RiskToArmorTooHigh(participant, target, remaining)) return false;
                        }
                        if (health[i] > 0) continue;
                        if (productionFlag != null)
                        {
                            lostSquads++;
                            if (!participant.IsRobot || count < 3 && !attack.Lanes[i].Screen && !attack.DirectVolley || lostSquads == count) return false;
                        }
                        else if ((!attack.Lanes[i].Screen || attack.MobileScreen) &&
                            (attack.Interception || !CanTradeForArmor(target, participant, lostPower, time))) return false;
                        lost += GroupScreenCost(attack.Lanes[i].Unit);
                        lostPower += SquadPowerAtRisk(participant);
                    }
                    if (productionFlag != null && lostSquads > 0)
                    {
                        // The second objective is only worth risking another squad if someone can take it.
                        if (lostSquads > 2 || lost >= GroupScreenCost(target) * 2) return false;
                        double capture = double.PositiveInfinity;
                        for (int i = 0; i < count; i++)
                        {
                            var lane = attack.Lanes[i];
                            if (health[i] <= 0 || !lane.Unit.IsMobile) continue;
                            var route = TimedRouteFrom(lane.Unit, lane.Post.x, lane.Post.y,
                                productionFlag.CenterX, productionFlag.CenterY, boarding: true);
                            if (route != null && route.Count > 0) capture = Math.Min(capture, route[route.Count - 1].Time);
                        }
                        return CanAbsorbLoss(productionFlag, lostPower, time + capture);
                    }
                    return lost == 0 || lost < GroupScreenCost(target);
                }

                if (time >= hostileReady)
                {
                    if (focus < 0 || health[focus] <= 0 || !CanHit(focus, time, out _))
                    {
                        for (focus = 0; focus < count && (health[focus] <= 0 || !CanHit(focus, time, out _)); focus++) { }
                        if (focus == count) focus = -1;
                    }
                    if (focus >= 0 && CanHit(focus, time, out var aim))
                    {
                        var victim = attack.Lanes[focus].Unit;
                        int impact = HitStep(step, target, aim);
                        if (impact < steps)
                        {
                            double hit = ExpectedCombatFirepower(target, victim) * Math.Max(.2, target.AttackSpeed);
                            if (attack.MobileScreen && attack.Lanes[focus].Screen && victim.Behavior == null)
                            {
                                // Allow for the vehicle's sidestep during flight, keeping a margin for
                                // reaction time, scatter and turns. Still charge for subsequent shots.
                                double flight = (impact - step) * GroupForecastStep;
                                double travel = victim.UncoordinatedAiTravelSpeed * Math.Max(0, flight - tuning.Tactics);
                                double clearance = Math.Max(0, travel - world.HowitzerScatterRadius(target.Type));
                                hit *= Math.Max(.25, 1 - clearance / target.DamageRadius);
                            }
                            impacts[impact * stride + focus] += hit;
                            for (int j = 0; j < count && target.DamageRadius > 0; j++)
                            {
                                if (j == focus || health[j] <= 0) continue;
                                var pos = attack.Lanes[j].Position(impact * GroupForecastStep);
                                double distance = Math.Max(0, Math.Sqrt(SquaredDistance(aim.X, aim.Y, pos.X, pos.Y))
                                    - world.HowitzerScatterRadius(target.Type));
                                if (distance < target.DamageRadius)
                                    impacts[impact * stride + j] += target.Damage * (1 - distance / target.DamageRadius);
                            }
                        }
                        hostileReady = time + Math.Max(GroupForecastStep, target.AttackSpeed);
                    }
                }

                for (int i = 0; i < count; i++)
                {
                    var lane = attack.Lanes[i];
                    if (health[i] <= 0 || time < reload[i] || !lane.Unit.CanAttackObject(target)) continue;
                    var pos = lane.Position(time);
                    if (lane.Screen && SquaredDistance(pos.X, pos.Y, attack.TargetX, attack.TargetY) >
                        Math.Pow(lane.Unit.RangeTo(target), 2)) continue;
                    int impact = HitStep(step, lane.Unit, pos);
                    if (impact < steps)
                    {
                        double power = ExpectedCombatFirepower(lane.Unit, target);
                        if (attack.Interception || productionFlag != null)
                            foreach (var member in lane.Unit.Minions)
                                if (Alive(member) && !member.Stunned && member.CanAttackObject(target) &&
                                    ZAiGeometry.DistanceSquared(member, lane.Unit.CenterX, lane.Unit.CenterY) <= 64L * 64)
                                    power += ExpectedCombatFirepower(member, target);
                        impacts[impact * stride + count] += power * Math.Max(.2, lane.Unit.AttackSpeed);
                    }
                    reload[i] = lane.Independent ? double.PositiveInfinity : time + Math.Max(GroupForecastStep, lane.Unit.AttackSpeed);
                }
            }
            return false;

            bool CanHit(int i, double time, out (double X, double Y) point)
            {
                var lane = attack.Lanes[i];
                point = lane.Position(time);
                int reach = target.RangeTo(lane.Unit);
                var enemy = attack.EnemyAt(time);
                return target.CanAttackObject(lane.Unit) &&
                    SquaredDistance(point.X, point.Y, enemy.X, enemy.Y) <= (double)reach * reach &&
                    !world.EngageBarrierBetween(enemy.X, enemy.Y, (int)point.X, (int)point.Y) &&
                    (!target.LosActive || world.Sight.Clear(enemy.X, enemy.Y, world.Sight.ExemptOf(target),
                        (int)point.X, (int)point.Y, 0));
            }

            int HitStep(int step, ZObject shooter, (double X, double Y) point)
            {
                var enemy = attack.EnemyAt(step * GroupForecastStep);
                double distance = Math.Sqrt(SquaredDistance(enemy.X, enemy.Y, point.X, point.Y));
                return step + Math.Max(1, shooter.DamageIsMissile ?
                    (int)Math.Ceiling(distance / Math.Max(1, shooter.MissileSpeed) / GroupForecastStep) : 1);
            }
        }

        void ForecastFortInterceptionSupport(SynchronizedAttack attack, Span<double> impacts)
        {
            var target = attack.Target;
            foreach (var gun in fortCover)
            {
                if (!gun.CanAttackObject(target) || !CannonProvidesCoverage(gun, attack.TargetX, attack.TargetY) ||
                    gun.AttackObject != null && gun.AttackObject != target) continue;
                double flight = gun.DamageIsMissile
                    ? Math.Sqrt(ZAiGeometry.DistanceSquared(gun, attack.TargetX, attack.TargetY)) / Math.Max(1, gun.MissileSpeed)
                    : 0;
                double shot = Math.Max(attack.TargetArrival, gun.AiWeaponWait);
                double cycle = Math.Max(GroupForecastStep, gun.AttackSpeed);
                // A gun already targeted by the invader can contribute only before it is destroyed.
                double incomingFlight = target.DamageIsMissile
                    ? Math.Sqrt(ZAiGeometry.DistanceSquared(target, gun.CenterX, gun.CenterY)) / Math.Max(1, target.MissileSpeed)
                    : 0;
                double until = target.AttackObject == gun
                    ? target.AiWeaponWait + incomingFlight +
                        Math.Max(0, Math.Ceiling(gun.Health / Math.Max(1,
                            ExpectedCombatFirepower(target, gun) * target.AttackSpeed)) - 1) * target.AttackSpeed
                    : double.PositiveInfinity;
                for (; shot <= until; shot += cycle)
                {
                    int slot = Math.Max(1, (int)Math.Ceiling((shot + flight) / GroupForecastStep));
                    if (slot >= impacts.Length) break;
                    impacts[slot] += ExpectedCombatFirepower(gun, target) * cycle;
                }
            }
        }

        bool ContinueSynchronizedAttack(SynchronizedAttack attack)
        {
            if (world.UseAi2026FormationCommitment && attack.FormationOpportunity)
                return ContinueCommittedFormationAttack(attack);
            var target = attack.Target;
            if (attack.Fort == null && EmergencyAtHome || !Alive(target) || !enemies.Contains(target) ||
                world.Time >= attack.Deadline ||
                !attack.FormationOpportunity && world.Time > attack.StartedAt + GroupAttackHorizon + 2 ||
                attack.Interception && target.IsMoving && world.Time >= attack.StartedAt + 2 &&
                    SquaredDistance(target.PathTargetX, target.PathTargetY, attack.GoalX, attack.GoalY) > 48 * 48 ||
                !attack.Interception && SquaredDistance(target.CenterX, target.CenterY, attack.TargetX, attack.TargetY) > 58 * 58)
                return false;
            bool pending = false;
            foreach (var lane in attack.Lanes)
            {
                var unit = lane.Unit;
                if (IsFortGuard(unit)) return false;
                if (lane.Independent) continue;
                if (lane.Released)
                {
                    if (attack.Fort != null && Alive(unit) && unit.Owner == team && EngagingGroupTarget(unit, target))
                    {
                        orders.Reserve(unit.Id);
                        pending = true;
                    }
                    continue;
                }
                if (!Alive(unit) && (unit.IsRobot || lane.Screen) && lane.Started)
                {
                    lane.Released = true;
                    continue;
                }
                if (!Alive(unit) || unit.Owner != team) return false;
                if (lane.Started && unit.BehaviorDodging)
                {
                    // A projectile aimed at a screen does not invalidate the other firing lanes.
                    orders.Reserve(unit.Id);
                    pending = true;
                    continue;
                }
                if (attack.DirectVolley && lane.Started && EngagingGroupTarget(unit, target) && !WithdrawalInProgress(unit))
                {
                    orders.Reserve(unit.Id);
                    pending = true;
                    continue;
                }
                if (attack.Fort == null && IndependentGroupFire(unit, target))
                {
                    lane.Independent = true;
                    continue;
                }
                if (hitAndRunAssignments.ContainsKey(unit.Id)) return false;
                if (!CanPlanUnit(unit) || WithdrawalInProgress(unit) || HasMissionOtherThanCombat(unit)) return false;
                if (attack.DirectVolley)
                {
                    if (lane.Started && !EngagingGroupTarget(unit, target)) return false;
                    if (!ApplyGroupAttack(unit, target)) return false;
                    lane.Started = pending = true;
                    continue;
                }
                var post = lane.Post;
                bool arrived = ZAiGeometry.DistanceSquared(unit, post.x, post.y) <= 16 * 16;
                if (arrived && lane.Screen && !unit.CanAttackObject(target) &&
                    attack.Lanes.TrueForAll(other => other == lane || other.Released || other.Independent))
                {
                    if (target.WithinAttackRadius(unit)) BackOut(unit, target, requireEscape: true, anticipate: true);
                    lane.Released = true;
                    continue;
                }
                if (world.Time + ZConst.TICK * .5 < attack.StartedAt + lane.Delay && !target.WithinAttackRadius(unit))
                {
                    if (unit.Waypoints.Count != 0 && !orders.Stop(unit, target)) return false;
                    orders.Reserve(unit.Id);
                    pending = true;
                    continue;
                }
                bool earlyContact = attack.Fort == null && prioritizeArmor && IsTankThreat(target) &&
                    unit.IsRobot && IsClosingOn(unit, target) && unit.AiWeaponWait <= tuning.Tactics;
                if ((arrived || earlyContact) && unit.WithinAttackRadius(target) && SafeShot(unit, target))
                {
                    if (attack.Fort != null)
                    {
                        var engage = new ZWaypoint { mode = WpMode.Attack, refId = target.Id,
                            x = target.CenterX, y = target.CenterY, attackTo = true };
                        if (!EngagingGroupTarget(unit, target) && !orders.Send(unit, engage, urgent: true,
                            reason: "Fire in the fort interception window", objective: attack.Fort, guard: true,
                            synchronizedInterception: true)) return false;
                        orders.Reserve(unit.Id);
                    }
                    else if (!TryHitAndRunFromGroupLane(unit, target) && !ApplyGroupAttack(unit, target)) return false;
                    // The tactical planner can take over on its next review, including a reload retreat.
                    lane.Released = true;
                    continue;
                }
                if (arrived && attack.Interception && !attack.FormationOpportunity &&
                    world.Time > attack.StartedAt + attack.TargetArrival + tuning.Tactics)
                    return false;
                if (!lane.Started)
                {
                    if (arrived && !attack.Interception ||
                        !arrived && !orders.Send(unit, post, urgent: true,
                            reason: attack.FormationOpportunity ? "Take a firing lane against the pursuing unit" :
                                attack.OpeningInterception ? "Take an opening interception lane" :
                                attack.Fort == null ? "Take a separated firing lane" : "Take a fort interception lane",
                            objective: attack.Fort, guard: attack.Fort != null, synchronizedInterception: attack.Fort != null)) return false;
                    orders.Reserve(unit.Id);
                    lane.Started = true;
                }
                else if (!MaintainsDefense(unit, post))
                {
                    if (!unit.IsRobot) return false;
                    lane.Released = true;
                }
                else orders.Reserve(unit.Id);
                pending = true;
            }
            return pending || world.Time == attack.StartedAt;
        }

        void CancelSynchronizedAttack(SynchronizedAttack attack)
        {
            foreach (var lane in attack.Lanes)
            {
                var unit = lane.Unit;
                if (attack.FormationOpportunity) unit.AiWaitingForFormationVolley = false;
                if (!lane.Started || lane.Released || !Alive(unit) || IsFortGuard(unit) || !unit.CanOverwriteWP() ||
                    unit.Owner != team || unit.BehaviorDodging || !MaintainsDefense(unit, lane.Post)) continue;
                if (orders.StopForFormation(unit, attack.Target)) orders.ReleaseReservation(unit.Id);
            }
        }
    }
}

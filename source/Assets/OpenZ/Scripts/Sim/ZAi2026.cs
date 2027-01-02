using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace OpenZ.Sim
{
    /// <summary>Authoritative AI controller. Zod can forecast enemy production. All profiles submit normal game orders.</summary>
    internal sealed partial class ZAi2026
    {
        enum Tactic
        {
            ReturnFire = 40, Standoff, RoadPosition, Retarget, RetreatCover, Crossfire, DriverFlank,
            BridgeAmbush, CannonSortie, Diversion, FortAssault, FortBombardment, CraneAssault,
            Scout, DefendRepair, UseApc, RepairBridge, RaidFactory, ProductionResponse, InterdictInfrastructure,
            DuelJudgment = 80, FlagInterception = 82, HitAndRun, IsolationAngle, SynchronizedAttack, FieldInitiative,
            AnticipateContact
        }

        readonly ZWorld world;
        readonly Team team;
        readonly ZBotDifficulty level;
        readonly ZAiTuning tuning;
        readonly ZAiSight sight;
        readonly ZAiOrders orders;
        readonly ZAiTeamPlay teamPlay;
        readonly int seed;
        readonly List<ZObject> units = new List<ZObject>(), producers = new List<ZObject>(),
            forts = new List<ZObject>(), objectives = new List<ZObject>(), allies = new List<ZObject>(),
            enemies = new List<ZObject>(), infrastructure = new List<ZObject>();
        readonly Dictionary<int, Contact> contacts = new Dictionary<int, Contact>();
        readonly List<int> forgotten = new List<int>();
        IReadOnlyDictionary<int, int> assigned => orders.Assigned;
        readonly List<ZObject> group = new List<ZObject>(4);
        ZObject home, defenseFort, defenseThreat;
        ZAiTeamPlay.Threat supportFront;
        bool homeThreatened;
        int defenseCommitment, observedOpposition;
        int focusX, focusY;
        double nextTactics, nextStrategy, nextFocus, nextProduction;
        ZAiTeamPlay.Threat homeThreat;
        ZObject respondingTo;
        double respondAt;
        double fortResponseDeadline = double.PositiveInfinity;
        (ZObject Front, Team Owner, ZObject Secondary, ZObject Threat) lastProductionContext;
        bool AfterOpening => world.Time + 1e-6 >= InitialRushEnd;
        bool EmergencyAtHome => homeThreatened &&
            committedFortApproach.Unit != null &&
            (level < ZBotDifficulty.Skilled || homeThreat.Deadline <= 16);

        internal ZAi2026(ZWorld world, Team team, int seed, ZBotDifficulty level)
        {
            this.world = world;
            this.team = team;
            this.seed = seed;
            this.level = level;
            tuning = ZAiTuning.For(level);
            if (CanUseCombatTables) ZAi2026CombatTables.Warm();
            sight = new ZAiSight(world, team);
            orders = new ZAiOrders(world, team, tuning, CanSwitchFromCombatToCapture, MissionThreat);
            orders.KeepQueuedFlag = level == ZBotDifficulty.Zod;
            orders.ProtectOpeningEquipment = ProtectOpeningEquipment;
            if (level == ZBotDifficulty.Skilled) orders.AllowFieldAttack = AllowFieldAttack;
            if (level == ZBotDifficulty.Zod) orders.CanFinishAttacker = CanFinishAttacker;
            orders.CheckTerritorialRoute = CanOrderTerritorialRoute;
            orders.SetTerritorialRoute = SetTerritorialRoute;
            orders.CombatOrderAccepted = TrackHitAndRunTarget;
            orders.AllowFormationDiversion = AllowFormationDiversion;
            orders.KeepFormationOrder = HasCommittedFormation;
            orders.FormationDiversionAccepted = OnFormationDiversion;
            teamPlay = new ZAiTeamPlay(world, team);
            double openingSpread = level switch
            {
                ZBotDifficulty.Noob => 4.9,
                ZBotDifficulty.Alright => 1.1,
                ZBotDifficulty.Skilled => .18,
                _ => .08
            };
            double opening = tuning.Opening + Occasion(0, 0, 0) * openingSpread;
            int interval = (int)Math.Round(tuning.Tactics / ZConst.TICK);
            int phase = (int)team * 3 % interval;
            int firstTick = (int)Math.Ceiling(opening / ZConst.TICK);
            nextTactics = (firstTick + (phase - firstTick % interval + interval) % interval) * ZConst.TICK;
            if (level <= ZBotDifficulty.Alright && nextTactics > tuning.Opening + openingSpread)
                nextTactics -= tuning.Tactics;
        }

        internal int Actions => orders.Actions;
        internal double FirstActionAt => orders.FirstActionAt;
        internal double StrategicRatio => strategicRatio;

        // Bound speculative comparisons by simulation work, never by wall time.
        // Leave current orders, local captures and emergency responses on their normal cadence.
        int reviewSearchStart, flagReview;
        // Staggered candidate filtering is only enabled by an explicit simulation probe.
        bool LargeMatch => EstimateStrategicRoutes && world.LargeMatchReviewStride > 1;
        bool EstimateStrategicRoutes => level == ZBotDifficulty.Zod && world.SkirmishPlayerCount >= 4;
        bool SpreadReviews => LargeMatch && AfterOpening;
        double nextFortReaction;
        bool spacedReviews;
        int ReviewStride => SpreadReviews && !EmergencyAtHome ? world.LargeMatchReviewStride : 1;

        int ReviewPeriod(int normal)
        {
            int stride = ReviewStride;
            if (stride <= 1) return normal;
            int period = (normal + stride - 1) / stride;
            // Avoid starving a candidate when its planner only runs every third review.
            return period % 3 == 0 ? period + 1 : period;
        }

        bool ReviewApproach(ZObject unit, ZObject target, int x, int y, int range = 0)
        {
            if (!SpreadReviews ||
                unit.Waypoints.Count != 0 && unit.Waypoints[0].refId == target.Id) return true;
            double radius = range + 48 + 2 * RushSpeed(unit) * ZConst.ROAD_SPEED;
            if (ZAiGeometry.DistanceSquared(unit, x, y) <= radius * radius) return true;
            int period = ReviewPeriod(world.Flags.Count > 24 ? 11 : 5);
            return (unit.Id + target.Id + (int)team + flagReview) % period == 0;
        }

        bool ReviewFlagCandidate(ZObject unit, ZObject flag)
        {
            if (!LargeMatch || flagReview <= 1 || world.Pathing == null ||
                GoingToFlag(unit, flag)) return true;
            if (SpreadReviews) return ReviewApproach(unit, flag, flag.CenterX, flag.CenterY);
            if (world.Pathing.SearchesTotal - reviewSearchStart < 16) return true;
            double radius = 96 + 6 * RushSpeed(unit);
            if (ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) <= radius * radius) return true;
            // Spread remote alternatives across units and reviews. Both periods are
            // coprime to the three-review defense interval.
            int period = ReviewPeriod(world.Flags.Count > 24 ? 13 : 5);
            return (flag.Id + unit.Id + flagReview) % period == 0;
        }

        internal void Tick() => Tick(world.Events.Count);

        internal void Tick(int firstEvent)
        {
            firstCombatEvent = firstEvent;
            MaintainBridgeTrap();
            RefreshFortRushBoost();
            FireOnRockPursuers();
            ReactToStandoffShots(firstEvent);
            ObserveFortEvents(firstEvent);
            ObserveRushLosses(firstEvent);
            if (world.Time + 1e-6 < nextTactics) return;
            int stride = ReviewStride;
            // Spread the first slow review after the opening or a fort emergency.
            int delay = stride > 1 && !spacedReviews ? 1 + ((int)team - 1) % stride : stride;
            spacedReviews = stride > 1;
            double reviewInterval = level switch
            {
                ZBotDifficulty.Noob => 20,
                ZBotDifficulty.Alright => 12.5,
                _ => tuning.Tactics
            };
            nextTactics = world.Time + reviewInterval * delay;
            nextFortReaction = world.Time + tuning.Tactics;
            reviewSearchStart = world.Pathing?.SearchesTotal ?? 0;
            flagReview++;
            Observe();
            if (level == ZBotDifficulty.Noob && !AfterOpening && flagReview == 1)
            {
                // A novice sends the opening force in two waves.
                for (int i = 1; i < units.Count; i += 2) orders.Reserve(units[i].Id);
            }
            ObserveHostileApproaches();
            if (home == null) return;
            if (level == ZBotDifficulty.Zod)
            {
                ReviewFailingCrossings();
                ReviewImmediateReturnFire();
            }
            ReviewCraneAvailability();
            if (level == ZBotDifficulty.Zod) ReviewCannonCrew();
            bool reviewAvailable = BeginAvailabilityReview();
            // Capture and defense planning both need the same current production forecast.
            if (level >= ZBotDifficulty.Skilled && (StrategyDue || productionObservationChanged)) RefreshEnemyProduction();
            orders.ExpireOrderCooldowns();
            ReviewDriverLoss();
            ContinueArmorEscapes();
            ReviewRockPursuit();
            ReviewPursuitShots();
            ReviewTrailingFire();
            AvoidLethalGunPursuits();
            ReviewHoverExposure();
            ReviewLauncherApproaches();
            CoverImminentFactoryExits();
            StopWithdrawalsUnderFire();
            BeginIsolationCycle();

            ResolveRedundantFlagRuns();
            if (ReviewCrowdedField()) { ReviewSquadSpacing(); ReviewProduction(); return; }
            PlanUnitOrders();
            ResolveRedundantFlagRuns();
            AssignAvailableUnits(reviewAvailable);
            if (level == ZBotDifficulty.Zod) PlanGrenadeStops();
            ReviewSquadSpacing();
            ReviewProduction();
        }

        // A separated squad member cannot use passive fire while carrying a heavy weapon.
        void ReviewTrailingFire()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !world.UseAi2026TacticalGroups) return;
            foreach (var shooter in enemies)
            {
                var mate = shooter.AttackObject;
                if (mate == null || !mate.IsMinion || mate.Owner != team || !Alive(mate) ||
                    !shooter.IsRobot || !shooter.CanAttackObject(mate) || !shooter.WithinAttackRadius(mate) ||
                    mate.FiresOnMove || !mate.IsMoving || mate.Stunned || mate.HoldPosition || mate.SquadReturning ||
                    mate.SquadErrand != null || mate.PathInBuildingStage || mate.AttackObject != null ||
                    mate.AiWaitingForFormationVolley || mate.AiWeaponWait > 0 || !mate.CanAttackObject(shooter) ||
                    !mate.WithinAttackRadius(shooter) || !SafeShot(mate, shooter) ||
                    mate.Waypoints.Count != 1 || mate.PathMode != WpMode.Move || mate.Waypoints[0].humanOrder ||
                    mate.Waypoints[0].refId >= 0) continue;
                var leader = mate.Leader;
                if (!Alive(leader) || leader.Owner != team || leader.PathMode != WpMode.Move ||
                    leader.Waypoints[0].humanOrder || leader.Waypoints[0].refId >= 0 ||
                    leader.WithinAttackRadius(shooter) || IsFortGuard(leader) || approvedFortRush.Contains(leader.Id) ||
                    TryGetActiveWithdrawal(leader, out _) || RecedingFrom(mate, shooter)) continue;
                mate.Waypoints.Insert(0, new ZWaypoint {mode=WpMode.Attack, refId=shooter.Id,
                    x=shooter.CenterX, y=shooter.CenterY, aiPlanned=true, aiStationaryReply=true});
                mate.UpdatedWaypoints = true;
            }
        }

        bool BlastApproaching(ZObject enemy, ZObject member)
        {
            if (enemy.WithinAttackRadius(member)) return true;
            double radius = enemy.RangeTo(member) + enemy.DamageRadius;
            if (ZAiGeometry.DistanceSquared(enemy, member.CenterX, member.CenterY) > radius * radius ||
                world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, member.CenterX, member.CenterY)) return false;
            return (enemy.Dx - member.Dx) * (member.CenterX - enemy.CenterX) +
                (enemy.Dy - member.Dy) * (member.CenterY - enemy.CenterY) > 0;
        }

        bool PreserveSquadFire(ZObject member, int x, int y)
        {
            if (member.AiWaitingForFormationVolley) return false;
            var target = member.AttackObject ?? (member.PathMode is WpMode.Attack or WpMode.Agro
                ? world.Get(member.Waypoints[0].refId) : null);
            if (target != null && !member.WithinAttackRadius(target)) return false;
            foreach (var enemy in enemies)
            {
                if (!member.CanAttackObject(enemy) || !member.WithinAttackRadius(enemy) || !SafeShot(member, enemy)) continue;
                if (member.AiWeaponWait <= ZConst.TICK || !member.InPlannedReach(enemy, x, y, member.RangeTo(enemy)) ||
                    world.EngageBarrierBetween(x, y, enemy.CenterX, enemy.CenterY) ||
                    member.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(member), enemy)) return false;
                double travel = SalvageTravel(member, x, y, before: member.AiWeaponWait);
                if (travel + ZConst.TICK > member.AiWeaponWait) return false;
            }
            return true;
        }

        // A squad normally copies its leader's exact waypoint. Preserve that order
        // behind one lateral step when a visible blast can hit both robots.
        void ReviewSquadSpacing()
        {
            if (level != ZBotDifficulty.Zod) return;
            foreach (var leader in units)
            {
                if (leader.Minions.Count == 0 || leader.IsMinion) continue;
                leader.AiBlastSpacing = 0;
                if (leader.SquadReturning ||
                    leader.SquadErrand != null || leader.PathMode == WpMode.ForceMove ||
                    approvedFortRush.Contains(leader.Id) || IsFortGuard(leader)) continue;
                ZObject threat = null;
                foreach (var enemy in enemies)
                {
                    if (enemy.DamageRadius <= (threat?.DamageRadius ?? 0) || !enemy.CanAttack() || enemy.Stunned ||
                        !sight.CanSee(enemy.CenterX, enemy.CenterY, enemy.IsMobile)) continue;
                    if (leader.PathMode == WpMode.Move ? enemy.WithinAttackRadius(leader) : BlastApproaching(enemy, leader)) threat = enemy;
                    else if (leader.PathMode == WpMode.Move)
                        foreach (var mate in leader.Minions)
                            if (mate != null && Alive(mate) && mate.Owner == team && mate.PathMode == WpMode.Move &&
                                mate.Waypoints[0].Equals(leader.Waypoints[0]) && enemy.WithinAttackRadius(mate))
                            {
                                threat = enemy;
                                break;
                            }
                }
                if (threat == null) continue;
                if (leader.PathMode == WpMode.Move)
                {
                    if (leader.Waypoints[0].humanOrder) continue;
                    leader.AiBlastSpacing = threat.DamageRadius;
                    leader.AiSpacingOwner = team;
                    leader.AiBlastSpacingUntil = nextTactics;
                    continue;
                }
                foreach (var u in leader.Minions)
                {
                    if (u == null || !Alive(u) || u.Owner != team || !u.CanMove || u.Stunned || u.HoldPosition ||
                        u.SquadErrand != null || u.SquadReturning || u.PathInBuildingStage ||
                        u.Waypoints.Count > 1 || u.Waypoints.Count == 1 &&
                        (u.Waypoints[0].humanOrder || u.PathMode is not (WpMode.Move or WpMode.Attack or WpMode.Agro))) continue;
                    int r = threat.DamageRadius;
                    if (ZAiGeometry.DistanceSquared(leader, u.CenterX, u.CenterY) >= r * r) continue;
                    double dx = u.CenterX - threat.CenterX, dy = u.CenterY - threat.CenterY;
                    double length = Math.Sqrt(dx * dx + dy * dy);
                    if (length == 0) continue;
                    int sign = (u.CenterY - leader.CenterY) * dx >= (u.CenterX - leader.CenterX) * dy ? 1 : -1;
                    if (!Step(sign)) Step(-sign);

                    bool Step(int side)
                    {
                        int x = u.CenterX - (int)(side * Math.Sign(dy) * Math.Ceiling(r * Math.Abs(dy) / length));
                        int y = u.CenterY + (int)(side * Math.Sign(dx) * Math.Ceiling(r * Math.Abs(dx) / length));
                        if (!IsolationPointOnMap(x, y) || ZAiGeometry.DistanceSquared(leader, x, y) < r * r ||
                            !world.Path.DirectPathPossible(u.CenterX, u.CenterY, x, y, true, false)) return false;
                        if (!PreserveSquadFire(u, x, y)) return false;
                        foreach (var other in enemies)
                            if (other.CanAttack() && ZAiGeometry.DistanceSquared(other, x, y) <
                                ZAiGeometry.DistanceSquared(other, u.CenterX, u.CenterY) &&
                                ZAiGeometry.DistanceSquared(other, x, y) <= (double)other.RangeTo(u) * other.RangeTo(u)) return false;
                        foreach (var mate in allies)
                        {
                            if (mate == u || !mate.IsMobile) continue;
                            if (ZAiGeometry.DistanceSquared(mate, x, y) < r * r) return false;
                            if (mate.IsMinion && (mate.PathMode == WpMode.Move || mate.PathMode == WpMode.Dodge) &&
                                SquaredDistance(x, y, mate.Waypoints[0].x, mate.Waypoints[0].y) < r * r) return false;
                        }
                        foreach (var shot in world.PendingMissiles)
                            if (shot.team != team && sight.CanSee(shot.x, shot.y) &&
                                SquaredDistance(x, y, shot.x, shot.y) < shot.radius * shot.radius) return false;
                        u.Waypoints.Insert(0, new ZWaypoint { mode = WpMode.Dodge, refId = -1, x = x, y = y });
                        u.UpdatedWaypoints = true;
                        return true;
                    }
                }
            }
        }

        double nextFieldAssignment;

        bool ReviewCrowdedField()
        {
            if ((!InitialRush && !AfterOpening) || !EstimateStrategicRoutes || world.UnitObjects.Count < 40) return false;
            int mobile = 0;
            foreach (var actor in world.UnitObjects)
                if (actor.IsMobile && (!AfterOpening || !actor.IsMinion) && !actor.IsShuttle && !actor.IsFortDefender &&
                    actor.Owner != Team.Neutral && Alive(actor) && ++mobile == 40) break;
            if (mobile < 40) return false;

            if (AfterOpening)
            {
                AssessWinningEndgame();
                if (WinningEndgame) return false;
            }
            ChooseDefense();
            if (homeThreatened) PlanFortSecurity();
            StopProductionBeforeCapture();
            ReviewRangeControl();
            TakeImmediateFortOpening();
            if (world.UseAi2026GrenadeTactics) ReviewFallingGrenades();
            if (defenseThreat != null) RespondToDefense();
            if (AfterOpening)
            {
                ReviewActiveHitAndRun();
                ReviewCommittedAssaults();
                ReviewLocalArmorContact();
                PlanFortRush();
            }
            if (world.Time + 1e-6 < nextFieldAssignment) return true;
            nextFieldAssignment = world.Time + 1;
            PlanHoverCrossings();
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || unit.AttackObject != null ||
                    unit.Waypoints.Count != 0 && !IsHeadingToCapturedFlag(unit) || OpeningIdle(unit)) continue;
                ZObject best = null;
                long nearest = long.MaxValue;
                int fewest = int.MaxValue;
                foreach (var target in objectives)
                {
                    bool flag = target.Type == "flag";
                    if (flag ? world.AreAllied(team, target.Owner) :
                        !RushObjective(target) || !CanRushClaim(unit, target)) continue;
                    orders.Assigned.TryGetValue(target.Id, out int sent);
                    if (!flag && sent > 0 || sent > fewest) continue;
                    long distance = ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY);
                    if (sent == fewest && distance >= nearest ||
                        !Reachable(unit, target.CenterX, target.CenterY)) continue;
                    best = target;
                    nearest = distance;
                    fewest = sent;
                }
                if (best != null && Issue(unit, best, RushClaimMode(best), reason: "Cover an open objective")) continue;
                if (unit.Waypoints.Count == 0) TryExploreFlag(unit);
            }
            return true;
        }


        void PlanCoordinatedCombat()
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiGroups);
            if (world.UseAi2026ObservedApproaches && !EmergencyAtHome) PrepareForHostileApproaches();
            if (world.UseAi2026GrenadeTactics) ReviewGrenadeCrates();
            if (!InitialRush && world.UseAi2026TacticalGroups) PlanNearbyFormations();
            ReviewLocalCounterattacks();
            if (!prioritizeArmor) ReviewSynchronizedAttacks();
            if (world.UseAi2026TacticalGroups)
            {
                MaintainCraneScreens();
                MaintainAdvanceRallies();
                MaintainFortRedeployments();
                ReviewTacticalGroups();
            }
            ContinueCoordinatedFire();
            PlanTankRally();
            SupportEngagedTank();
            if (!InitialRush && level == ZBotDifficulty.Zod && world.Time < InitialRushEnd) RedirectOpening();
            ReviewIsolationManeuvers();
            if (level >= ZBotDifficulty.Skilled) CoordinateCombatSupport();
        }

        void ReviewAdvancesAndCaptures()
        {
            DefendThreatenedFlag();
            if (!AfterOpening && !EmergencyAtHome && defenseFort == home) RespondToDefense();
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit)) continue;
                if (level >= ZBotDifficulty.Skilled)
                {
                    if (unit.PathMode == WpMode.Attack && TryRelieveBuildingUnderFire(unit)) continue;
                    if (AvoidOverrunningContact(unit)) continue;
                }
                if (unit.PathMode is WpMode.Move or WpMode.Attack) CheckAdvance(unit);
            }
            if (world.UseAi2026ObservedApproaches && !EmergencyAtHome) ReviewObservedFlagRuns();
            PlanLocalFlagClaims();
        }

        // Skilled reviews strategy on the tactical tick, including its rounding tolerance.
        bool StrategyDue => level == ZBotDifficulty.Skilled ? world.Time + 1e-6 >= nextStrategy : world.Time >= nextStrategy;

        void PlanStrategicMissions()
        {
            if (StrategyDue)
            {
                nextStrategy = world.Time + tuning.Strategy;
                EvaluateStrategy();
            }
            if (!AfterOpening) ReviewCommittedAssaults();
            PlanEndgamePriorities();
            PlanMapObjectives();
            if (EmergencyAtHome) return;
            // In an emergency, Zod already reviewed security before the map objectives.
            if (level == ZBotDifficulty.Zod) PlanFortSecurity();
            if (world.UseAi2026TacticalGroups && level >= ZBotDifficulty.Alright)
                RedeploySurplusFortDefense();
        }

        void PlanMapObjectives()
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiTerritory);
            if (level != ZBotDifficulty.Noob) PlanRepairCapture();
            PlanFrontDefense();
            PlanHoverCrossings();
            PlanFront();
            if (level != ZBotDifficulty.Noob) PlanOpeningClaims();
        }

        void ReviewProduction()
        {
            var context = (frontFlag, frontFlag?.Owner ?? Team.Neutral, secondaryFront.Flag, defenseThreat);
            bool needsChanged = level >= ZBotDifficulty.Skilled && context != lastProductionContext;
            if (!needsChanged && world.Time < nextProduction) return;
            nextProduction = world.Time + Math.Max(.6, tuning.Tactics * 2);
            lastProductionContext = context;
            PlanProduction();
        }

        readonly HashSet<ZObject> observedThreats = new();
        int maxProjectedReach;
        const double MotionProjectionSeconds = 2;

        void Observe()
        {
            formationsReviewed = false;
            sight.Observe();
            ObserveTerritoryChanges();
            units.Clear(); producers.Clear(); forts.Clear(); objectives.Clear(); allies.Clear(); enemies.Clear(); infrastructure.Clear();
            observedFrontPressure.Clear();
            confirmedDefense.Clear();
            observedCrates.Clear();
            orders.ResetAssignments();
            home = null;
            observedOpposition = 0;
            observedThreats.Clear();
            maxProjectedReach = 0;
            foreach (var o in world.ServerActors())
            {
                if (!Alive(o))
                {
                    if (o.IsBridge && sight.CanSee(o.CenterX, o.CenterY, false)) objectives.Add(o);
                    continue;
                }
                bool own = o.Owner == team;
                if (own || o.Owner != Team.Neutral && world.AreAllied(team, o.Owner))
                {
                    if (o.IsFort)
                    {
                        forts.Add(o);
                        if (own) home = o;
                    }
                    if (o.IsUnit) allies.Add(o);
                    if (own && o.IsMobile) ObserveFlagObstruction(o);
                    if (o.Type == "radar" || o.Type == "repair") infrastructure.Add(o);
                    if (own && o.IsProducer) producers.Add(o);
                    if (own && Commandable(o))
                    {
                        units.Add(o);
                        orders.ObserveClaim(o);
                        if (level == ZBotDifficulty.Zod && o.PathMode == WpMode.Move &&
                            o.Waypoints[0].humanOrder && !o.Waypoints[0].aiPlanned) orders.Reserve(o.Id);
                    }
                    if (o.Type == "repair" || o.Type == "apc" || o.IsBridge) objectives.Add(o);
                    continue;
                }
                if (o.GhillieHiddenFrom(team) || !sight.CanSee(o.CenterX, o.CenterY, o.IsMobile)) continue;
                if (o.Type == "grenades")
                {
                    if (o.Grenades > 0 && (world.UseAi2026GrenadeTactics || level == ZBotDifficulty.Zod))
                        observedCrates.Add(o);
                    // Zod can stage supplies on a route, never select a crate as its objective.
                    if (level == ZBotDifficulty.Zod) continue;
                }
                if (o.Type == "flag" || o.Type == "grenades" || o.IsBridge || o.CanBeEntered() || o.IsFort ||
                    o.IsProducer || o.Type == "repair" || AfterOpening && IsTerritorialBuilding(o) &&
                    (o.Type != "radar" || world.EffectiveRadarLoss != OpenZ.Multiplayer.RadarLossRule.Off))
                    objectives.Add(o);
                if (o.Owner == Team.Neutral || (!o.IsUnit && o.Kind != ZKind.Building)) continue;
                if (o.IsUnit || o.IsFort) enemies.Add(o);
                if (ZWorld.CountsForElimination(o)) observedOpposition++;
                contacts.TryGetValue(o.Id, out var previous);
                if (level == ZBotDifficulty.Skilled && observedOpening && previous.Type == null &&
                    o.IsMobile && !o.IsMinion && !o.IsFortDefender && o.CanAttack())
                    newEnemyContacts.Add((o.Owner, o.Type, o.CenterX, o.CenterY, world.Time));
                var contact = new Contact(o, world.Time, o.IsUnit ? ZAiCombat.Power(o) : 0, previous);
                contacts[o.Id] = contact;
                if (o.IsUnit)
                {
                    observedThreats.Add(o);
                    double displacement = MotionProjectionSeconds * Math.Max(Math.Abs(contact.Vx), Math.Abs(contact.Vy));
                    maxProjectedReach = Math.Max(maxProjectedReach, o.NbRangeReach() + (int)Math.Ceiling(displacement));
                }
            }
            if (flankFlags.Count != 0)
            {
                departedIdleUnits.Clear();
                foreach (var (unit, leg) in flankFlags)
                    if (!Alive(unit) || unit.Owner != team || world.AreAllied(team, leg.Flag.Owner) ||
                        !MaintainsDefense(unit, leg.Post)) departedIdleUnits.Add(unit);
                foreach (var unit in departedIdleUnits) flankFlags.Remove(unit);
            }
            observedOpening = true;
            forgotten.Clear();
            foreach (var pair in contacts)
            {
                var known = pair.Value;
                if (known.SeenAt == world.Time) continue;
                if (world.Time - known.SeenAt > tuning.Memory || sight.CanSee(known.X, known.Y, known.Mobile))
                    forgotten.Add(pair.Key);
            }
            foreach (int id in forgotten) contacts.Remove(id);
        }

        void ChooseDefense()
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiDefense);
            var own = AssessHomeDefense();
            bool committed = own.Enemy != null && committedFortApproach.Unit != null;
            fortResponseDeadline = committed ? Math.Max(0, own.Deadline - 1) : double.PositiveInfinity;
            homeThreat = own;
            var help = teamPlay.Relief(forts, enemies, tuning, Occasion);
            homeThreatened = own.Enemy != null;
            supportFront = teamPlay.SupportFront(allies, enemies, level, tuning, Occasion);
            defenseFort = home;
            defenseThreat = own.Enemy;
            double defenseUrgency = own.Urgency;
            bool ownDefenseRequired = committed;
            if (help.Enemy != null && (!AfterOpening || ZAiTeamPlay.OrderThreatensFort(help.Enemy, help.Fort)) &&
                (!ownDefenseRequired || world.SkirmishAllForOne && help.Urgency > own.Urgency * 1.2))
            {
                defenseFort = help.Fort;
                defenseThreat = help.Enemy;
                defenseUrgency = help.Urgency;
                var confirmedRelief = AfterOpening ? ZAiTeamPlay.FortThreat(help.Fort, enemies, requireOrder: true) : default;
                if (confirmedRelief.Enemy != null)
                    fortResponseDeadline = Math.Min(fortResponseDeadline, Math.Max(0, confirmedRelief.Deadline - 1));
            }
            int maxDefenders = level >= ZBotDifficulty.Skilled ? 4 : level == ZBotDifficulty.Alright ? 3 : 2;
            defenseCommitment = Math.Min(maxDefenders, 1 + (int)defenseUrgency);
            if (defenseThreat == null && level >= ZBotDifficulty.Alright)
                ChooseInfrastructureDefense();

            if (!sight.ZoomLimited || world.Time >= nextFocus)
            {
                nextFocus = world.Time + tuning.Attention;
                var focus = defenseThreat ?? supportFront.Enemy ?? assaultFort ?? home;
                focusX = focus.CenterX;
                focusY = focus.CenterY;
            }
        }

        bool CanPlanUnit(ZObject unit) => !orders.IsReserved(unit.Id) && !unit.Stunned &&
            !unit.BehaviorDodging && unit.CanOverwriteWP();

        void PlanRemainingUnits()
        {
            foreach (var unit in units)
            {
                if (unit == sortieCrew || unit == diversionUnit && AssaultReady || !CanPlanUnit(unit)) continue;
                if (tuning.SalvageChance > 0 && HoldingSalvageOrder(unit)) continue;
                if (level >= ZBotDifficulty.Skilled && unit.PathMode == WpMode.None && TryRelieveBuildingUnderFire(unit))
                    continue;
                if (level == ZBotDifficulty.Zod && TryAlternateFlagRoute(unit)) continue;
                if (HandleTactics(unit) || (unit.Waypoints.Count != 0 && !IsHeadingToCapturedFlag(unit)) ||
                    HoldingFront(unit) || ScreenCovers(unit) || HoldingExit(unit) || OpeningIdle(unit)) continue;
                if (IsFormationFollower(unit)) continue;
                var objective = PickObjective(unit, out var mode);
                if (objective != null && CanReachAlternativeSooner(unit, objective) &&
                    Issue(unit, objective, mode, mode == WpMode.EnterFort ||
                        mode == WpMode.Move && level >= ZBotDifficulty.Alright && DangerousFor(objective) != null,
                        reason: "Act")) continue;
                if (unit.Waypoints.Count != 0 || TryExploreFlag(unit)) continue;
                if (AllowsTactic(Tactic.Scout, unit.Id)) TryScout(unit);
                if (unit.Waypoints.Count == 0)
                    ReviewIdleUnit(unit);
            }
        }

        bool TryRedeployIdle(ZObject unit)
        {
            bool crane = unit.Type == "crane";
            if (unit == fortReserve || unit.AttackObject != null || !crane && !unit.CanAttack()) return false;
            double best = crane ? 24 : double.PositiveInfinity;
            int bestX = 0, bestY = 0;
            ZObject bestAnchor = null, bestObjective = null;
            foreach (var ally in allies)
            {
                if (ally == unit || ally.Stunned || !ally.CanAttack() ||
                    !ally.IsMoving && ally.AttackObject == null ||
                    ally.PathMode is not (WpMode.Move or WpMode.Attack or WpMode.Agro)) continue;
                long distance = ZAiGeometry.DistanceSquared(unit, ally.CenterX, ally.CenterY);
                if (distance < (crane ? 64L * 64 : 110L * 110) || distance > 600L * 600) continue;
                var target = ally.Waypoints.Count != 0 ? world.Get(ally.Waypoints[0].refId) : ally.AttackObject;
                if (world.UseAi2026TacticalGroups && !EmergencyAtHome)
                {
                    // A support order, retreat or defensive post must not become the leader of another advance.
                    if (ally.AttackObject == null && (target == null || world.AreAllied(team, target.Owner) ||
                        target.Type != "flag" && ally.PathMode != WpMode.Attack) ||
                        ally == fortReserve || WithdrawalInProgress(ally) || fortRedeployments.ContainsKey(ally) ||
                        advanceRallies.ContainsKey(ally) || AwaitingAdvanceSupport(ally)) continue;
                }
                if (!TryRendezvousAlongRoute(unit, ally, hostile: false, best, out var post, out double eta, out _, out _) ||
                    eta >= best || world.UseAi2026TacticalGroups && !CanStageWithCover(unit, post.x, post.y, eta)) continue;
                best = eta;
                bestX = post.x;
                bestY = post.y;
                bestAnchor = ally;
                bestObjective = ally.AttackObject ?? target;
            }
            if (!double.IsFinite(best) ||
                bestAnchor == null || !IssueMissionRally(unit, ZWaypoint.Move(bestX, bestY), bestObjective,
                    crane ? "Join the advance to draw fire with the crane" : "Reinforce an allied advance")) return false;
            if (world.UseAi2026TacticalGroups && bestObjective != null)
                advanceRallies[unit] = (bestAnchor, bestObjective, unit.Waypoints[0], world.Time + best + 3, world.Time + 2);
            return true;
        }

        bool IsHeadingToCapturedFlag(ZObject unit)
        {
            if (level != ZBotDifficulty.Zod || unit.AttackObject != null || unit.Waypoints.Count != 1) return false;
            var order = unit.Waypoints[0];
            return order.mode == WpMode.Move && order.refId >= 0 &&
                world.Get(order.refId) is ZObject flag && flag.Type == "flag" &&
                world.AreAllied(team, flag.Owner) &&
                ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 160L * 160;
        }

        bool CanReachAlternativeSooner(ZObject unit, ZObject target)
        {
            if (unit.Waypoints.Count == 0) return true;
            var order = unit.Waypoints[0];
            double latest = SalvageTravel(unit, order.x, order.y) - 2;
            return double.IsFinite(SalvageTravel(unit, target.CenterX, target.CenterY, before: latest));
        }

        bool OpeningIdle(ZObject unit)
        {
            if (tuning.IdleChance == 0 || level >= ZBotDifficulty.Skilled || unit.AttackObject != null) return false;
            // Unit IDs are stable for the lifetime of a match. A wait is rolled once for a newly seen unit.
            if (!firstReady.TryGetValue(unit.Id, out double readyAt))
            {
                double mapFactor = Math.Min(2, Math.Max(1, Math.Max(world.Map.WidthPix, world.Map.HeightPix) / 1800d));
                double longest = level == ZBotDifficulty.Noob ? 4 : 2;
                double shortest = level == ZBotDifficulty.Noob ? 3 : 1.5;
                readyAt = world.Time;
                if (world.Time >= 20 && Occasion(unit.Id, 0, 1) < tuning.IdleChance)
                    readyAt += mapFactor * (shortest + Occasion(unit.Id, 0, 2) * longest);
                firstReady[unit.Id] = readyAt;
            }
            return world.Time < readyAt;
        }

        readonly Dictionary<int, double> firstReady = new Dictionary<int, double>();

        bool Reachable(ZObject unit, int x, int y, int radius = 0)
        {
            if (x < 0 || y < 0 || x >= world.Map.WidthPix || y >= world.Map.HeightPix) return false;
            using (world.Path.Kind(world.GridKindOf(unit)))
            {
                var reach = world.Pathing?.Reach;
                bool robot = unit.IsRobot, explosives = unit.HasExplosives();
                int component = reach?.UnitComp(unit, explosives) ?? -1;
                if (component < 0)
                    return world.Path.ShouldBeAbleToMoveTo(unit.LocX + 8, unit.LocY + 8, x, y, robot);
                return reach.PointOk(x, y, robot, explosives, component) ||
                    radius > 0 && reach.Nearest(x, y, robot, explosives, component, out _, out _, radius);
            }
        }

        bool Issue(ZObject unit, ZObject target, WpMode mode, bool mayGroup = false, bool urgent = false,
            [CallerMemberName] string reason = "", bool suicide = false)
        {
            if (orders.IsReserved(unit.Id)) return false;
            int x = target.CenterX, y = target.CenterY;
            if (mode == WpMode.EnterFort &&
                (!CanOrderFortEntry(unit, target) || !target.GetCreationMovePoint(out x, out y))) return false;
            if (mode == WpMode.Move && !CanMoveToObjective(unit, target, x, y, urgent)) return false;
            if (mode == WpMode.Attack && !CanAttackObjective(unit, target, x, y, urgent)) return false;
            if (AfterOpening && mode == WpMode.CraneRepair && target.IsBridge && !CanSafelyReopenBridge(unit, target, out _))
                return false;
            var wp = new ZWaypoint { mode = mode, refId = target.Id, x = x, y = y,
                attackTo = mode == WpMode.Attack };
            if (urgent || !mayGroup || level == ZBotDifficulty.Noob ||
                (target.Type != "flag" && mode != WpMode.EnterFort))
                return orders.Send(unit, wp, urgent, reason, suicide: suicide);

            group.Clear();
            group.Add(unit);
            int limit = level == ZBotDifficulty.Alright ? 2 : level == ZBotDifficulty.Skilled ? 3 : 4;
            foreach (var other in units)
            {
                if (group.Count >= limit) break;
                if (other == unit || other == sortieCrew || other == diversionUnit && AssaultReady ||
                    other.IsRobot != unit.IsRobot || orders.IsReserved(other.Id) ||
                    mode == WpMode.EnterFort && (!EligibleAssault(other) || !CanOrderFortEntry(other, target)) || OpeningIdle(other) ||
                    other.Stunned || other.BehaviorDodging || other.Waypoints.Count != 0 || other.AttackObject != null ||
                    ZAiGeometry.DistanceSquared(other, unit.CenterX, unit.CenterY) > 100L * 100 ||
                    InWithdrawalArea(other, x, y) ||
                    !Reachable(other, x, y, 4)) continue;
                if (target.Type == "flag" &&
                    !CanCompleteFlagRun(other, target, SalvageTravel(other, x, y, boarding: true))) continue;
                group.Add(other);
            }
            return orders.Send(group, wp, reason) > 0;
        }

        bool CanMoveToObjective(ZObject unit, ZObject target, int x, int y, bool urgent)
        {
            if (!urgent && RepeatsStoppedApproach(unit, target.Id, x, y)) return false;
            if (urgent && EmergencyAtHome) return true;
            if (target.Type != "flag") return ThreatAlongMove(unit, x, y) == null;
            return world.AreAllied(team, target.Owner) ||
                CanReachTerritory(unit, target, x, y, out double eta) && CanCompleteFlagRun(unit, target, eta);
        }

        bool CanAttackObjective(ZObject unit, ZObject target, int x, int y, bool urgent)
        {
            if (target.IsFort)
            {
                var (fortFireX, fortFireY) = unit.WithinAttackRadius(target)
                    ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
                if (!CanBombardFortFrom(unit, target, fortFireX, fortFireY)) return false;
            }
            if (level == ZBotDifficulty.Zod && target.IsBridge) return CanCutBridge(unit, target, out _);
            if (UnsupportedRobotChase(unit, target)) return false;
            bool approaching = !urgent && !unit.WithinAttackRadius(target);
            if (approaching && RepeatsStoppedApproach(unit, target.Id, x, y)) return false;
            if ((AfterOpening ? IsTerritorialBuilding(target) : target.IsProducer && !target.IsFort) &&
                !CanBombardSafely(unit, target)) return false;
            if (!approaching || !target.IsMobile || target.WithinAttackRadius(unit)) return true;
            var (fireX, fireY) = FiringApproach(unit, target);
            return ThreatAlongMove(unit, fireX, fireY, includeFixed: false) == null;
        }

        bool IssueMove(ZObject unit, int x, int y, [CallerMemberName] string reason = "", ZObject objective = null) =>
            !RepeatsStoppedApproach(unit, -1, x, y) &&
            orders.Send(unit, ZWaypoint.Move(x, y), reason: reason, objective: objective);

        bool AllowFieldAttack(ZObject unit, ZObject target) =>
            homeThreatened || EmergencyAtHome || WinningEndgame || IsFortGuard(unit) ||
            target == defenseThreat || EngagingGroupTarget(unit, target) || IsFinishingTarget(unit, target) ||
            hitAndRunAssignments.ContainsKey(unit.Id) ||
            AllowsTactic(Tactic.FieldInitiative, unit.Id, (target.Leader ?? target).Id);

        // Keep the same decision across repeated reviews of the same opportunity.
        bool AllowsTactic(Tactic tactic, int actor, int target = 0)
        {
            double chance = level != ZBotDifficulty.Skilled ? tuning.AdvancedTacticChance : tactic switch
            {
                Tactic.HitAndRun => 0.4,
                Tactic.Standoff or Tactic.IsolationAngle => 0.25,
                Tactic.Crossfire or Tactic.SynchronizedAttack => 0.45,
                Tactic.DriverFlank => 0.4,
                Tactic.Diversion => .20,
                Tactic.RoadPosition => .75,
                Tactic.FieldInitiative => .30,
                Tactic.AnticipateContact => .20,
                Tactic.DuelJudgment => tuning.DuelJudgmentChance,
                _ => tuning.AdvancedTacticChance
            };
            return chance == 1 || chance > 0 && Occasion(actor, target, (int)tactic) < chance;
        }

        double Occasion(int a, int b, int use)
        {
            unchecked
            {
                uint value = (uint)seed ^ (uint)a * 0x9E3779B9u ^ (uint)b * 0x85EBCA6Bu ^ (uint)use * 0xC2B2AE35u;
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                return value / 4294967296d;
            }
        }

        internal static bool Alive(ZObject o) => o != null && !o.Destroyed && o.KillAt < 0;
        static bool Commandable(ZObject o) => !o.GhillieLocked && o.CanMove && !o.IsMinion && !o.IsFortDefender && !o.EvilGuarding &&
            !o.IsShuttle && !o.UnmannedHeld && !o.DoAutoRepair;

        readonly struct Contact
        {
            internal readonly string Type;
            internal readonly int X, Y, Speed, AttackRange;
            internal readonly double SeenAt, Power, Vx, Vy, PreviousVx, PreviousVy, HeadingSince;
            internal readonly bool Mobile, Producer;
            internal Contact(ZObject o, double now, double power, Contact previous)
            {
                Type = o.Type; X = o.CenterX; Y = o.CenterY;
                Speed = o.MoveSpeed; AttackRange = o.AttackRadius; Mobile = o.IsMobile; Producer = o.IsProducer;
                SeenAt = now; Power = power;
                double dt = now - previous.SeenAt;
                Vx = Mobile && previous.Type != null && dt > 0 && dt <= 2 ? (X - previous.X) / dt : 0;
                Vy = Mobile && previous.Type != null && dt > 0 && dt <= 2 ? (Y - previous.Y) / dt : 0;
                PreviousVx = previous.Vx;
                PreviousVy = previous.Vy;
                HeadingSince = Vx * PreviousVx + Vy * PreviousVy > 0 ? previous.HeadingSince : now;
            }
        }
    }
}

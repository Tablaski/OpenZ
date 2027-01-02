namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        // Per controller so the previous policy can play the same opponent in either seat.
        internal bool GradedContinuity { get; set; } = true;

        readonly System.Collections.Generic.Dictionary<ZObject, double> armorEscapes = new();

        void ContinueArmorEscapes()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !world.UseAi2026TacticalGroups) return;
            foreach (var e in enemies)
            {
                if (sight.HasLimitedInformation || !IsTankThreat(e) || e.PathMode is not (WpMode.Attack or WpMode.Agro) ||
                    world.Get(e.Waypoints[0].refId) is not ZObject lead || lead.Owner != team ||
                    !Eligible(lead) || !Free(lead) || !IsClosingOn(lead, e)) continue;
                var mate = units.Find(v => v != lead && Eligible(v) && ZAiGeometry.Distance(lead, v) <= 96);
                if (mate == null) continue;
                if (SeekArmorExit(lead, true)) armorEscapes[lead] = world.Time + 10;
                if (Free(mate) && SeekArmorExit(mate, true)) armorEscapes[mate] = world.Time + 10;

                bool Eligible(ZObject u) => u.Type is "light" or "medium" && LethalContact(u, e) &&
                    !u.WithinAttackRadius(e) && ZAiGeometry.Distance(u, e) <= e.RangeTo(u) + 96;
                bool Free(ZObject u) => CanPlanUnit(u) && !IsFortGuard(u) && !armorEscapes.ContainsKey(u) &&
                    (u.Waypoints.Count == 0 || TryGetActiveWithdrawal(u, out _));
            }
            if (armorEscapes.Count == 0) return;
            foreach (var u in new System.Collections.Generic.List<ZObject>(armorEscapes.Keys))
            {
                if (!Alive(u) || u.Owner != team || EmergencyAtHome || world.Time >= armorEscapes[u] ||
                    !enemies.Exists(e => LethalContact(u, e) && ZAiGeometry.Distance(u, e) <= e.RangeTo(u) + 96))
                {
                    armorEscapes.Remove(u);
                    continue;
                }
                if (!CanPlanUnit(u)) continue;
                if (u.PathMode == WpMode.Move && TryGetActiveWithdrawal(u, out _))
                {
                    var post = u.Waypoints[0];
                    if (ZAiGeometry.DistanceSquared(u, post.x, post.y) <= 8 * 8) SeekArmorExit(u, true);
                    orders.Reserve(u.Id);
                    continue;
                }
                if (!SeekArmorExit(u)) armorEscapes.Remove(u);
            }
        }

        static bool LethalContact(ZObject u, ZObject enemy) => enemy.CanAttack() && !enemy.Stunned &&
            enemy.Damage >= u.Health && enemy.CanAttackObject(u);

        bool SeekArmorExit(ZObject u, bool extend = false)
        {
            if (!extend && u.Waypoints.Count != 0 && (u.PathMode != WpMode.Agro || u.Waypoints.Count != 1 ||
                u.Waypoints[0].playerGiven)) return false;
            double best = double.NegativeInfinity;
            int destX = 0, destY = 0;
            ZObject threat = null;
            for (int step = 92; step >= 23; step /= 2)
            for (int i = 0; i < 16; i++)
            {
                double angle = i * System.Math.PI / 8;
                int x = u.CenterX + (int)(step * System.Math.Cos(angle));
                int y = u.CenterY + (int)(step * System.Math.Sin(angle));
                double margin = double.PositiveInfinity;
                ZObject nearest = null;
                foreach (var e in enemies)
                {
                    if (!LethalContact(u, e)) continue;
                    double gap = System.Math.Sqrt(ZAiGeometry.DistanceSquared(e, x, y)) - e.RangeTo(u);
                    if (gap < margin) { margin = gap; nearest = e; }
                }
                if (nearest == null || margin <= 0 || !Reachable(u, x, y)) continue;
                var route = MeasureObjectiveRoute(u, x, y, boarding: false, precise: true);
                if (route == null || route.Count == 0) continue;
                double remaining = 23;
                double trialX = u.CenterX, trialY = u.CenterY;
                foreach (var point in route)
                {
                    double dx = point.X - trialX, dy = point.Y - trialY;
                    double length = System.Math.Sqrt(dx * dx + dy * dy);
                    if (length <= 0) continue;
                    double take = System.Math.Min(remaining, length);
                    trialX += dx * take / length;
                    trialY += dy * take / length;
                    remaining -= take;
                    if (remaining <= 0) break;
                }
                double initial = double.PositiveInfinity;
                foreach (var e in enemies)
                {
                    if (!LethalContact(u, e)) continue;
                    double current = ZAiGeometry.Distance(u, e);
                    double gap = System.Math.Sqrt(ZAiGeometry.DistanceSquared(e, (int)trialX, (int)trialY));
                    if (gap < System.Math.Min(current, e.RangeTo(u))) { initial = double.NegativeInfinity; break; }
                    initial = System.Math.Min(initial, gap - e.RangeTo(u));
                }
                foreach (var other in armorEscapes.Keys)
                {
                    if (other == u || other.PathMode != WpMode.Move) continue;
                    var post = other.Waypoints[0];
                    double gap = System.Math.Sqrt(SquaredDistance((int)trialX, (int)trialY, post.x, post.y));
                    initial -= System.Math.Max(0, nearest.DamageRadius - gap);
                }
                if (initial <= best || !Reachable(u, (int)trialX, (int)trialY)) continue;
                best = initial;
                threat = nearest;
                destX = (int)trialX;
                destY = (int)trialY;
            }
            if (threat == null || !orders.SendFormationOrder(u, ZWaypoint.Move(destX, destY),
                "Withdraw a fragile tank pair", withdrawal: true)) return false;
            u.Disengage();
            TrackWithdrawalMove(u, threat);
            orders.Reserve(u.Id);
            return true;
        }

        // Use the nearby reserve only when both vehicles can take the same fight.
        void ReviewLocalArmorContact()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !world.UseAi2026TacticalGroups) return;
            foreach (var target in enemies)
            {
                if (!IsTankThreat(target) || !target.CanAttack() || target.Stunned) continue;
                ZObject anchor = null, helper = null;
                bool engaged = false, supported = false;
                foreach (var u in units)
                {
                    if (!IsTankThreat(u) || !u.CanAttackObject(target) ||
                        ZAiGeometry.Distance(u, target) > u.RangeTo(target) + 96) continue;
                    if (u.Type == "heavy") { supported = true; break; }
                    if (helper != null || u.Type is not ("light" or "medium") || !CanPlanUnit(u) || IsFortGuard(u) ||
                        HasCommittedFormation(u) || HasMissionOtherThanCombat(u) || HoldingSalvageOrder(u) ||
                        ClosingOnProductionFlag(u) || u.AttackObject != null && u.AttackObject != target &&
                        u.WithinAttackRadius(u.AttackObject)) continue;
                    if (anchor == null) anchor = u;
                    else helper = u;
                    if (target.WithinAttackRadius(u) || u.WithinAttackRadius(target) || IsClosingOn(u, target) ||
                        ZAiGeometry.Distance(u, target) < target.RangeTo(u) + 48) engaged = true;
                }
                if (anchor == null || supported) continue;
                if (helper == null)
                {
                    if (target.Type == "heavy" && IsClosingOn(anchor, target) &&
                        !target.WithinAttackRadius(anchor) && (AlreadyRetreating(anchor, target) ||
                        TryRetreat(anchor, target, true, anticipate: true, reduceExposure: true))) orders.Reserve(anchor.Id);
                    continue;
                }
                if (!engaged || target.Type == "heavy") continue;
                var order = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = target.CenterX, y = target.CenterY };
                const string reason = "Join nearby armor against an immediate threat";
                if (!Ready(anchor) || !Ready(helper)) continue;
                if (anchor.Health <= target.Damage && helper.Health <= target.Damage &&
                    target.CanAttackObject(anchor) && target.CanAttackObject(helper))
                {
                    double hostile = System.Math.Min(Launch(target, anchor), Launch(target, helper));
                    if (double.IsFinite(hostile) && hostile < System.Math.Min(Launch(anchor, target), Launch(helper, target)))
                    {
                        Disengage(anchor);
                        Disengage(helper);
                        continue;
                    }
                }

                double Launch(ZObject shooter, ZObject victim) => TimeToFire(shooter, victim, 6, rangeMargin: 0);
                void Disengage(ZObject u)
                {
                    if (SeekArmorExit(u))
                    {
                        armorEscapes[u] = world.Time + 10;
                        return;
                    }
                    if (AlreadyRetreating(u, target) || TryRetreat(u, target, true, anticipate: true, reduceExposure: true) ||
                        u.PathMode == WpMode.Agro && u.Waypoints.Count == 1 && !u.Waypoints[0].playerGiven &&
                        u.Waypoints[0].refId == target.Id && orders.StopForFormation(u, target)) orders.Reserve(u.Id);
                }
                if (Commit(anchor) && Commit(helper)) PlanScoutCapture(target, anchor, helper);

                bool Ready(ZObject u) => !WithdrawalInProgress(u) && SafeShot(u, target) &&
                    GroupApproachEstimate(u, target, 6) <= 6 && (SalvageOrder(u, target, WpMode.Attack) ||
                    orders.SendFormationOrder(u, order, reason, validateOnly: true));
                bool Commit(ZObject u)
                {
                    if (!SalvageOrder(u, target, WpMode.Attack) && !orders.SendFormationOrder(u, order, reason)) return false;
                    orders.Reserve(u.Id);
                    return true;
                }
            }
        }

        // A fast interceptor already closing on a column takes precedence over a remote target.
        void ReviewFlankInterception()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !world.UseAi2026TacticalGroups) return;
            foreach (var enemy in enemies)
            {
                if (enemy.Type != "jeep" || !enemy.CanAttack() || enemy.Stunned) continue;
                foreach (var unit in units)
                {
                    if (!IsTankThreat(unit) || !CanPlanUnit(unit) || IsFortGuard(unit) ||
                        hitAndRunAssignments.ContainsKey(unit.Id) ||
                        HasMissionOtherThanCombat(unit) || ClosingOnProductionFlag(unit) || WithdrawalInProgress(unit) ||
                        unit.AttackObject != null && unit.WithinAttackRadius(unit.AttackObject) ||
                        ZAiGeometry.Distance(unit, enemy) > unit.RangeTo(enemy) + 32 ||
                        !IsClosingOn(unit, enemy) || !SafeShot(unit, enemy) || !unit.CanAttackObject(enemy) ||
                        !units.Exists(ally => ally != unit && ally.CanAttackObject(enemy) &&
                            ZAiGeometry.Distance(ally, unit) < 160)) continue;
                    if (orders.SendFormationOrder(unit, new ZWaypoint { mode = WpMode.Attack, refId = enemy.Id,
                        x = enemy.CenterX, y = enemy.CenterY, attackTo = true }, "Stop the flanking vehicle"))
                        orders.Reserve(unit.Id);
                }
            }
        }

        // A faster idle vehicle can reach a disputed flag before the original runner.
        // Leave multi-stop routes intact and commit the replacement before releasing the runner.
        void RelieveSlowCapture()
        {
            if (!InitialRush || EmergencyAtHome) return;
            foreach (var runner in units)
            {
                if (runner.Waypoints.Count != 1 || runner.PathMode != WpMode.Move ||
                    world.Get(runner.Waypoints[0].refId) is not { Type: "flag", Owner: Team.Neutral } flag ||
                    !world.CanCaptureFlag(team, flag) || runner.HumanDirectOrder || runner.AttackObject != null ||
                    WithdrawalInProgress(runner) || !assigned.TryGetValue(flag.Id, out int n) || n != 1) continue;
                foreach (var unit in units)
                {
                    if (unit.Kind != ZKind.Vehicle || unit.UncoordinatedAiTravelSpeed <= runner.UncoordinatedAiTravelSpeed ||
                        unit.Waypoints.Count != 0 || unit.HumanDirectOrder || !AvailableFlagRunner(unit) ||
                        InWithdrawalArea(unit, flag.CenterX, flag.CenterY) ||
                        ZAiGeometry.Distance(unit, flag) >= ZAiGeometry.Distance(runner, flag) ||
                        !CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double eta) ||
                        SalvageTravel(runner, flag.CenterX, flag.CenterY, boarding: true, before: eta + 3) < eta + 3 ||
                        CaptureDetourExposesDriver(unit, flag, eta) || !CanCompleteFlagRun(unit, flag, eta) ||
                        RouteDamage(unit, flag.CenterX, flag.CenterY, eta + 1) >= unit.Health * .25) continue;
                    if (!Issue(unit, flag, WpMode.Move, urgent: true, reason: "Relieve a slower runner on a neutral flag")) continue;
                    if (runner.Waypoints.Count == 1) orders.Stop(runner, null);
                    break;
                }
            }
        }

        bool IncomingArmorDuel()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !world.UseAi2026TacticalGroups) return false;
            if (armorSupport.Target != null && EngagingGroupTarget(armorSupport.Target, armorSupport.Anchor)) return true;
            foreach (var enemy in enemies)
            {
                if (!IsTankThreat(enemy) || !enemy.CanAttack()) continue;
                foreach (var lead in units)
                    if (IsTankThreat(lead) && EngagingGroupTarget(enemy, lead) &&
                        ZAiGeometry.Distance(lead, enemy) <= 2 * enemy.RangeTo(lead)) return true;
            }
            return false;
        }

        void PlanUnitOrders()
        {
            bool afterOpening = AfterOpening;
            if (afterOpening || level == ZBotDifficulty.Zod) StopProductionBeforeCapture();
            ChooseDefense();
            AssessWinningEndgame();
            ReviewUnsupportedGunOrders();
            ProtectGateColumn();
            ReviewSquadFinishes();
            ReviewConvergingArmor();
            ReviewArmorBalance();
            ReviewHuntedSquads();
            ReviewRushRelief();
            ReviewIsolatedArmor();
            ReviewClosingArmorInterceptions();
            ReviewRangeControl();
            // With territory to spare, evaluate supporting fire before committing tanks to a bridge raid.
            bool supportArmor = afterOpening && !EmergencyAtHome && world.UseAi2026TacticalGroups &&
                world.TeamFlagFraction(team) > .5 && enemies.Exists(IsTankThreat);
            prioritizeArmor = supportArmor && level >= ZBotDifficulty.Skilled;

            bool assistDuel = !supportArmor && IncomingArmorDuel();
            if (!supportArmor && !assistDuel) armorSupport = default;
            if (level == ZBotDifficulty.Zod && world.UseAi2026TacticalGroups && world.UseAi2026ObservedApproaches)
                PrepareRobotCounterfire();
            if (!afterOpening && level == ZBotDifficulty.Noob) AssignOpeningCrews();
            if (level == ZBotDifficulty.Zod && !sight.HasLimitedInformation && !EmergencyAtHome &&
                (flagDefense.Enemy != null || enemies.Exists(e => e.Waypoints.Count != 0 &&
                    e.PathMode is WpMode.Move or WpMode.ForceMove &&
                    world.Get(e.Waypoints[0].refId) is { Type: "flag" } flag && flag.Owner == team)))
                DefendThreatenedFlag();
            RelieveSlowCapture();
            ResumeInterruptedCaptures();
            RefreshNearbyFormations();
            ReviewFlagExits();
            ReviewSupportedWithdrawals();
            if (afterOpening) ReviewCommittedAssaults();
            if (GradedContinuity) ReviewTimeCriticalCaptures();
            TakeImmediateFortOpening();
            PlanAlliance();
            if (level == ZBotDifficulty.Skilled) AssignFieldDuels();
            if (GradedContinuity && level == ZBotDifficulty.Zod) orders.CompareClaims ??= CompareClaims;
            PlanFortRush();
            if (world.UseAi2026GrenadeTactics) ReviewFallingGrenades();
            if (!EmergencyAtHome) ClearBlockedFlagApproaches();
            if (afterOpening && level == ZBotDifficulty.Zod && !EmergencyAtHome)
                PrioritizeNearbyFreeFlags();
            // Give viable firing lanes priority over a transit detour around the last tank.
            var lastArmor = prioritizeArmor && level == ZBotDifficulty.Zod && units.Exists(u => u.IsRobot && u.HasExplosives())
                ? LastMobileOpponent() : null;
            if (lastArmor != null)
            {
                ReviewSynchronizedAttacks();
                ReviewClosingVolley(lastArmor);
            }
            if (level == ZBotDifficulty.Zod && world.UseAi2026TacticalGroups && !EmergencyAtHome)
            {
                if (afterOpening) ReviewProductionGuns();
                if (afterOpening && world.UseAi2026ObservedApproaches) ReviewRobotTransit();
                ReviewUnsupportedRobotAdvances();
                if (WinningEndgame && AllFlagsControlled) PressFortGuns();
            }
            ReviewCommittedFormationAttacks();
            if (afterOpening && !EmergencyAtHome) ReviewJeepUpgrades();

            KeepScoutBypass();
            if (supportArmor || assistDuel)
            {
                if (assistDuel) prioritizeArmor = true;
                ReviewArmorSupport(assistDuel);
                if (assistDuel) prioritizeArmor = false;
                if (armorSupport.Target != null) StageArmorSupport();
            }
            if (prioritizeArmor && lastArmor == null) ReviewSynchronizedAttacks();
            if (!supportArmor)
            {
                ReviewFlankInterception();
                ReviewLocalArmorContact();
            }
            PlanStrategicBridgeCut();
            if (standingFortReserve) OrderFortReserve();
            if (world.UseAi2026GrenadeTactics && !EmergencyAtHome && observedCrates.Count > 0)
                RecoverStalledPickups();
            ReviewInterceptableObjectiveRoutes();

            ReviewHunting();
            ReviewActiveHitAndRun();
            if (afterOpening) PlanMiddleGamePriorities();

            // Continuing local maneuvers and assigning new objectives share the same reservations.
            CoverRetreatingVehicle();
            if (!afterOpening && (EmergencyAtHome || defenseFort != home)) RespondToDefense();
            if (afterOpening)
            {
                if (!EmergencyAtHome) ResumeInterruptedAttacks();
            }
            else if (InitialRush) PlanRushPriorities();

            if (afterOpening) PlanProductionRaids();
            PlanCoordinatedCombat();
            if (afterOpening) RespondToDefense();
            if (world.UseAi2026TacticalGroups) MaintainCoveredRegroups();
            ReviewAdvancesAndCaptures();
            PlanStrategicMissions();
            PlanHitAndRun();
            PlanRemainingUnits();
        }

        void PlanMiddleGamePriorities()
        {
            ReviewStandoffReloads();
            if (!sight.HasLimitedInformation && observedOpposition == 1)
                foreach (var unit in units)
                    if (CanPlanUnit(unit) && unit.CanAttack() && !HasMissionOtherThanCombat(unit) &&
                        TryFinishOpposition(unit, VictoryTarget.LastEnemy)) break;
            foreach (var unit in units)
                if (CanPlanUnit(unit) && unit.CanAttack() && !HasMissionOtherThanCombat(unit))
                    TryFinishOpposition(unit, VictoryTarget.Fort);
            PlanSalvage(contestedOnly: true);
            ProtectTimelyFlagRuns();
            CaptureFlagAlongRoutineBoarding();
            PlanFlagOpportunities(FlagOpportunity.SafeExit);
            PlanLowRiskFights();
            PlanFlagOpportunities(FlagOpportunity.Contested);
            PlanAdjacentBuildingRaids();
        }

        // A winning position favors these missions. Immediate opportunities are checked in every phase.
        void PlanEndgamePriorities()
        {
            bool expert = level == ZBotDifficulty.Zod;
            bool immediateFinish = expert && PlanEndgame(6);
            if (!expert)
            {
                PlanFortSecurity();
                TryTakeOpenFort();
            }
            if (tuning.AdvancedTacticChance > 0)
            {
                if (!expert) ManageCrewSortie();
                TryDiversion();
            }
            if (tuning.SalvageChance > 0) PlanSalvage();
            if (!expert) return;
            if (!immediateFinish && !PlanEndgame(18)) TryTakeOpenFort();
            // Give the timed assault a chance to launch before siege positions claim the whole force.
            if (!homeThreatened && AssaultReady && world.Time < assaultUntil)
                foreach (var unit in units)
                    if (CanPlanUnit(unit) && unit != sortieCrew && unit != diversionUnit &&
                        !IsFortGuard(unit) && !WithdrawalInProgress(unit) && !HoldingSalvageOrder(unit))
                        TryAssault(unit);
            PlanRangedFinish();
            if (EmergencyAtHome) PlanFortSecurity();
        }
    }
}

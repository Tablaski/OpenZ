namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        // Per controller so the previous policy can play the same opponent in either seat.
        internal bool GradedContinuity { get; set; } = true;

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

        void PlanUnitOrders()
        {
            bool afterOpening = AfterOpening;
            if (afterOpening || level == ZBotDifficulty.Zod) StopProductionBeforeCapture();
            ChooseDefense();
            AssessWinningEndgame();
            ProtectGateColumn();
            ReviewRangeControl();
            // With territory to spare, evaluate supporting fire before committing tanks to a bridge raid.
            bool supportArmor = afterOpening && !EmergencyAtHome && world.UseAi2026TacticalGroups &&
                world.TeamFlagFraction(team) > .5 && enemies.Exists(IsTankThreat);
            prioritizeArmor = supportArmor && level >= ZBotDifficulty.Skilled;

            if (!supportArmor) armorSupport = default;
            if (level == ZBotDifficulty.Zod && world.UseAi2026TacticalGroups && world.UseAi2026ObservedApproaches)
                PrepareRobotCounterfire();
            if (!afterOpening && level == ZBotDifficulty.Noob) AssignOpeningCrews();
            if (level == ZBotDifficulty.Zod && !sight.HasLimitedInformation && !EmergencyAtHome &&
                (flagDefense.Enemy != null || enemies.Exists(e => e.Waypoints.Count != 0 &&
                    e.PathMode is WpMode.Move or WpMode.ForceMove &&
                    world.Get(e.Waypoints[0].refId) is { Type: "flag" } flag && flag.Owner == team)))
                DefendThreatenedFlag();
            ResumeInterruptedCaptures();
            RefreshNearbyFormations();
            ReviewFlagExits();
            ReviewSupportedWithdrawals();
            if (afterOpening) ReviewCommittedAssaults();
            if (GradedContinuity) ReviewTimeCriticalCaptures();
            TakeImmediateFortOpening();
            PlanAlliance();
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
            if (supportArmor)
            {
                ReviewArmorSupport();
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
                ManageCrewSortie();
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

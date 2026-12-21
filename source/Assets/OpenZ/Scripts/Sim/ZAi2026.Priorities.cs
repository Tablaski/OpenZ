namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        // Per controller so the previous policy can play the same opponent in either seat.
        internal bool GradedContinuity { get; set; } = true;

        void PlanUnitOrders()
        {
            bool afterOpening = AfterOpening;
            if (afterOpening || level == ZBotDifficulty.Zod) StopProductionBeforeCapture();
            ChooseDefense();
            AssessWinningEndgame();
            RefreshNearbyFormations();
            ReviewSupportedWithdrawals();
            if (afterOpening) ReviewCommittedAssaults();
            TakeImmediateFortOpening();
            if (GradedContinuity && level == ZBotDifficulty.Zod) orders.CompareClaims ??= CompareClaims;
            PlanFortRush();
            if (world.UseAi2026GrenadeTactics) ReviewFallingGrenades();
            if (!EmergencyAtHome) ClearBlockedFlagApproaches();
            ReviewCommittedFormationAttacks();
            PlanStrategicBridgeCut();
            if (standingFortReserve) OrderFortReserve();
            if (world.UseAi2026GrenadeTactics && !EmergencyAtHome && observedCrates.Count > 0)
                RecoverStalledPickups();
            ReviewInterceptableObjectiveRoutes();
            if (GradedContinuity) ReviewTimeCriticalCaptures();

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
            if (!immediateFinish)
            {
                PlanGrenadeClaims();
                if (!PlanEndgame(18)) TryTakeOpenFort();
            }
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

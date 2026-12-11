using System;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        double nextObservedCaptureReview;

        void ReviewObservedFlagRuns()
        {
            if (level == ZBotDifficulty.Noob || confirmedApproaches.Count == 0 || world.Time < nextObservedCaptureReview) return;
            nextObservedCaptureReview = world.Time + Math.Max(1, tuning.Tactics);
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit.Stunned || unit.BehaviorDodging || unit.AttackObject != null ||
                    unit == fortReserve || IsFrontCover(unit) || HoldingSalvageOrder(unit) || !unit.CanOverwriteWP() ||
                    unit.PathMode != WpMode.Move || world.Get(unit.Waypoints[0].refId) is not { Type: "flag" } current ||
                    world.AreAllied(team, current.Owner)) continue;
                double travel = SalvageTravel(unit, current.CenterX, current.CenterY, boarding: true);
                if (!double.IsFinite(travel) || travel < 1) continue;
                bool contested = ObservedCaptureContested(unit, current, travel, out var threat);
                var alternate = FindObservedFlagAlternative(unit, current, travel, contested);
                if (alternate != null && Issue(unit, alternate, WpMode.Move, urgent: contested,
                    reason: contested ? "Redirect a capture before hostile reinforcements arrive" : "Exploit a flag opening after its defenders leave")) return;
                if (!contested || alternate != null) continue;
                if (!TryRegroupUnderThreat(unit, threat) && orders.Stop(unit, null))
                {
                    orders.Reserve(unit.Id);
                    world.DebugDecision?.Invoke(unit, "AI 2026", "Stop a flag advance before an unsupported fight");
                }
                return;
            }
        }

        ZObject FindObservedFlagAlternative(ZObject unit, ZObject current, double currentTravel, bool contested)
        {
            double currentValue = FlagImportance(current) / (1 + currentTravel * .14);
            double best = currentValue * (contested ? .30 : 1.33);
            ZObject preferred = null;
            foreach (var flag in objectives)
            {
                if (flag == current || flag.Type != "flag" || world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                    assigned.ContainsKey(flag.Id) || InWithdrawalArea(unit, flag.CenterX, flag.CenterY) ||
                    ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 520L * 520) continue;
                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: Math.Min(30, ApproachHorizon + 2));
                if (!double.IsFinite(eta) || ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, eta + 3) != null) continue;
                double opening = 0;
                if (level >= ZBotDifficulty.Skilled)
                    foreach (var (guard, _) in confirmedApproaches)
                        opening = Math.Max(opening, DepartureOpening(guard, unit, flag, eta));
                if (!contested && opening <= 0) continue;
                double value = FlagImportance(flag) / (1 + eta * .14) * (1 + opening * .5);
                if (value <= best || !CanCompleteFlagRun(unit, flag, eta)) continue;
                best = value;
                preferred = flag;
            }
            return preferred;
        }

        bool ObservedCaptureContested(ZObject runner, ZObject flag, double travel, out ZObject threat)
        {
            threat = null;
            if (confirmedApproaches.Count == 0 || !double.IsFinite(travel) || travel < 1) return false;
            double earliest = double.PositiveInfinity, hostilePower = 0;
            int opposingUnits = 0;
            foreach (var (enemy, _) in confirmedApproaches)
            {
                if (!enemy.CanAttackObject(runner)) continue;
                double arrival = ObservedApproachArrival(enemy, flag, out double confidence, includeTerritory: false);
                if (!double.IsFinite(arrival) || confidence < (level == ZBotDifficulty.Noob ? .75 : .58)) continue;
                double fireAt = Math.Max(0, arrival - Math.Min(6, enemy.RangeTo(runner) / Math.Max(1, enemy.AiTravelSpeed) * .75));
                if (fireAt > travel + 2 || DepartureOpening(enemy, runner, flag, travel) > 0) continue;
                hostilePower += ZAiCombat.Power(enemy) * confidence;
                opposingUnits++;
                if (fireAt >= earliest) continue;
                earliest = fireAt;
                threat = enemy;
            }
            if (threat == null) return false;
            double available = ZAiCombat.Power(runner);
            if (IsRobotAgainstTank(runner, threat)) available *= .65;
            if (opposingUnits == 1) available = CalibrateForecast(runner, threat, available, isolated: true);
            if (hostilePower <= available * 1.12) return false;
            foreach (var ally in allies)
            {
                if (ally == runner || ally.IsMinion || ally.Stunned || !ally.CanAttackObject(threat) || !SafeShot(ally, threat)) continue;
                int range = Math.Max(56, ally.RangeTo(threat));
                double gap = ZAiGeometry.Distance(ally, flag);
                bool alreadyCovering = gap <= range &&
                    !world.EngageBarrierBetween(ally.CenterX, ally.CenterY, flag.CenterX, flag.CenterY) &&
                    (ally.PathMode != WpMode.Move || ZAiGeometry.DistanceSquared(flag, ally.Waypoints[0].x, ally.Waypoints[0].y) <= (long)range * range);
                if (!alreadyCovering && !GoingToFlag(ally, flag) && ally.AttackObject != threat &&
                    !SalvageOrder(ally, threat, WpMode.Attack)) continue;
                double fireBy = earliest + Math.Min(2.5, Math.Max(.75, runner.Health / Math.Max(1, ExpectedCombatFirepower(threat, runner))));
                double portion = Math.Clamp((gap - range * .85) / Math.Max(1, gap), 0, 1);
                int x = ally.CenterX + (int)((flag.CenterX - ally.CenterX) * portion);
                int y = ally.CenterY + (int)((flag.CenterY - ally.CenterY) * portion);
                double eta = alreadyCovering ? ally.AiWeaponWait :
                    Math.Max(ally.AiWeaponWait, SalvageTravel(ally, x, y, before: fireBy));
                if (!alreadyCovering && world.EngageBarrierBetween(x, y, flag.CenterX, flag.CenterY)) continue;
                if (eta <= fireBy) available += ZAiCombat.Power(ally) * .85;
                if (available * 1.12 >= hostilePower) return false;
            }
            return true;
        }

        double DepartureOpening(ZObject guard, ZObject runner, ZObject flag, double captureEta)
        {
            if (!confirmedApproaches.TryGetValue(guard, out var intent) || !guard.CanAttackObject(runner) ||
                !double.IsFinite(captureEta) || !contacts.TryGetValue(guard.Id, out var motion)) return 0;
            int range = guard.RangeTo(runner);
            double startX = intent.StartX - flag.CenterX, startY = intent.StartY - flag.CenterY;
            double cover = range + 55;
            if (startX * startX + startY * startY > cover * cover) return 0;
            double dx = guard.CenterX - flag.CenterX, dy = guard.CenterY - flag.CenterY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            double outward = (dx * motion.Vx + dy * motion.Vy) / Math.Max(1, distance);
            if (outward < 3 || distance <= range || !InApproachObservationRange(guard, flag)) return 0;
            double destinationX = intent.X - flag.CenterX, destinationY = intent.Y - flag.CenterY;
            if (destinationX * destinationX + destinationY * destinationY <= cover * cover) return 0;
            // The guard can change its order. Its fastest plausible return bounds the opportunity.
            double returnToFire = Math.Max(0, distance - range) / Math.Max(1, Math.Max(guard.AiTravelSpeed, outward)) + 1.25;
            return Math.Clamp((returnToFire - captureEta - 1) / 5, 0, 1);
        }
    }
}

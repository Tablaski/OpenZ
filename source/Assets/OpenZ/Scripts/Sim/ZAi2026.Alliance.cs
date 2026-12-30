using System;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        // Use the current observation only. Other controllers retain ownership of their plans.
        bool AlliancePlanning => level == ZBotDifficulty.Zod && world.SkirmishHasTeams &&
            world.UseAi2026TacticalGroups && forts.Count > 1;

        int FieldCount(Team owner)
        {
            int count = 0;
            foreach (var u in allies)
                if (u.Owner == owner && ZWorld.CountsForElimination(u) && u.KillAt < 0) count++;
            return count;
        }

        bool NeedsReserve(Team owner)
        {
            if (FieldCount(owner) <= 1) return true;
            foreach (var bot in world.Bots)
                if (bot.Team == owner && !bot.Ignored)
                    return bot.Difficulty is ZBotDifficulty.Easy or ZBotDifficulty.Noob or ZBotDifficulty.Alright;
            return false;
        }

        // Bonus ranks viable assaults only. Never turn unseen opposition into a known weak seat.
        double AllianceTargetWeight(ZObject fort)
        {
            if (!AlliancePlanning || !world.SkirmishAllForOne || !world.HasActiveAlly(fort.Owner)) return 1;
            double damage = 1 - (double)fort.Health / Math.Max(1, fort.MaxHealth);
            int guards = 0;
            foreach (var e in enemies)
                if (e.Owner == fort.Owner && ZWorld.CountsForElimination(e) && e.CanAttack()) guards++;
            double exposed = sight.HasLimitedInformation ? 0 : .45 / (1 + guards);
            return 1 + .6 * damage + exposed;
        }

        bool FreeForAlliance(ZObject u) => CanPlanUnit(u) && u.CanMove && u.CanAttack() &&
            !u.IsMinion && u != sortieCrew && !IsFortGuard(u) && !HasCommittedFormation(u) &&
            !WithdrawalInProgress(u) && !HoldingSalvageOrder(u) && !ClosingOnProductionFlag(u) &&
            !HasMissionOtherThanCombat(u) && !UnderActiveFire(u) && u.AttackObject == null &&
            (u.Waypoints.Count == 0 || u.Waypoints[0].mode == WpMode.Move && u.Waypoints[0].refId <= 0);

        bool AssignPartner(ZObject objective, ZObject target, int x, int y, double deadline,
            string reason, bool urgent = false, bool decoy = false)
        {
            if (deadline < 0) return false;
            foreach (var u in units)
            {
                if (u.Waypoints.Count == 0) continue;
                var wp = u.Waypoints[0];
                if (target != null && wp.mode == WpMode.Attack && wp.refId == target.Id &&
                    TimeToFire(u, target, deadline) <= deadline) return true;
                if (target == null && wp.mode == WpMode.Move && Math.Abs(wp.x - x) <= 16 &&
                    Math.Abs(wp.y - y) <= 16 && SalvageTravel(u, x, y, before: deadline) <= deadline) return true;
            }
            ZObject best = null;
            double score = double.PositiveInfinity;
            foreach (var u in units)
            {
                if (!FreeForAlliance(u) || !teamPlay.CanRelease(u, home, objective, homeThreatened) ||
                    ZAiGeometry.DistanceSquared(u, x, y) > 720L * 720) continue;
                if (EmergencyAtHome && ZAiGeometry.Distance(u, home) < 280) continue;
                if (target != null && (!u.CanAttackObject(target) || !SafeShot(u, target))) continue;
                if (decoy && (!target.CanAttackObject(u) || target.AttackObject != null ||
                    target.Damage >= u.Health || target.AiWeaponWait > deadline)) continue;
                double eta = target == null ? SalvageTravel(u, x, y, before: deadline) : TimeToFire(u, target, deadline);
                if (!double.IsFinite(eta) || eta > deadline) continue;
                if (decoy && !target.WithinAttackRadius(u) && u.RangeTo(target) > target.RangeTo(u)) continue;
                if (decoy && target.Damage * (1 + Math.Floor(Math.Max(0, deadline - eta) /
                    Math.Max(.2, target.ReloadSeconds))) >= u.Health) continue;
                double cost = eta + (decoy ? ZAiCombat.Power(u) / 1000 : 0);
                if (cost >= score) continue;
                best = u;
                score = cost;
            }
            if (best == null) return false;
            var order = target == null ? ZWaypoint.Move(x, y) :
                new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = x, y = y, attackTo = true };
            if (target == null && objective.Type == "flag") order.refId = objective.Id;
            if (!orders.Send(best, order, urgent: urgent, reason: reason)) return false;
            orders.Reserve(best.Id);
            return true;
        }

        bool ProtectPartner(double homeLimit)
        {
            ZObject victim = null, danger = null;
            double limit = homeLimit;
            foreach (var ally in allies)
            {
                if (ally.Owner == team || ally.IsFortDefender) continue;
                foreach (var e in enemies)
                {
                    if (e.AttackObject != ally || !e.CanAttack() || !e.WithinAttackRadius(ally)) continue;
                    bool last = FieldCount(ally.Owner) == 1;
                    bool leaving = ally.Waypoints.Count > 0 && ally.Waypoints[0].mode == WpMode.Move &&
                        (ally.Waypoints[0].x - ally.CenterX) * (ally.CenterX - e.CenterX) +
                        (ally.Waypoints[0].y - ally.CenterY) * (ally.CenterY - e.CenterY) > 0;
                    if (!last && !leaving && ally.Type != "heavy" && ally.Type != "medium" && ally.Type != "crane") continue;
                    double loss = e.AiWeaponWait + Math.Max(0, ally.Health - e.Damage) / Math.Max(1, ZAiCombat.Firepower(e));
                    if (loss >= limit || !world.SkirmishAllForOne && loss < .5) continue;
                    victim = ally;
                    danger = e;
                    limit = loss;
                }
            }
            return victim != null && AssignPartner(victim, danger, danger.CenterX, danger.CenterY,
                Math.Min(limit, 12), "Cover allied withdrawal or critical unit", true);
        }

        bool StageRelief(double homeLimit)
        {
            ZObject destination = null;
            int x = 0, y = 0;
            double limit = homeLimit;
            foreach (var f in forts)
            {
                if (f == home || !f.GetCreationMovePoint(out int gx, out int gy)) continue;
                bool fragile = NeedsReserve(f.Owner);
                if (allies.Exists(a => a.Owner == team && a.CanAttack() &&
                    ZAiGeometry.DistanceSquared(a, gx, gy) < 144L * 144)) continue;
                foreach (var e in enemies)
                {
                    if (!e.IsMobile || !f.CanEnterFort(e.Owner)) continue;
                    double dx = gx - e.CenterX, dy = gy - e.CenterY;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    double closing = (dx * e.Dx + dy * e.Dy) / Math.Max(1, distance);
                    if (closing < .9 * e.AiTravelSpeed || closing <= 0) continue;
                    double eta = distance / Math.Max(closing, e.AiTravelSpeed);
                    double horizon = (world.SkirmishAllForOne ? 15 : 8) + (fragile ? 7 : 0);
                    if (eta > horizon || eta >= limit) continue;
                    destination = f;
                    limit = eta;
                    x = gx + (dx > 0 ? 40 : -40);
                    y = gy;
                }
            }
            if (destination == null || !destination.GetCreationMovePoint(out int gate, out _)) return false;
            int opposite = 2 * gate - x;
            foreach (var u in units)
                if (u.Waypoints.Count > 0 && u.Waypoints[0].mode == WpMode.Move &&
                    Math.Abs(u.Waypoints[0].x - gate) <= 48 && Math.Abs(u.Waypoints[0].y - y) <= 16 &&
                    SalvageTravel(u, u.Waypoints[0].x, u.Waypoints[0].y, before: limit) <= limit) return true;
            return AssignPartner(destination, null, x, y, limit, "Stage allied gate interception", true) ||
                AssignPartner(destination, null, opposite, y, limit, "Stage allied gate interception", true);
        }

        bool JoinPartner(double homeLimit)
        {
            foreach (var runner in allies)
            {
                if (runner.Owner == team || !runner.IsMobile || runner.IsMinion || runner.Waypoints.Count == 0) continue;
                var wp = runner.Waypoints[0];
                if (wp.mode is not (WpMode.EnterFort or WpMode.Attack or WpMode.Agro)) continue;
                var fort = enemies.Find(f => f.IsFort && f.Id == wp.refId);
                if (fort == null || !fort.GetCreationMovePoint(out int gx, out int gy)) continue;
                bool entry = wp.mode == WpMode.EnterFort;
                double arrival = entry ? SalvageTravel(runner, gx, gy, before: 16) : TimeToFire(runner, fort, 12);
                if (!double.IsFinite(arrival) || arrival > 16) continue;
                if (double.IsFinite(homeLimit))
                {
                    if (!entry || !world.DefeatingFortEndsMatch(team, fort.Owner) ||
                        !fort.GetCreationPoint(out int ix, out int iy)) continue;
                    double finish = arrival + RushLegTime(runner, gx, gy, ix, iy, NaturalRushSpeed(runner), runner.AiFormationSpeedLimit);
                    if (finish + 1 >= homeLimit) continue;
                }
                // Prefer a fixed gate weapon to chasing a passing mobile unit.
                for (int pass = 0; pass < 2; pass++)
                foreach (var gun in enemies)
                {
                    if ((gun.Kind == ZKind.Cannon) != (pass == 0) || !world.AreAllied(gun.Owner, fort.Owner) ||
                        !gun.CanAttackObject(runner) || !GuardsGate(gun, fort, gx, gy)) continue;
                    if (gun.AttackObject != null && gun.AttackObject != runner &&
                        gun.WithinAttackRadius(gun.AttackObject)) continue;
                    bool draw = entry && gun.Kind == ZKind.Cannon && gun.AttackObject == null;
                    if (AssignPartner(fort, gun, gun.CenterX, gun.CenterY, Math.Max(0, arrival - .5),
                        draw ? "Divert gun before allied entry" : "Suppress allied assault threat", decoy: draw)) return true;
                }
                if (!entry && AssignPartner(fort, fort, fort.CenterX, fort.CenterY, arrival + 1.5,
                    "Synchronize allied bombardment")) return true;
                if (arrival < 4 || homeThreatened || double.IsFinite(homeLimit)) continue;
                foreach (var flag in objectives)
                    if (flag.Type == "flag" && flag.Owner == fort.Owner && ZAiGeometry.Distance(flag, fort) > 480 &&
                        !enemies.Exists(e => e.CanAttack() && ZAiGeometry.Distance(flag, e) < 240) &&
                        AssignPartner(flag, null, flag.CenterX, flag.CenterY, arrival - 1, "Divert pressure to allied attack flank")) return true;
            }
            return false;
        }

        readonly int[] partnerFlags = new int[9];
        readonly double[] partnerLossUntil = new double[9];

        void ObservePartnerLosses()
        {
            foreach (var f in forts)
            {
                if (f == home) continue;
                int count = 0, index = (int)f.Owner;
                foreach (var flag in world.Flags)
                    if (flag.Owner == f.Owner) count++;
                if (count < partnerFlags[index]) partnerLossUntil[index] = world.Time + 30;
                partnerFlags[index] = count;
            }
        }

        bool ReinforceExposedSector()
        {
            if (!AfterOpening || homeThreatened || units.Count < 3) return false;
            foreach (var f in forts)
            {
                int index = (int)f.Owner;
                if (f == home || partnerLossUntil[index] <= world.Time ||
                    !f.GetCreationMovePoint(out int gx, out int gy)) continue;
                double defenders = 0, pressure = 0;
                foreach (var u in allies)
                    if (ZAiGeometry.DistanceSquared(u, gx, gy) < 280L * 280) defenders += ZAiCombat.Power(u);
                foreach (var e in enemies)
                    if (e.IsMobile && ZAiGeometry.DistanceSquared(e, gx, gy) < 520L * 520) pressure += ZAiCombat.Power(e);
                if (pressure <= 0 || pressure <= defenders * (NeedsReserve(f.Owner) ? .8 : 1.25)) continue;
                if (!world.SkirmishAllForOne && pressure > defenders * 3) continue;
                if (AssignPartner(f, null, gx + 64, gy + 32, 24, "Reinforce declining allied sector"))
                {
                    partnerLossUntil[index] = 0;
                    return true;
                }
            }
            return false;
        }

        double nextAllianceReview;
        void PlanAlliance()
        {
            if (!AlliancePlanning || world.Time < nextAllianceReview) return;
            nextAllianceReview = world.Time + .75;
            ObservePartnerLosses();
            double homeLimit = EmergencyAtHome ? homeThreat.Deadline : double.PositiveInfinity;
            if (world.SkirmishAllForOne && FieldCount(team) == 1)
                foreach (var u in units)
                    if (CanPlanUnit(u) && !IsFortGuard(u) && u.PathMode != WpMode.EnterFort)
                        foreach (var threat in enemies)
                            if (threat.AttackObject == u && threat.WithinAttackRadius(u) &&
                                ShouldWithdraw(u, threat) && TryRetreat(u, threat, true, anticipate: true, reduceExposure: true))
                            {
                                orders.Reserve(u.Id);
                                break;
                            }
            if (world.SkirmishAllForOne && ProtectPartner(homeLimit)) return;
            if (EmergencyAtHome)
            {
                if (world.SkirmishAllForOne && StageRelief(homeLimit)) return;
                JoinPartner(homeLimit);
                return;
            }
            if (!world.SkirmishAllForOne && ProtectPartner(homeLimit)) return;
            if (!StageRelief(homeLimit) && !JoinPartner(homeLimit)) ReinforceExposedSector();
        }
    }
}

using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly List<LocalChoice> localChoices = new(8);
        readonly List<(ZObject Unit, double Shot, double Firepower, double Score)> reliefShooters = new(8);
        const double SupportDamageMargin = 1.15;
        double nextAdvanceSupportReview;
        (ZObject Lead, ZObject Cover, ZObject Threat, ZWaypoint Post, double Expires) advanceRally;

        static double SupportSafetyMargin(double arrival) => 1.75 + Math.Min(1.75, arrival * .20);

        readonly struct LocalChoice
        {
            internal readonly ZObject Target;
            internal readonly WpMode Mode;
            internal readonly double Score;
            internal readonly string Reason;

            internal LocalChoice(ZObject target, WpMode mode, double score, string reason)
            {
                Target = target;
                Mode = mode;
                Score = score;
                Reason = reason;
            }
        }

        bool ChooseLocalAction(ZObject unit, bool micro)
        {
            if (IsFrontCover(unit) || unit == fortReserve || HoldingFront(unit)) return false;
            var current = unit.Waypoints.Count == 0 ? ZWaypoint.Cleared : unit.Waypoints[0];
            if (level == ZBotDifficulty.Noob && (current.mode != WpMode.None || OpeningIdle(unit))) return false;
            localChoices.Clear();

            foreach (var target in objectives)
            {
                if (target.Type != "flag" || world.AreAllied(team, target.Owner) ||
                    !world.CanCaptureFlag(team, target) ||
                    ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) > 250L * 250 ||
                    InWithdrawalArea(unit, target.CenterX, target.CenterY)) continue;
                bool alreadyGoing = GoingToFlag(unit, target);
                if (!alreadyGoing && assigned.ContainsKey(target.Id)) continue;
                double eta = SalvageTravel(unit, target.CenterX, target.CenterY, boarding: true);
                if (eta > tuning.CaptureHorizon || !ForecastAllowsAdvance(unit, target, eta)) continue;
                double damage = level >= ZBotDifficulty.Skilled ?
                    RouteDamage(unit, target.CenterX, target.CenterY, eta + 1) : 0;
                if (level < ZBotDifficulty.Skilled && !CanApproachFlag(unit, target)) continue;
                if (damage >= unit.Health * .40) continue;
                double score = (2 + FlagImportance(target) * .10) / (1 + eta / 6) *
                    (1 - damage / Math.Max(1, unit.Health));
                localChoices.Add(new LocalChoice(target, WpMode.Move, score * (alreadyGoing ? 1.25 : 1),
                    "Capture evaluated against local threats"));
            }

            if (unit.CanAttack())
            {
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsUnit || !unit.CanAttackObject(enemy) || !SafeShot(unit, enemy) ||
                        ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY) >
                            (long)(unit.AttackRadius + 96) * (unit.AttackRadius + 96)) continue;
                    double eta = TimeToFire(unit, enemy, tuning.FightHorizon);
                    if (eta > tuning.FightHorizon || !CanCommitAttack(unit, enemy)) continue;
                    double health = Math.Max(1, enemy.Health);
                    double remaining = health - (level >= ZBotDifficulty.Skilled ? CommittedFire(unit, enemy, eta + .5) : 0);
                    double shotValue = remaining > 0 ? Math.Clamp(unit.Damage / remaining, .1, 1) : 0;
                    double danger = enemy.CanAttackObject(unit) && enemy.WithinAttackRadius(unit)
                        ? Math.Min(3, ZAiCombat.Firepower(enemy) * 5 / Math.Max(1, unit.Health) * 4)
                        : 0;
                    double score = (1.1 + shotValue + danger) / (1 + eta / 3);
                    if (remaining <= 0) score *= .5;
                    if (current.mode == WpMode.Attack && current.refId == enemy.Id) score *= 1.25;
                    localChoices.Add(new LocalChoice(enemy, WpMode.Attack, score, "Choose effective local fire"));
                }
            }

            if (micro && localChoices.Count != 0 && !homeThreatened)
            {
                foreach (var site in objectives)
                {
                    if (!site.IsProducer || site.IsFort || !HostileSite(site) ||
                        !TryFactoryShot(unit, site, out double delay) || world.UnitLimitReached(site.Owner)) continue;
                    var flag = world.ZoneOf(site)?.Flag;
                    int capture = localChoices.FindIndex(choice => choice.Mode == WpMode.Move && choice.Target == flag);
                    if (capture >= 0 && SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true) + .5 <
                        site.ProductionTimeLeft) continue;
                    if (delay < 2.5 && site.Health > unit.Damage) continue;
                    double score = Math.Min(3.2, 1 + delay / 3);
                    localChoices.Add(new LocalChoice(site, WpMode.Attack, score, "Delay production before capture"));
                }
            }

            localChoices.Sort((left, right) =>
            {
                int score = right.Score.CompareTo(left.Score);
                return score != 0 ? score : left.Target.Id.CompareTo(right.Target.Id);
            });
            if (localChoices.Count > 1 && world.DebugDecision != null)
                world.DebugDecision.Invoke(unit, "AI 2026",
                    $"Compare {localChoices[0].Mode} #{localChoices[0].Target.Id} ({localChoices[0].Score:F2}) with " +
                    $"{localChoices[1].Mode} #{localChoices[1].Target.Id} ({localChoices[1].Score:F2})");
            foreach (var choice in localChoices)
            {
                if (current.mode == choice.Mode && current.refId == choice.Target.Id) return true;
                if (Issue(unit, choice.Target, choice.Mode, reason: choice.Reason))
                {
                    // A building attack can retain its engagement after a new move is accepted.
                    if (choice.Mode == WpMode.Move && unit.AttackObject?.IsProducer == true)
                    {
                        unit.Disengage();
                        foreach (var member in unit.Minions) member.Disengage();
                    }
                    return true;
                }
            }
            return false;
        }

        double TimeToFire(ZObject unit, ZObject target, double horizon)
        {
            double control = StandoffControlTime(unit, target);
            if (double.IsFinite(control)) return control;
            if (unit.WithinAttackRadius(target)) return unit.AiWeaponWait;
            if (UnsupportedRobotChase(unit, target)) return double.PositiveInfinity;
            double distance = Math.Max(1, ZAiGeometry.Distance(unit, target));
            double approach = Math.Clamp((distance - unit.RangeTo(target) + 12) / distance, 0, 1);
            int x = unit.CenterX + (int)((target.CenterX - unit.CenterX) * approach);
            int y = unit.CenterY + (int)((target.CenterY - unit.CenterY) * approach);
            double arrival = SalvageTravel(unit, x, y);
            if (arrival > horizon || world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                unit.LosActive && !world.Sight.Clear(x, y, world.Sight.ExemptOf(unit), target.CenterX, target.CenterY, 0))
                return double.PositiveInfinity;
            return Math.Max(arrival, unit.AiWeaponWait);
        }

        double RouteDamage(ZObject unit, int x, int y, double duration)
        {
            double damage = 0, crewDamage = 0;
            int crewHealth = level == ZBotDifficulty.Zod && unit.CanBeSniped() ? unit.Drivers[0] : 0;
            const int steps = 4;
            int startX = unit.CenterX, startY = unit.CenterY;
            int left = Math.Min(startX, x), right = Math.Max(startX, x);
            int top = Math.Min(startY, y), bottom = Math.Max(startY, y);
            Span<(int X, int Y, double Time)> samples = stackalloc (int, int, double)[steps + 1];
            for (int step = 0; step <= steps; step++)
                samples[step] = (startX + (x - startX) * step / steps, startY + (y - startY) * step / steps,
                    duration * step / steps);
            double predictionTime = Math.Min(duration, 2);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                double ready = enemy.AiWeaponWait;
                double firstShot = ready;
                if (firstShot > duration) continue;
                int reach = enemy.RangeTo(unit);
                contacts.TryGetValue(enemy.Id, out var contact);
                int enemyX = enemy.CenterX, enemyY = enemy.CenterY;
                int futureX = enemyX + (int)(predictionTime * contact.Vx);
                int futureY = enemyY + (int)(predictionTime * contact.Vy);
                // Every sampled enemy position lies between its current and predicted endpoints.
                if (Math.Max(enemyX, futureX) < (long)left - reach || Math.Min(enemyX, futureX) > (long)right + reach ||
                    Math.Max(enemyY, futureY) < (long)top - reach || Math.Min(enemyY, futureY) > (long)bottom + reach)
                    continue;
                long reachSquared = (long)reach * reach;
                double driverRate = crewHealth > 0 ? enemy.AiDriverDamagePerSecond(unit) : 0;
                double halfStep = driverRate > 0 ? duration / (2 * steps) : 0;
                foreach (var (px, py, time) in samples)
                {
                    if (time + halfStep < ready || time < firstShot && driverRate <= 0) continue;
                    double lookAhead = Math.Min(time, 2);
                    int ex = enemyX + (int)(lookAhead * contact.Vx);
                    int ey = enemyY + (int)(lookAhead * contact.Vy);
                    long dx = (long)px - ex, dy = (long)py - ey;
                    if (dx * dx + dy * dy > reachSquared ||
                        world.EngageBarrierBetween(ex, ey, px, py) ||
                        enemy.LosActive && !world.Sight.Clear(ex, ey, world.Sight.ExemptOf(enemy), px, py, 0)) continue;
                    if (driverRate > 0)
                    {
                        double exposure = Math.Max(0, Math.Min(duration, time + halfStep) -
                            Math.Max(ready, time - halfStep));
                        crewDamage += driverRate * exposure;
                    }
                    if (time >= firstShot)
                    {
                        damage += ZAiCombat.Firepower(enemy) * Math.Max(.2, enemy.AttackSpeed);
                        firstShot = time + Math.Max(.2, enemy.AttackSpeed);
                    }
                }
            }
            // Hull damage and loss of the driver can each take a unit out of the fight.
            return crewHealth > 0 ? Math.Max(damage, crewDamage / crewHealth * unit.Health) : damage;
        }

        void CoordinateCombatSupport()
        {
            bool coordinated = level == ZBotDifficulty.Zod;
            if (coordinated) ReviewAdvanceRally();
            if (EmergencyAtHome) return;
            bool anticipate = coordinated && world.Time >= 50 && world.Time >= nextAdvanceSupportReview;
            if (anticipate) nextAdvanceSupportReview = world.Time + .75;
            ZObject helper = null, partner = null, pursuer = null;
            ZObject rallyLeader = null, rallyThreat = null;
            double best = 0, rallyPriority = 0;
            foreach (var unit in units)
            {
                var threat = ThreatNeedingSupport(unit);
                double contact = 0;
                if (threat == null && anticipate) threat = ThreatOnAdvance(unit, out contact);
                if (threat == null || !enemies.Contains(threat) || contact <= 0 && !threat.WithinAttackRadius(unit) ||
                    !threat.CanAttackObject(unit)) continue;
                double deadline = threat.AiWeaponWait + Math.Max(0, Math.Ceiling(unit.Health /
                    (double)Math.Max(1, threat.Damage)) - 1) * threat.AttackSpeed;
                if (coordinated && threat.Stunned) continue;
                if (coordinated) deadline = contact + Math.Min(12, TimeBeforeNeutralized(unit, threat));
                if (deadline <= .25 || !coordinated && deadline > 8) continue;
                if (contact > 1 && advanceRally.Lead == null && unit.AttackObject == null &&
                    unit != fortReserve && !IsFrontCover(unit) && !HoldingFront(unit) &&
                    Engagement(unit, threat) < tuning.EngageRatio)
                {
                    double priority = ZAiCombat.Power(unit) / (1 + contact);
                    if (priority > rallyPriority) { rallyLeader = unit; rallyThreat = threat; rallyPriority = priority; }
                }
                reliefShooters.Clear();
                foreach (var ally in units)
                {
                    if (ally == unit || ally == sortieCrew || IsFrontCover(ally) || ally == fortReserve ||
                        planned.Contains(ally.Id) || ally.Stunned || ally.BehaviorDodging || !ally.CanOverwriteWP() ||
                        HasMissionOtherThanCombat(ally) || HoldingSalvageOrder(ally) || ally.AttackObject != null ||
                        !ally.CanAttackObject(threat) || !SafeShot(ally, threat)) continue;
                    var allyOrder = ally.Waypoints.Count == 0 ? ZWaypoint.Cleared : ally.Waypoints[0];
                    if (allyOrder.mode == WpMode.Move && allyOrder.refId >= 0 &&
                        ZAiGeometry.DistanceSquared(ally, allyOrder.x, allyOrder.y) <=
                            Math.Pow(Math.Max(1, ally.AiTravelSpeed) * 2, 2)) continue;
                    double shot = TimeToFire(ally, threat, deadline);
                    if (ally.DamageIsMissile)
                        shot += ZAiGeometry.Distance(ally, threat) / Math.Max(1, ally.MissileSpeed);
                    if (shot >= deadline || coordinated && shot + SupportSafetyMargin(shot) >= deadline ||
                        CommittedFire(ally, threat, shot) >= threat.Health) continue;
                    if (coordinated ? !ally.WithinAttackRadius(threat) && CoveredApproach(ally, threat) :
                        !CanCommitAttack(ally, threat)) continue;
                    double score = Math.Min(1, ally.Damage / (double)Math.Max(1, threat.Health)) *
                        ZAiCombat.Power(unit) / (1 + shot);
                    if (coordinated)
                    {
                        reliefShooters.Add((ally, shot, ExpectedCombatFirepower(ally, threat), score));
                        continue;
                    }
                    if (score <= best) continue;
                    best = score;
                    helper = ally;
                    pursuer = threat;
                }
                if (!coordinated || reliefShooters.Count == 0) continue;
                reliefShooters.Sort((a, b) =>
                {
                    int score = b.Score.CompareTo(a.Score);
                    return score != 0 ? score : a.Unit.Id.CompareTo(b.Unit.Id);
                });
                double returnFire = unit.AttackObject == threat && unit.WithinAttackRadius(threat)
                    ? ExpectedCombatFirepower(unit, threat) * Math.Max(0, deadline - unit.AiWeaponWait) : 0;
                if (contact > 0)
                {
                    double firstShot = TimeToFire(unit, threat, deadline);
                    if (unit.DamageIsMissile) firstShot += ZAiGeometry.Distance(unit, threat) / Math.Max(1, unit.MissileSpeed);
                    if (firstShot < deadline && SafeShot(unit, threat))
                        returnFire = ReliefDamage(unit, threat, firstShot, ExpectedCombatFirepower(unit, threat), deadline);
                }
                double needed = Math.Max(0, threat.Health * SupportDamageMargin - returnFire);
                int limit = Math.Min(6, reliefShooters.Count);
                for (int i = 0; i < limit; i++)
                {
                    var first = reliefShooters[i];
                    double firstDamage = ReliefDamage(first.Unit, threat, first.Shot, first.Firepower, deadline);
                    if (firstDamage >= needed)
                    {
                        if (first.Score > best)
                        {
                            best = first.Score;
                            helper = first.Unit;
                            partner = null;
                            pursuer = threat;
                        }
                        continue;
                    }
                    for (int j = i + 1; j < limit; j++)
                    {
                        var second = reliefShooters[j];
                        double score = (first.Score + second.Score) * .55;
                        if (score <= best || firstDamage +
                            ReliefDamage(second.Unit, threat, second.Shot, second.Firepower, deadline) < needed) continue;
                        best = score;
                        helper = first.Unit;
                        partner = second.Unit;
                        pursuer = threat;
                    }
                }
            }
            if (helper != null && Issue(helper, pursuer, WpMode.Attack, urgent: true, reason: "Cover a threatened ally"))
            {
                if (partner != null) Issue(partner, pursuer, WpMode.Attack, urgent: true, reason: "Concentrate relief fire");
            }
            else if (rallyLeader != null) StartAdvanceRally(rallyLeader, rallyThreat);
        }

        void StartAdvanceRally(ZObject lead, ZObject threat)
        {
            if (!lead.CanOverwriteWP() || lead.WithinAttackRadius(threat) ||
                RouteDamage(lead, lead.CenterX, lead.CenterY, 3) >= lead.Health * .25) return;
            double distance = Math.Max(1, ZAiGeometry.Distance(lead, threat));
            double dx = (threat.CenterX - lead.CenterX) / distance, dy = (threat.CenterY - lead.CenterY) / distance;
            double contact = Math.Max(0, distance - threat.RangeTo(lead)) / Math.Max(1, lead.AiTravelSpeed);
            ZObject cover = null;
            ZWaypoint post = ZWaypoint.Cleared;
            double bestArrival = 9;
            foreach (var ally in units)
            {
                if (ally == lead || ally == fortReserve || ally == sortieCrew || planned.Contains(ally.Id) ||
                    ScreenCovers(ally) || IsFrontCover(ally) || HoldingFront(ally) || HoldingSalvageOrder(ally) ||
                    ally.Stunned || ally.BehaviorDodging || !ally.CanOverwriteWP() || ally.AttackObject != null ||
                    HasMissionOtherThanCombat(ally) || !ally.CanAttackObject(threat) ||
                    ZAiGeometry.DistanceSquared(ally, lead.CenterX, lead.CenterY) > 230L * 230 ||
                    !CanTakeJointFight(lead, ally, threat, threat)) continue;
                double side = (ally.CenterX - lead.CenterX) * -dy + (ally.CenterY - lead.CenterY) * dx < 0 ? -1 : 1;
                int x = lead.CenterX - (int)(12 * dx + side * 40 * dy);
                int y = lead.CenterY + (int)(-12 * dy + side * 40 * dx);
                double arrival = SalvageTravel(ally, x, y, before: bestArrival);
                if (arrival >= bestArrival || !CoversAfterRally(ally, x, y) ||
                    RouteDamage(ally, x, y, arrival + 1) >= ally.Health * .30) continue;
                cover = ally;
                post = ZWaypoint.Move(x, y);
                bestArrival = arrival;
            }
            if (cover == null || !orders.Send(cover, post, planned, urgent: true, reason: "Rally before entering hostile fire") ||
                !orders.Stop(lead, null)) return;
            planned.Add(lead.Id);
            advanceRally = (lead, cover, threat, post, world.Time + bestArrival + 2.5);

            bool CoversAfterRally(ZObject ally, int x, int y)
            {
                double gap = Math.Sqrt(ZAiGeometry.DistanceSquared(threat, x, y));
                double fire = Math.Max(0, gap - ally.RangeTo(threat) + 8) / Math.Max(1, ally.AiTravelSpeed);
                double flight = ally.DamageIsMissile ? Math.Min(gap, ally.RangeTo(threat)) / Math.Max(1, ally.MissileSpeed) : 0;
                return fire + flight <= contact + 2 && !world.EngageBarrierBetween(x, y, threat.CenterX, threat.CenterY);
            }
        }

        void ReviewAdvanceRally()
        {
            var (lead, cover, threat, post, expires) = advanceRally;
            if (lead == null) return;
            if (EmergencyAtHome || world.Time >= expires || !Alive(lead) || !Alive(cover) ||
                lead.Owner != team || cover.Owner != team || lead.Stunned || cover.Stunned ||
                lead.BehaviorDodging || cover.BehaviorDodging || !lead.CanOverwriteWP() || !cover.CanOverwriteWP() ||
                planned.Contains(lead.Id) || planned.Contains(cover.Id) || lead.AttackObject != null ||
                !enemies.Contains(threat) || threat.WithinAttackRadius(lead) || threat.WithinAttackRadius(cover) ||
                !MaintainsDefense(cover, post))
            {
                advanceRally = default;
                if (Alive(cover) && cover.Owner == team && !planned.Contains(cover.Id) &&
                    cover.CanOverwriteWP() && MaintainsDefense(cover, post)) orders.Stop(cover, null);
                return;
            }
            if (ZAiGeometry.DistanceSquared(cover, post.x, post.y) <= 24L * 24 &&
                CanTakeJointFight(lead, cover, threat, threat) &&
                TimeToFire(lead, threat, 8) <= 8 && TimeToFire(cover, threat, 8) <= 8 &&
                Issue(lead, threat, WpMode.Attack, urgent: true, reason: "Advance after cover is in position"))
            {
                Issue(cover, threat, WpMode.Attack, urgent: true, reason: "Advance with the covered unit");
                advanceRally = default;
                return;
            }
            planned.Add(lead.Id);
            planned.Add(cover.Id);
        }

        double ExpectedCombatFirepower(ZObject attacker, ZObject target) =>
            ZAiCombat.Firepower(attacker) * GrenadeFirepowerMultiplier(attacker, target) *
            (1 - ZAiCombat.Avoidance(target, attacker)) * AdjustForDuelReference(attacker, target, 1);

        ZObject ThreatOnAdvance(ZObject unit, out double arrival)
        {
            arrival = 0;
            if (planned.Contains(unit.Id) || unit.Stunned || !unit.CanAttack() || !unit.IsMoving ||
                unit.Waypoints.Count == 0 || unit.Waypoints[0].mode is not (WpMode.Move or WpMode.Attack) ||
                withdrawals.TryGetValue(unit.Id, out var withdrawal) && world.Time < withdrawal.Since + withdrawal.Delay)
                return null;

            var order = unit.Waypoints[0];
            double horizon = Math.Min(7, Math.Sqrt(ZAiGeometry.DistanceSquared(unit, order.x, order.y)) /
                Math.Max(1, unit.AiTravelSpeed));
            ZObject next = null;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit) ||
                    ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY) > 400L * 400) continue;
                double dx = enemy.CenterX - unit.CenterX, dy = enemy.CenterY - unit.CenterY;
                if (dx * unit.Dx + dy * unit.Dy <= 0) continue;
                contacts.TryGetValue(enemy.Id, out var motion);
                double vx = unit.Dx - motion.Vx, vy = unit.Dy - motion.Vy;
                double speed = vx * vx + vy * vy;
                double closing = dx * vx + dy * vy;
                double radius = enemy.RangeTo(unit);
                double gap = dx * dx + dy * dy - radius * radius;
                double discriminant = closing * closing - speed * gap;
                if (gap <= 0 || speed < 1 || closing <= 0 || discriminant < 0) continue;
                double entry = gap / (closing + Math.Sqrt(discriminant));
                if (entry > horizon || Engagement(unit, enemy) >= 1.10) continue;
                int x = unit.CenterX + (int)(entry * unit.Dx), y = unit.CenterY + (int)(entry * unit.Dy);
                if (!Reachable(unit, x, y) || world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, x, y)) continue;
                next = enemy;
                arrival = entry;
                horizon = entry;
            }
            return next;
        }

        double TimeBeforeNeutralized(ZObject unit, ZObject threat)
        {
            double incoming = ExpectedCombatFirepower(threat, unit);
            double crew = unit.CanBeSniped() ? threat.AiDriverDamagePerSecond(unit) : 0;
            foreach (var other in enemies)
            {
                if (other == threat || other.Stunned ||
                    (other.AttackObject != unit && other.AttackObject?.Leader != unit) ||
                    !other.WithinAttackRadius(unit) || !other.CanAttackObject(unit)) continue;
                incoming += ExpectedCombatFirepower(other, unit);
                if (unit.CanBeSniped()) crew += other.AiDriverDamagePerSecond(unit);
            }
            double life = unit.Health / Math.Max(1, incoming);
            return crew > 0 ? Math.Min(life, unit.Drivers[0] / crew) : life;
        }

        static double ReliefDamage(ZObject helper, ZObject threat, double shot, double firepower, double deadline)
        {
            double duration = deadline - shot - SupportSafetyMargin(shot);
            if (duration <= 0) return 0;
            if (helper.IsElectroWeapon && threat.CanBeStunned() &&
                ZElectro.Seconds(ZElectro.StunTicks) >= duration + SupportSafetyMargin(shot))
                return threat.Health * SupportDamageMargin;
            return firepower * duration;
        }

        ZObject ThreatNeedingSupport(ZObject unit)
        {
            if (withdrawals.TryGetValue(unit.Id, out var withdrawal) && world.Time - withdrawal.Since <= 4 &&
                unit.Waypoints.Count != 0)
            {
                var retreat = unit.Waypoints[0];
                if (retreat.mode == WpMode.Move && retreat.refId < 0 &&
                    retreat.x == withdrawal.RetreatX && retreat.y == withdrawal.RetreatY)
                    return world.Get(withdrawal.Enemy);
            }
            if (level != ZBotDifficulty.Zod) return null;
            if (unit.AttackObject is ZObject engaged && enemies.Contains(engaged) &&
                Engagement(unit, engaged) < tuning.EngageRatio) return engaged;
            foreach (var enemy in enemies)
                if ((enemy.AttackObject == unit || enemy.AttackObject?.Leader == unit) &&
                    enemy.WithinAttackRadius(unit) && Engagement(unit, enemy) < tuning.EngageRatio) return enemy;
            return null;
        }
    }
}

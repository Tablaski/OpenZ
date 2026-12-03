using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly List<LocalChoice> localChoices = new(8);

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
            if (EmergencyAtHome) return;
            ZObject helper = null, pursuer = null;
            double best = 0;
            foreach (var unit in units)
            {
                var threat = ThreatNeedingSupport(unit);
                if (threat == null || !enemies.Contains(threat) || !threat.WithinAttackRadius(unit) ||
                    !threat.CanAttackObject(unit)) continue;
                double deadline = threat.AiWeaponWait + Math.Max(0, Math.Ceiling(unit.Health /
                    (double)Math.Max(1, threat.Damage)) - 1) * threat.AttackSpeed;
                if (deadline <= .25 || deadline > 8) continue;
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
                    if (shot >= deadline || CommittedFire(ally, threat, shot) >= threat.Health ||
                        !CanCommitAttack(ally, threat)) continue;
                    double score = Math.Min(1, ally.Damage / (double)Math.Max(1, threat.Health)) *
                        ZAiCombat.Power(unit) / (1 + shot);
                    if (score <= best) continue;
                    best = score;
                    helper = ally;
                    pursuer = threat;
                }
            }
            if (helper != null) Issue(helper, pursuer, WpMode.Attack, urgent: true, reason: "Cover a threatened ally");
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
            return null;
        }
    }
}

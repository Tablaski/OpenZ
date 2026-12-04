using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly List<(ZObject Unit, ZWaypoint Post)> frontScreen = new(6);
        readonly List<(ZObject Unit, ZWaypoint Post)> nextFrontScreen = new(6);
        readonly List<(ZObject Flag, ZObject Contact, ZUnitSettings Threat, double Pressure, double Score)> defensiveAxes = new();
        double nextScreenReview;

        void PlanFrontDefense()
        {
            if (EmergencyAtHome || world.Time < 65 || siegeCrew.Count != 0 && observedOpposition <= 3)
            {
                if (frontScreen.Count == 0) return;
                nextFrontScreen.Clear();
                ReplaceScreen();
                return;
            }

            if (world.Time >= nextScreenReview)
            {
                nextScreenReview = world.Time + tuning.Strategy;
                ReviewFrontDefense();
                ReviewUnsupportedAdvances();
            }
            foreach (var (unit, post) in frontScreen)
            {
                if (!Alive(unit) || unit.Owner != team || planned.Contains(unit.Id) || unit.Stunned ||
                    unit.BehaviorDodging || !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) ||
                    unit.AttackObject != null) continue;
                // Once contact is made, the normal tactics can fire, move or withdraw.
                if (DangerousFor(unit) != null) continue;
                if (ZAiGeometry.DistanceSquared(unit, post.x, post.y) <= 24L * 24)
                {
                    if (unit.Waypoints.Count != 0 && !MaintainsDefense(unit, post)) orders.Stop(unit, null);
                }
                else if (!MaintainsDefense(unit, post))
                    IssueMove(unit, post.x, post.y, "Screen a threatened production front");
            }
        }

        void ReviewFrontDefense()
        {
            nextFrontScreen.Clear();
            defensiveAxes.Clear();
            foreach (var flag in world.Flags)
            {
                if (flag.Owner != team) continue;
                bool producing = false;
                foreach (var site in flag.LinkedObjects)
                    if (site.Owner == team && site.IsProducer && !site.IsFort && Alive(site))
                    {
                        producing = true;
                        break;
                    }
                if (!producing) continue;
                double value = FlagImportance(flag);
                double live = FrontPressure(flag, out _, out var contact);
                var forecast = ReinforcementsAt(flag);
                if (live <= 0 && (world.Time < 90 || forecast.First > 24)) continue;
                double pressure = live + .65 * forecast.Near + .15 * (forecast.Soon - forecast.Near);
                if (pressure <= 0) continue;
                double longTerm = Math.Min(pressure, Math.Max(0, forecast.Later - forecast.Soon));
                double score = value * (pressure + .08 * longTerm);
                defensiveAxes.Add((flag, contact, forecast.LeadThreat, pressure, score));
            }
            defensiveAxes.Sort((a, b) =>
            {
                int order = b.Score.CompareTo(a.Score);
                return order != 0 ? order : a.Flag.Id.CompareTo(b.Flag.Id);
            });

            // Keep at least half the mobile force available for other objectives and fort defense.
            int budget = Math.Min(6, units.Count / 2);
            int axes = Math.Min(Math.Min(defensiveAxes.Count, tuning.FrontCapacity), budget);
            for (int i = 0; i < axes && nextFrontScreen.Count < budget; i++)
            {
                var axis = defensiveAxes[i];
                bool mainEffort = i == 0 && (axes == 1 || axis.Score > defensiveAxes[1].Score * 1.4);
                int limit = Math.Min(mainEffort ? 5 : 3, budget - nextFrontScreen.Count - (axes - i - 1));
                bool armor = axis.Contact?.Kind == ZKind.Vehicle && axis.Contact.DamageIsMissile;
                int minimum = armor || axis.Threat != null && axis.Threat.attack_damage_radius >= 45 ? 2 : 1;
                double cover = 0;
                for (int slot = 0; slot < limit && (slot < minimum || cover < axis.Pressure * 1.15); slot++)
                {
                    if (!AddScreenUnit(axis.Flag, axis.Contact, axis.Threat, slot, out double power)) break;
                    cover += power;
                }
            }
            ReplaceScreen();
        }

        bool AddScreenUnit(ZObject flag, ZObject contact, ZUnitSettings threat, int slot, out double power)
        {
            double dx = home.CenterX - flag.CenterX, dy = home.CenterY - flag.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double back = Math.Min(72, length * .35);
            int spread = (slot % 2 == 0 ? -slot / 2 : (slot + 1) / 2) * 44;
            int x = flag.CenterX + (int)((back * dx - spread * dy) / length);
            int y = flag.CenterY + (int)((back * dy + spread * dx) / length);
            ZObject winner = null;
            double best = 0;
            power = 0;
            foreach (var unit in units)
            {
                if (!unit.CanAttack() || unit.Health < unit.MaxHealth * .40 || planned.Contains(unit.Id) ||
                    unit == fortReserve || unit == sortieCrew || unit == diversionUnit || siegeCrew.Contains(unit) ||
                    unit == primaryFront.Runner || unit == secondaryFront.Runner ||
                    unit == primaryFront.Cover || unit == secondaryFront.Cover ||
                    unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                    HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    ZAiGeometry.DistanceSquared(unit, x, y) > 520L * 520 || InWithdrawalArea(unit, x, y) ||
                    ScreenContains(nextFrontScreen, unit)) continue;
                if (unit.Waypoints.Count != 0 && unit.Waypoints[0].mode == WpMode.Move &&
                    unit.Waypoints[0].refId >= 0 && world.Get(unit.Waypoints[0].refId) is ZObject target &&
                    target.Type == "flag" && !world.AreAllied(team, target.Owner))
                {
                    double eta = ZAiGeometry.Distance(unit, target) / Math.Max(1, unit.AiTravelSpeed);
                    if (eta <= 3 || CanApproachFlag(unit, target) && ForecastAllowsAdvance(unit, target, eta)) continue;
                }
                if (unit.AttackObject != null && ZAiGeometry.DistanceSquared(unit, x, y) > 80L * 80) continue;
                double travel = SalvageTravel(unit, x, y, before: 18);
                if (travel >= 18) continue;
                double strength = ZAiCombat.Power(unit) * ScreenMatchup(unit.AttackRadius, unit.MoveSpeed, threat);
                if (contact != null)
                {
                    if (!unit.CanAttackObject(contact)) continue;
                    double exchange = AdjustForDuelReference(unit, contact, ZAiCombat.Exchange(unit, contact, true)) *
                        GrenadeFirepowerMultiplier(unit, contact) / GrenadeFirepowerMultiplier(contact, unit);
                    strength *= Math.Sqrt(Math.Clamp(exchange, .08, 3));
                }
                double score = strength / (1 + travel * .17) * (ScreenCovers(unit) ? 1.20 : 1);
                if (score <= best) continue;
                best = score;
                winner = unit;
                power = strength;
            }
            if (winner == null) return false;
            nextFrontScreen.Add((winner, ZWaypoint.Move(x, y)));
            return true;
        }

        void ReplaceScreen()
        {
            foreach (var (unit, order) in frontScreen)
                if (!ScreenContains(nextFrontScreen, unit) && Alive(unit) && unit.Owner == team &&
                    !planned.Contains(unit.Id) && unit.CanOverwriteWP() && unit.AttackObject == null &&
                    unit.Waypoints.Count != 0 && MaintainsDefense(unit, order))
                    orders.Stop(unit, null);
            frontScreen.Clear();
            frontScreen.AddRange(nextFrontScreen);
        }

        static double ScreenMatchup(int reach, int speed, ZUnitSettings threat)
        {
            if (threat == null) return 1;
            if (reach >= threat.attack_radius) return 1.22;
            double exposedApproach = threat.attack_radius - reach + threat.attack_damage_radius * .5;
            return speed >= threat.move_speed * 1.35 && exposedApproach <= speed * threat.attack_speed * .65 ? 1 : .68;
        }

        bool ScreenCovers(ZObject unit) => ScreenContains(frontScreen, unit);

        static bool ScreenContains(List<(ZObject Unit, ZWaypoint Post)> screen, ZObject unit)
        {
            foreach (var member in screen)
                if (member.Unit == unit) return true;
            return false;
        }

        bool ForecastAllowsAdvance(ZObject unit, ZObject flag, double travel)
        {
            if (level != ZBotDifficulty.Zod || world.Time < 50 || flag.Owner == team) return true;
            FrontPressure(flag, out double contactAt, out var contact);
            if (contact != null && contactAt <= travel + 2 && contact.CanAttackObject(unit))
            {
                double exchange = Engagement(unit, contact);
                if (exchange < tuning.EngageRatio && !HasFireSupport(unit, contact) &&
                    (IsRobotAgainstTank(unit, contact) || !CanCommitAttack(unit, contact, exchange))) return false;
            }
            var forecast = ReinforcementsAt(flag);
            var threat = forecast.LeadThreat;
            if (threat == null || forecast.LeadAt > travel + 7 ||
                ScreenMatchup(unit.AttackRadius, unit.MoveSpeed, threat) >= 1 && unit.Health >= unit.MaxHealth * .55)
                return true;
            double cover = ZAiCombat.Power(unit) * .75;
            foreach (var ally in allies)
            {
                if (ally == unit || ally.Stunned || !ally.CanAttack()) continue;
                int supportRange = Math.Max(70, ally.AttackRadius);
                if (ZAiGeometry.DistanceSquared(ally, flag.CenterX, flag.CenterY) > (long)supportRange * supportRange) continue;
                if (ally.Waypoints.Count > 0 && ally.Waypoints[0].mode == WpMode.Move &&
                    ZAiGeometry.DistanceSquared(flag, ally.Waypoints[0].x, ally.Waypoints[0].y) >
                        (long)supportRange * supportRange) continue;
                cover += ZAiCombat.Power(ally) * ScreenMatchup(ally.AttackRadius, ally.MoveSpeed, threat);
            }
            return cover >= (travel + 7 <= 30 ? forecast.Near : forecast.Soon) * .85;
        }

        void ReviewUnsupportedAdvances()
        {
            foreach (var unit in units)
            {
                if (planned.Contains(unit.Id) || IsFrontCover(unit) || unit == fortReserve || siegeCrew.Contains(unit) ||
                    unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() || unit.AttackObject != null ||
                    unit.Waypoints.Count == 0) continue;
                var order = unit.Waypoints[0];
                if (order.mode != WpMode.Move || order.refId < 0 ||
                    world.Get(order.refId) is not ZObject flag || flag.Type != "flag" ||
                    flag.Owner != Team.Neutral && world.AreAllied(team, flag.Owner)) continue;
                double gap = ZAiGeometry.Distance(unit, flag);
                if (gap < 65 || gap > 365) continue;
                if (!ForecastAllowsAdvance(unit, flag, gap / Math.Max(1, unit.AiTravelSpeed)))
                    orders.Stop(unit, null);
            }
        }
    }
}

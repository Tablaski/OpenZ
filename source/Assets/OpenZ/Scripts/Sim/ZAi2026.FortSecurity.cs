using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double FortEntryForecastSeconds = 70;
        ZObject fortReserve;
        string fortCannonOrder;
        double nextFortReview, nextCounterattack, exposureSince = -1;
        int reserveX, reserveY;
        bool gateReservePriority, reserveAtPerimeter;
        ZObject perimeterThreat;
        ZObject committedFortIntruder;
        double committedFortArrival = double.PositiveInfinity;
        int perimeterX, perimeterY;
        double perimeterArrival;
        readonly HashSet<int> cornerDefenders = new();

        ZAiTeamPlay.Threat WarnOfFortEntry(ZAiTeamPlay.Threat current)
        {
            committedFortIntruder = null;
            committedFortArrival = double.PositiveInfinity;
            if (sight.HasLimitedInformation || !home.GetCreationMovePoint(out int x, out int y)) return current;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.IsMinion || enemy.Stunned || !enemy.CanMove ||
                    enemy.Waypoints.Count == 0 || !home.CanEnterFort(enemy.Owner)) continue;
                int index = enemy.Waypoints[0].mode == WpMode.Dodge ? 1 : 0;
                if (index >= enemy.Waypoints.Count) continue;
                var order = enemy.Waypoints[index];
                if (order.mode != WpMode.EnterFort || order.refId != home.Id) continue;
                double arrival = SalvageTravel(enemy, x, y, boarding: true,
                    before: Math.Min(FortEntryForecastSeconds, committedFortArrival));
                if (arrival >= committedFortArrival) continue;
                committedFortArrival = arrival;
                committedFortIntruder = enemy;
            }
            if (committedFortIntruder == null || committedFortArrival >= Math.Min(30, current.Deadline)) return current;
            return new ZAiTeamPlay.Threat(home, committedFortIntruder, Math.Max(1.7, current.Urgency),
                committedFortArrival, current.BombardmentDeadline);
        }

        void PlanFortSecurity()
        {
            if (!home.GetCreationMovePoint(out int gateX, out int gateY)) return;
            bool review = world.Time >= nextFortReview;
            if (review)
            {
                nextFortReview = world.Time + tuning.Strategy;
                ReviewFortExposure(gateX, gateY);
                PlanFortCannon(gateX, gateY);
            }
            if (level == ZBotDifficulty.Zod) PlanFortCounterattack(gateX, gateY);
            if (homeThreatened && !gateReservePriority && !reserveAtPerimeter || fortReserve == null || !Alive(fortReserve) ||
                fortReserve.Owner != team || !Commandable(fortReserve) || !fortReserve.CanAttack() ||
                fortReserve.Stunned || fortReserve.BehaviorDodging || fortReserve.AttackObject != null ||
                !fortReserve.CanOverwriteWP()) return;
            if (fortReserve.Waypoints.Count != 0 && HasMissionOtherThanCombat(fortReserve)) return;
            if (planned.Contains(fortReserve.Id)) return;
            // An immediate defense is handled separately. Let a viable driver flank take priority over a preventive post.
            if (tuning.AdvancedTacticChance > 0 && InMicroFocus(fortReserve) &&
                (driverFlanks.ContainsKey(fortReserve.Id) || TryStartDriverCrossfire(fortReserve))) return;
            if (MaintainsDefense(fortReserve, ZWaypoint.Move(reserveX, reserveY)) ||
                IssueMove(fortReserve, reserveX, reserveY))
                planned.Add(fortReserve.Id);
        }

        void ReviewFortExposure(int gateX, int gateY)
        {
            var previous = fortReserve;
            fortReserve = null;
            reserveAtPerimeter = false;
            if (level == ZBotDifficulty.Zod) ReviewFortPerimeter(gateX, gateY);
            double horizon = tuning.FortHorizon;
            double pressure = 0;
            foreach (var contact in contacts.Values)
            {
                if (contact.Power <= 0) continue;
                double age = world.Time - contact.SeenAt;
                if (age >= tuning.Memory) continue;
                double dx = gateX - contact.X, dy = gateY - contact.Y;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                if (contact.Mobile && distance > 160 && dx * contact.Vx + dy * contact.Vy < -distance * 3)
                    continue;
                double eta = contact.Mobile ? Math.Max(0, distance - 96) / Math.Max(1, contact.Speed)
                    : distance <= contact.AttackRange ? 0 : double.PositiveInfinity;
                if (eta >= horizon) continue;
                pressure += contact.Power * (1 - .65 * eta / horizon) * (1 - age / tuning.Memory);
            }
            bool exposedFront = false;
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || flag.Owner == Team.Neutral || world.AreAllied(team, flag.Owner) ||
                    ZAiGeometry.DistanceSquared(flag, gateX, gateY) > 420L * 420) continue;
                exposedFront = true;
                break;
            }

            double staticPower = 0;
            foreach (var ally in allies)
            {
                if (ally.Kind == ZKind.Cannon && ally.CanAttack() && ally.AttackRadius > 0 &&
                    ZAiGeometry.DistanceSquared(ally, gateX, gateY) <= (long)ally.AttackRadius * ally.AttackRadius &&
                    !world.EngageBarrierBetween(ally.CenterX, ally.CenterY, gateX, gateY))
                    staticPower += ZAiCombat.Power(ally);
            }
            double needed = pressure * (.65 + .35 * (1 - home.Health / (double)Math.Max(1, home.MaxHealth)));
            if (world.Time >= 30 && (exposedFront || home.Health < home.MaxHealth * .65))
                needed = Math.Max(needed, 28);
            double gateRisk = Math.Max(0, needed - staticPower);
            bool anticipateEntry = level == ZBotDifficulty.Zod && committedFortIntruder != null &&
                !FixedDefensesStopEntry(committedFortIntruder, gateX, gateY);
            if (anticipateEntry) gateRisk = Math.Max(28, gateRisk);
            bool perimeterOpen = perimeterThreat != null && !CannonCovers(perimeterX, perimeterY);
            bool preventBreach = level == ZBotDifficulty.Zod && world.Time >= 75 && units.Count >= 6 &&
                exposedFront && !CannonCovers(gateX, gateY);
            if (gateRisk <= 0 && !perimeterOpen && !preventBreach) exposureSince = -1;
            else if (exposureSince < 0) exposureSince = world.Time;

            int cornerX = 0, cornerY = 0;
            double cornerRisk = ExposedCorner(gateX, gateY, out cornerX, out cornerY);
            double gateDeadline = level == ZBotDifficulty.Zod ? GateApproachDeadline(gateX, gateY) : double.PositiveInfinity;
            if (anticipateEntry) gateDeadline = Math.Min(gateDeadline, committedFortArrival);
            bool imminentEntry = gateDeadline <= 30 && gateDeadline <= homeThreat.BombardmentDeadline;
            bool keepGateCovered = level == ZBotDifficulty.Zod && cornerRisk > 0 && staticPower == 0 &&
                units.Count >= 2 && homeThreat.BombardmentDeadline > 15;
            gateReservePriority = imminentEntry || keepGateCovered || anticipateEntry;
            if (keepGateCovered) gateRisk = Math.Max(28, gateRisk);
            bool guardCorner = !gateReservePriority && cornerRisk > 0 && cornerRisk >= gateRisk;
            if (!guardCorner && gateRisk <= 0 && !perimeterOpen) return;

            // Leave small opening armies free unless danger is already close.
            if (units.Count < 3 && !homeThreatened && !anticipateEntry && pressure < 28 && cornerRisk < 28) return;
            double reserveHorizon = anticipateEntry ? Math.Max(horizon * .55, Math.Min(50, gateDeadline - 3)) : horizon * .55;
            double score = 0;
            foreach (var unit in units)
            {
                if (unit == sortieCrew || unit == diversionUnit || unit == bridgeShooter ||
                    unit.Stunned || unit.BehaviorDodging || !unit.CanAttack() || !unit.CanOverwriteWP() ||
                    planned.Contains(unit.Id) || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    unit.AttackObject != null) continue;
                int x, y, frontX = 0, frontY = 0;
                bool intercept = perimeterOpen && !imminentEntry && !guardCorner &&
                    CanCommitAttack(unit, perimeterThreat) &&
                    TryPerimeterPost(unit, gateX, gateY, out frontX, out frontY);
                if (intercept)
                {
                    x = frontX;
                    y = frontY;
                }
                else
                {
                    if (!guardCorner && gateRisk <= 0) continue;
                    bool post = guardCorner ? TryCornerPost(unit, home, cornerX, cornerY, out x, out y) :
                        gateReservePriority ? TryGateInterceptPost(unit, gateX, gateY, out x, out y) :
                        TryReservePoint(unit, gateX, gateY, out x, out y);
                    if (!post) continue;
                }
                double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y));
                double eta = gateReservePriority || intercept ? SalvageTravel(unit, x, y, before: reserveHorizon) :
                    distance / Math.Max(1, unit.AiTravelSpeed);
                if (eta > reserveHorizon) continue;
                if (intercept && eta + Math.Max(1.75, unit.AiWeaponWait) > perimeterArrival + 5) continue;
                double value = ZAiCombat.Power(unit) / (1 + eta / 6);
                if (gateReservePriority)
                    value *= eta <= gateDeadline ? 1.35 : .65 / (1 + eta - gateDeadline);
                value *= (unit == previous ? 1.2 : 1) *
                    (1 - tuning.FortRankingError * .5 * Occasion(unit.Id, home.Id, 33));
                if (value <= score) continue;
                score = value;
                fortReserve = unit;
                reserveAtPerimeter = intercept;
                reserveX = x;
                reserveY = y;
            }
        }

        bool FixedDefensesStopEntry(ZObject intruder, int gateX, int gateY)
        {
            double dx = intruder.CenterX - gateX, dy = intruder.CenterY - gateY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < 1) return false;
            double step = Math.Min(32, distance / 4);
            double speed = Math.Max(1, Math.Max(intruder.AiTravelSpeed, intruder.RealMoveSpeed));
            double damage = 0;
            foreach (var gun in allies)
            {
                if (gun.Kind != ZKind.Cannon && !gun.IsFortDefender || !gun.CanAttackObject(intruder)) continue;
                int range = gun.RangeTo(intruder);
                double covered = 0;
                for (int i = 0; i < 4; i++)
                {
                    double offset = (i + .5) * step / distance;
                    int x = gateX + (int)(dx * offset), y = gateY + (int)(dy * offset);
                    if (ZAiGeometry.DistanceSquared(gun, x, y) <= (long)range * range &&
                        !world.EngageBarrierBetween(gun.CenterX, gun.CenterY, x, y) &&
                        (!gun.LosActive || world.Sight.Clear(gun.CenterX, gun.CenterY, world.Sight.ExemptOf(gun), x, y, 0)))
                        covered += step;
                }
                double firingTime = covered / speed;
                double reload = Math.Max(0, gun.AiWeaponWait - (committedFortArrival - firingTime));
                double flight = gun.DamageIsMissile ? range / (double)Math.Max(1, gun.MissileSpeed) : 0;
                damage += ExpectedCombatFirepower(gun, intruder) * Math.Max(0, firingTime - reload - flight - .75);
                if (damage >= intruder.Health * SupportDamageMargin) return true;
            }
            return false;
        }

        void ReviewFortPerimeter(int gateX, int gateY)
        {
            perimeterThreat = null;
            perimeterArrival = double.PositiveInfinity;
            var zone = world.ZoneOf(home);
            if (zone == null || !zone.Contains(gateX, gateY)) return;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.IsMinion || !enemy.CanMove || enemy.Stunned ||
                    !enemy.CanAttack() || ZAiGeometry.DistanceSquared(enemy, gateX, gateY) > 720L * 720) continue;
                double dx = gateX - enemy.CenterX, dy = gateY - enemy.CenterY;
                double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                bool inside = zone.Contains(enemy.CenterX, enemy.CenterY);
                if (!inside && dx * enemy.Dx + dy * enemy.Dy < distance * 2 &&
                    (sight.HasLimitedInformation || !SalvageOrder(enemy, home, WpMode.EnterFort)))
                    continue;
                int edgeX = Math.Clamp(enemy.CenterX, zone.X, zone.X + zone.W);
                int edgeY = Math.Clamp(enemy.CenterY, zone.Y, zone.Y + zone.H);
                double boundaryX = dx == 0 ? 0 : (edgeX - enemy.CenterX) / dx;
                double boundaryY = dy == 0 ? 0 : (edgeY - enemy.CenterY) / dy;
                double entry = Math.Max(boundaryX, boundaryY);
                double seconds = entry * distance / Math.Max(1, enemy.AiTravelSpeed);
                if (seconds >= perimeterArrival || seconds > 20) continue;
                double post = Math.Min(1, entry + 24 / distance);
                int x = enemy.CenterX + (int)(dx * post), y = enemy.CenterY + (int)(dy * post);
                using var grid = world.Path.Kind(world.GridKindOf(enemy));
                if (!world.Path.InSameRegion(enemy.CenterX, enemy.CenterY, gateX, gateY, enemy.IsRobot)) continue;
                perimeterThreat = enemy;
                perimeterX = x;
                perimeterY = y;
                perimeterArrival = seconds;
            }
        }

        bool TryPerimeterPost(ZObject unit, int gateX, int gateY, out int x, out int y)
        {
            double dx = gateX - perimeterX, dy = gateY - perimeterY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double step = Math.Min(distance, Math.Clamp(unit.RangeTo(perimeterThreat) * .55, 24, 96));
            x = perimeterX + (int)(dx * step / distance);
            y = perimeterY + (int)(dy * step / distance);
            return Reachable(unit, x, y) && !world.EngageBarrierBetween(x, y, perimeterX, perimeterY);
        }

        bool CannonCovers(int x, int y)
        {
            foreach (var ally in allies)
                if (ally.Kind == ZKind.Cannon && ally.CanAttack() &&
                    ZAiGeometry.DistanceSquared(ally, x, y) <= (long)ally.AttackRadius * ally.AttackRadius &&
                    !world.EngageBarrierBetween(ally.CenterX, ally.CenterY, x, y)) return true;
            return false;
        }

        double GateApproachDeadline(int x, int y)
        {
            double deadline = double.PositiveInfinity;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || !enemy.CanMove || enemy.Stunned || !home.CanEnterFort(enemy.Owner)) continue;
                long square = ZAiGeometry.DistanceSquared(enemy, x, y);
                if (square > 370L * 370) continue;
                double distance = Math.Sqrt(square);
                if (distance > 112 &&
                    (!contacts.TryGetValue(enemy.Id, out var contact) ||
                     (x - enemy.CenterX) * contact.Vx + (y - enemy.CenterY) * contact.Vy <= distance * 2))
                    continue;
                using var grid = world.Path.Kind(world.GridKindOf(enemy));
                if (!world.Path.InSameRegion(enemy.CenterX, enemy.CenterY, x, y, enemy.IsRobot)) continue;
                double arrival = Math.Max(0, distance - 20) / Math.Max(1, enemy.AiTravelSpeed);
                deadline = Math.Min(deadline, arrival);
            }
            return deadline;
        }

        bool TryGateInterceptPost(ZObject unit, int gateX, int gateY, out int x, out int y)
        {
            double dx = gateX - home.CenterX, dy = gateY - home.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            int side = (unit.CenterX - gateX) * -dy + (unit.CenterY - gateY) * dx < 0 ? -1 : 1;
            for (int i = 0; i < 2; i++)
            {
                int shoulder = (i == 0 ? side : -side) * 40;
                x = gateX + (int)((dx * 24 - dy * shoulder) / length);
                y = gateY + (int)((dy * 24 + dx * shoulder) / length);
                if (Reachable(unit, x, y) && !world.EngageBarrierBetween(x, y, gateX, gateY)) return true;
            }
            return TryReservePoint(unit, gateX, gateY, out x, out y);
        }

        void PlanFortCounterattack(int gateX, int gateY)
        {
            if (!homeThreatened || units.Count < 2 || world.Time < nextCounterattack) return;
            nextCounterattack = world.Time + .75;
            // A corner sortie needs a unit left at the entrance, or an existing gun covering it.
            if (gateReservePriority && (fortReserve == null || !Alive(fortReserve) || fortReserve.Owner != team)) return;

            ZObject defender = null, target = null;
            double best = 0;
            foreach (var attacker in enemies)
            {
                if (attacker.AttackObject != home || attacker == defenseThreat || !attacker.CanAttack() ||
                    ZAiGeometry.DistanceSquared(attacker, gateX, gateY) <= 128L * 128) continue;
                bool engaged = false;
                foreach (var ally in allies)
                    if (ally.AttackObject == attacker || SalvageOrder(ally, attacker, WpMode.Attack))
                    {
                        engaged = true;
                        break;
                    }
                if (engaged) continue;

                double deadline = Math.Min(18, homeThreat.BombardmentDeadline);
                foreach (var unit in units)
                {
                    if (unit == fortReserve || unit == sortieCrew || IsFrontCover(unit) ||
                        planned.Contains(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                        HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) || unit.AttackObject != null ||
                        !unit.CanAttackObject(attacker) || !SafeShot(unit, attacker) ||
                        ZAiGeometry.DistanceSquared(unit, attacker.CenterX, attacker.CenterY) > 400L * 400) continue;
                    double time = TimeToFire(unit, attacker, deadline);
                    if (time > deadline || !CanCommitAttack(unit, attacker)) continue;
                    double score = ZAiCombat.Firepower(attacker) / (1 + time);
                    if (score <= best) continue;
                    defender = unit;
                    target = attacker;
                    best = score;
                }
            }
            if (defender != null) Issue(defender, target, WpMode.Attack, reason: "Counterattack a fort bombardment");
        }

        double ExposedCorner(int gateX, int gateY, out int bestX, out int bestY)
        {
            bestX = bestY = 0;
            double worst = 0;
            for (int side = 0; side < 4; side++)
            {
                int x = home.LocX + ((side & 1) == 0 ? 0 : home.WidthPix);
                int y = home.LocY + ((side & 2) == 0 ? 0 : home.HeightPix);
                double risk = 0, coveredThreat = 0, cover = 0;
                cornerDefenders.Clear();
                foreach (var contact in contacts.Values)
                {
                    if (contact.Power <= 0 || contact.AttackRange <= 0 ||
                        (contact.X < home.CenterX) != (x < home.CenterX) ||
                        (contact.Y < home.CenterY) != (y < home.CenterY)) continue;
                    double age = world.Time - contact.SeenAt;
                    if (age >= tuning.Memory) continue;
                    double dx = contact.X - x, dy = contact.Y - y;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance > contact.AttackRange && dx * contact.Vx + dy * contact.Vy > distance * 3)
                        continue;
                    double firingDistance = Math.Min(distance, contact.AttackRange);
                    int fireX = x + (int)(dx * firingDistance / Math.Max(1, distance));
                    int fireY = y + (int)(dy * firingDistance / Math.Max(1, distance));
                    // The entrance planner owns threats that can already be met at the gate.
                    if (Math.Abs(fireX - gateX) <= 48 && Math.Abs(fireY - gateY) <= 48) continue;
                    if (distance > contact.AttackRange && !contact.Mobile) continue;
                    double eta = (distance - firingDistance) / Math.Max(1, contact.Speed);
                    if (eta >= tuning.FortHorizon) continue;
                    bool covered = false;
                    foreach (var ally in allies)
                        if (ally.Kind == ZKind.Cannon && ally.CanAttack() &&
                            ZAiGeometry.DistanceSquared(ally, fireX, fireY) <= (long)ally.AttackRadius * ally.AttackRadius &&
                            !world.EngageBarrierBetween(ally.CenterX, ally.CenterY, fireX, fireY))
                        {
                            covered = true;
                            if (cornerDefenders.Add(ally.Id)) cover += ZAiCombat.Power(ally);
                        }
                    double threat = contact.Power * (1 - .65 * eta / tuning.FortHorizon) *
                        (1 - age / tuning.Memory);
                    if (covered) coveredThreat += threat;
                    else risk += threat;
                }
                risk += Math.Max(0, coveredThreat - cover);
                if (risk <= worst) continue;
                worst = risk;
                bestX = x;
                bestY = y;
            }
            return worst;
        }

        bool TryCornerPost(ZObject unit, ZObject fort, int cornerX, int cornerY, out int x, out int y)
        {
            int dx = cornerX < fort.CenterX ? -1 : 1;
            int dy = cornerY < fort.CenterY ? -1 : 1;
            x = cornerX + dx * 48;
            y = cornerY + dy * 48;
            if (Reachable(unit, x, y)) return true;
            x = cornerX + dx * 64;
            y = cornerY - dy * 24;
            if (Reachable(unit, x, y)) return true;
            x = cornerX - dx * 24;
            y = cornerY + dy * 64;
            return Reachable(unit, x, y);
        }

        bool TryReservePoint(ZObject unit, int gateX, int gateY, out int x, out int y)
        {
            double dx = gateX - home.CenterX, dy = gateY - home.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            int side = (unit.CenterX - gateX) * -dy + (unit.CenterY - gateY) * dx < 0 ? -1 : 1;
            for (int i = 0; i < 2; i++)
            {
                int offset = (i == 0 ? side : -side) * 64;
                x = gateX + (int)((dx * 64 - dy * offset) / length);
                y = gateY + (int)((dy * 64 + dx * offset) / length);
                if (Reachable(unit, x, y)) return true;
            }
            x = y = 0;
            return false;
        }

        void PlanFortCannon(int gateX, int gateY)
        {
            for (int i = 0; i < home.StoredCannons.Count; i++)
            {
                string type = home.StoredCannons[i];
                if (type == fortCannonOrder)
                {
                    for (int index = home.Queue.Count - 1; index >= 0; index--)
                        if (home.Queue[index] == type) orders.Cancel(home, index);
                    if (home.CurUnit == type) orders.StopProductionKeepQueue(home);
                    fortCannonOrder = null;
                }
                if (world.DuelAllowsUnit(type) && FindFortCannonSpot(type, gateX, gateY, out int x, out int y, rankCoverage: true) &&
                    orders.PlaceCannon(home, x, y, i)) return;
            }

            if (fortCannonOrder != null && home.CurUnit != fortCannonOrder &&
                !home.Queue.Contains(fortCannonOrder) && !home.StoredCannons.Contains(fortCannonOrder))
                fortCannonOrder = null;
            bool opening = level == ZBotDifficulty.Zod && CanOpenWithFortCannon(gateX, gateY);
            if (!opening && (exposureSince < 0 || world.Time - exposureSince < tuning.FortBuildDelay) || units.Count < 3 ||
                fortCannonOrder != null || home.StoredCannons.Count > 0 || world.UnitLimitReached(team) ||
                world.CannonsInZone(home) >= ZObject.MAX_STORED_CANNONS) return;
            bool perimeterGap = level == ZBotDifficulty.Zod && perimeterThreat != null &&
                ZAiGeometry.DistanceSquared(home, perimeterX, perimeterY) < 400L * 400 && !CannonCovers(perimeterX, perimeterY);
            if (level == ZBotDifficulty.Zod)
            {
                if (!perimeterGap && CannonCovers(gateX, gateY)) return;
            }
            else
                foreach (var ally in allies)
                    if (ally.Kind == ZKind.Cannon && ally.CanAttack() &&
                        ZAiGeometry.DistanceSquared(ally, gateX, gateY) <= (long)ally.AttackRadius * ally.AttackRadius) return;
            bool betterThanGatling = false;
            if (level == ZBotDifficulty.Zod)
                foreach (string type in world.ProductionUnits(home))
                    if (type != "gatling" && world.S.Unit(type) is ZUnitSettings alternative && alternative.Damage > 0)
                    { betterThanGatling = true; break; }
            if (level == ZBotDifficulty.Zod) PrepareProductionOpposition(home, fallbackToObservedArmy: opening);
            string best = null;
            bool restart = false;
            double bestValue = 0;
            foreach (string type in world.ProductionUnits(home))
            {
                if (!ZBuildLists.IsCannon(type)) continue;
                if (type == "gatling" && betterThanGatling) continue;
                if (type == home.CurUnit || home.Queue.Contains(type)) return;
                var stats = world.S.Unit(type);
                if (stats == null || stats.Damage <= 0 ||
                    !FindFortCannonSpot(type, gateX, gateY, out int x, out int y, rankCoverage: true)) continue;
                double seconds = Math.Max(1, home.BuildTimeModified(stats.build_time));
                bool mustRestart = level == ZBotDifficulty.Zod && EmergencyAtHome &&
                    HomeCannonReadyAfter(seconds) > homeThreat.Deadline;
                if (mustRestart && (seconds + tuning.Strategy > homeThreat.Deadline || home.Queue.Count != 0)) continue;
                double value = stats.Damage * Math.Min(300, stats.attack_radius) /
                    (Math.Max(.2, stats.attack_speed) * (level == ZBotDifficulty.Zod ? seconds : Math.Sqrt(seconds)));
                if (level == ZBotDifficulty.Zod)
                {
                    var site = CannonPosition(x, y);
                    if (perimeterGap && CannonCanFire(stats, site, perimeterX, perimeterY)) value *= 1.65;
                    double nominal = cannonDirections.Length * (double)stats.attack_radius * stats.attack_radius;
                    double usable = Math.Min(1.3, CannonCoverage(stats, site) / nominal);
                    value *= (.5 + .5 * usable) * Math.Sqrt(ProductionMatchupMultiplier(type, diversify: false));
                }
                if (value <= bestValue) continue;
                best = type;
                restart = mustRestart;
                bestValue = value;
            }
            if (best != null && (restart || opening ? orders.Production(home, best) : orders.QueueProduction(home, best)))
                fortCannonOrder = best;
        }

        bool CanOpenWithFortCannon(int gateX, int gateY)
        {
            if (world.Time > 12 || openingFortVehicle != null || home.BuiltCount != 0 ||
                home.Queue.Count != 0 || units.Count < 5 ||
                home.BuildLevel < 3 || EmergencyAtHome || CannonCovers(gateX, gateY)) return false;
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) ||
                    ZAiGeometry.DistanceSquared(flag, gateX, gateY) > 540L * 540 ||
                    ZAiGeometry.DistanceSquared(flag, gateX, gateY) < 160L * 160) continue;
                if (!world.Path.InSameRegion(gateX, gateY, flag.CenterX, flag.CenterY, true)) continue;
                return true;
            }
            return false;
        }

        double HomeCannonReadyAfter(double buildSeconds)
        {
            double time = home.ProductionTimeLeft + buildSeconds + tuning.Strategy;
            foreach (string queued in home.Queue)
                if (world.S.Unit(queued) is ZUnitSettings stats)
                    time += home.BuildTimeModified(stats.build_time);
            return time;
        }

        bool FindFortCannonSpot(string type, int gateX, int gateY, out int bestX, out int bestY, bool rankCoverage = false)
        {
            bestX = bestY = 0;
            var stats = world.S.Unit(type);
            if (stats == null || stats.attack_radius <= 0 || world.ZoneOf(home) == null) return false;
            rankCoverage &= level == ZBotDifficulty.Zod;
            double best = double.PositiveInfinity;
            long bestCoverage = -1;
            int reach = level == ZBotDifficulty.Zod ? CannonMaxRange(stats) : stats.attack_radius;
            int centerX = gateX / 16, centerY = gateY / 16;
            double approachX = gateX - home.CenterX, approachY = gateY - home.CenterY;
            double approachLength = Math.Sqrt(approachX * approachX + approachY * approachY);
            for (int y = centerY - 8; y <= centerY + 8; y++)
            for (int x = centerX - 8; x <= centerX + 8; x++)
            {
                int px = x * 16 + 16, py = y * 16 + 16;
                int dx = px - gateX, dy = py - gateY;
                int distanceSquared = dx * dx + dy * dy;
                bool onApproach = dx * approachX + dy * approachY >= 0 &&
                    Math.Abs(dx * approachY - dy * approachX) < 32 * approachLength;
                if (onApproach || distanceSquared < 48 * 48 || distanceSquared > (long)reach * reach) continue;
                double score = distanceSquared;
                bool coversPerimeter = false;
                var position = default(CannonFiringPosition);
                if (level == ZBotDifficulty.Zod)
                {
                    position = CannonPosition(x, y);
                    if (!CannonCanFire(stats, position, gateX, gateY)) continue;
                    if (position.OnFort) score *= .72;
                    if (perimeterThreat != null)
                    {
                        coversPerimeter = CannonCanFire(stats, position, perimeterX, perimeterY);
                        if (!coversPerimeter) score += (long)stats.attack_radius * stats.attack_radius;
                    }
                }
                if (!rankCoverage && score >= best || !world.CannonPlacable(home, x, y)) continue;
                long coverage = rankCoverage ? CannonCoverage(stats, position) : 0;
                if (rankCoverage && coversPerimeter) coverage += 2L * stats.attack_radius * stats.attack_radius;
                if (coverage < bestCoverage || coverage == bestCoverage && score >= best) continue;
                bestCoverage = coverage;
                best = score;
                bestX = x;
                bestY = y;
            }
            return best < double.PositiveInfinity;
        }

        static readonly (int X, int Y)[] cannonDirections = {
            (100, 0), (87, 50), (50, 87), (0, 100), (-50, 87), (-87, 50),
            (-100, 0), (-87, -50), (-50, -87), (0, -100), (50, -87), (87, -50)
        };

        readonly struct CannonFiringPosition
        {
            internal readonly int X, Y, Height, SightExemption;
            internal readonly bool OnFort;

            internal CannonFiringPosition(int x, int y, int height, int exemption, bool onFort)
            {
                X = x; Y = y; Height = height; SightExemption = exemption; OnFort = onFort;
            }
        }

        static int CannonMaxRange(ZUnitSettings stats) => ZWorld.HighGroundDeviation ?
            ZWorld.HighGroundRange(stats.attack_radius) : stats.attack_radius;

        CannonFiringPosition CannonPosition(int tileX, int tileY)
        {
            int x = tileX * 16 + 16, y = tileY * 16 + 16;
            bool onFort = home != null && x >= home.LocX && x < home.LocX + home.WidthPix &&
                y >= home.LocY && y < home.LocY + home.HeightPix && world.AreaIsFortTurret(tileX, tileY);
            int platform = world.PlatformSeatIdAt(tileX + 1, tileY + 1);
            int height = onFort ? ZWorld.HighLevelTop : world.PlatformDeckLevel(tileX + 1, tileY + 1);
            return new CannonFiringPosition(x, y, height, platform != 0 ? platform : onFort ? home.Id : 0, onFort);
        }

        bool CannonCanFire(ZUnitSettings stats, CannonFiringPosition site, int targetX, int targetY)
        {
            int tileX = targetX >> 4, tileY = targetY >> 4;
            if (!world.Path.TileOnMap(tileX, tileY)) return false;
            int range = ZWorld.HighGroundDeviation && site.Height > world.PlatformDeckLevel(tileX, tileY)
                ? ZWorld.HighGroundRange(stats.attack_radius) : stats.attack_radius;
            long dx = (long)site.X - targetX, dy = (long)site.Y - targetY;
            return dx * dx + dy * dy <= (long)range * range &&
                !world.EngageBarrierBetween(site.X, site.Y, targetX, targetY) &&
                (!ZWorld.LosDeviation || ZObject.CannonUsesArcingFire(stats.name) ||
                    world.Sight.ClearUncached(site.X, site.Y, site.SightExemption, targetX, targetY,
                        world.PlatformSeatIdAt(tileX, tileY)));
        }

        long CannonCoverage(ZUnitSettings stats, CannonFiringPosition site)
        {
            int radius = site.Height > ZWorld.HighLevelGround ? CannonMaxRange(stats) : stats.attack_radius;
            int inner = radius * 55 / 100, outer = radius * 93 / 100;
            long area = 0;
            foreach (var direction in cannonDirections)
            {
                if (CoversAt(direction, inner)) area += (long)inner * inner;
                if (CoversAt(direction, outer)) area += (long)outer * outer;
            }
            return area;

            bool CoversAt((int X, int Y) direction, int distance)
            {
                int x = site.X + direction.X * distance / 100, y = site.Y + direction.Y * distance / 100;
                return (world.Path.TilePassable(x >> 4, y >> 4, true) || world.Path.TilePassable(x >> 4, y >> 4, false)) &&
                    CannonCanFire(stats, site, x, y);
            }
        }
    }
}

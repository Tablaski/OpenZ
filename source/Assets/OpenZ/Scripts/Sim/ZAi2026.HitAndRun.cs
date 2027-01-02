using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        public bool UseAi2026IsolationManeuvers { get; set; }
    }

    internal sealed partial class ZAi2026
    {
        enum IsolationPhase { Approach, Fire, Withdraw }

        readonly Dictionary<int, (int Target, int X, int Y, IsolationPhase Phase, double Until, double ReloadUntil,
            int TargetHealth)>
            isolationOrders = new();
        readonly List<int> expiredIsolationOrders = new();
        readonly Dictionary<int, double> isolationRetryAt = new();
        readonly Dictionary<int, (int Target, bool Corrected)> skilledAngles = new();
        int isolationSearches, movingFireSearches;

        void BeginIsolationCycle()
        {
            isolationSearches = 0;
            movingFireSearches = 0;
            expiredIsolationOrders.Clear();
            foreach (var (id, plan) in isolationOrders)
            {
                var unit = world.Get(id);
                if ((!world.UseAi2026IsolationManeuvers && !hitAndRunAssignments.ContainsKey(id)) ||
                    unit == null || !Alive(unit) || unit.Owner != team ||
                    !OwnsIsolationOrder(unit, plan.Target, plan.X, plan.Y, plan.Phase))
                    expiredIsolationOrders.Add(id);
            }
            foreach (int id in expiredIsolationOrders) isolationOrders.Remove(id);
            expiredIsolationOrders.Clear();
            foreach (var (id, retry) in isolationRetryAt)
                if (world.Time >= retry) expiredIsolationOrders.Add(id);
            foreach (int id in expiredIsolationOrders) isolationRetryAt.Remove(id);
            expiredIsolationOrders.Clear();
            foreach (var (id, angle) in skilledAngles)
                if (!(isolationOrders.TryGetValue(id, out var plan) && plan.Target == angle.Target) &&
                    !(hitAndRunAssignments.TryGetValue(id, out var attack) && attack.Target == angle.Target) &&
                    !(world.Get(id) is ZObject actor && Alive(actor) && CurrentHitAndRunTarget(actor)?.Id == angle.Target))
                    expiredIsolationOrders.Add(id);
            foreach (int id in expiredIsolationOrders) skilledAngles.Remove(id);
        }

        static bool OwnsIsolationOrder(ZObject unit, int target, int x, int y, IsolationPhase phase)
        {
            if (unit.Waypoints.Count == 0) return true;
            var wp = unit.Waypoints[0];
            return phase == IsolationPhase.Fire ? wp.mode == WpMode.Attack && wp.refId == target :
                wp.mode == WpMode.Move && wp.refId < 0 && wp.x == x && wp.y == y;
        }

        bool StartIsolationManeuver(ZObject unit)
        {
            if (unit == fortReserve || unit == sortieCrew || isolationRetryAt.ContainsKey(unit.Id) ||
                hitAndRunAssignments.ContainsKey(unit.Id) ||
                !HitAndRunEligible(unit) || unit.IsMinion || WithdrawalInProgress(unit) ||
                unit.IsElectroWeapon || unit.Type == ZFlameTank.Type) return false;

            var wp = unit.Waypoints.Count > 0 ? unit.Waypoints[0] : ZWaypoint.Cleared;
            if (wp.mode is not (WpMode.None or WpMode.Move or WpMode.Attack or WpMode.Agro)) return false;
            bool traveling = wp.mode == WpMode.Move;
            var focus = wp.mode is WpMode.Attack or WpMode.Agro ? world.Get(wp.refId) : unit.AttackObject;
            int pursuers = 0;
            if (traveling)
            {
                if (focus == null && unit.AttackObject is { CanMove: false } emplacement &&
                    enemies.Contains(emplacement) && TryMovingWithdrawalFire(unit, emplacement)) return true;
                focus = null;
                double earliest = 6;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsMobile || enemy.IsMinion || !enemy.CanAttackObject(unit) ||
                        !PursuingIsolationUnit(enemy, unit)) continue;
                    double arrival = TimeToThreatenPosition(enemy, unit, unit.CenterX, unit.CenterY, 9);
                    if (arrival > 9) continue;
                    pursuers++;
                    if (arrival > earliest) continue;
                    earliest = arrival;
                    focus = enemy;
                }
                if (pursuers == 0) return false;
            }
            if (focus == null || !focus.IsUnit || !enemies.Contains(focus))
            {
                // A defending unit may have no attack waypoint of its own.
                focus = null;
                foreach (var enemy in enemies)
                    if (enemy.IsMobile && FiringAtGroup(enemy, unit) && enemy.WithinAttackRadius(unit))
                    {
                        focus = enemy.Leader ?? enemy;
                        break;
                    }
            }
            if (focus == null) return false;
            focus = focus.Leader ?? focus;
            return TryMovingWithdrawalFire(unit, focus) ||
                (!traveling || pursuers >= 2) && focus.IsMobile && FindIsolationAngle(unit, focus, intercepted: traveling);
        }

        bool PursuingIsolationUnit(ZObject enemy, ZObject unit)
        {
            if (FiringAtGroup(enemy, unit)) return true;
            if (!contacts.TryGetValue(enemy.Id, out var contact)) return false;
            double dx = unit.CenterX - enemy.CenterX, dy = unit.CenterY - enemy.CenterY;
            double length = Math.Sqrt(dx * dx + dy * dy);
            return dx * contact.Vx + dy * contact.Vy > length * Math.Max(2, enemy.AiTravelSpeed * .45);
        }

        bool FindIsolationAngle(ZObject unit, ZObject focus, bool reengaging = false, bool intercepted = false,
            bool keepFocus = false, bool beforeNextPursuer = false)
        {
            bool expert = level == ZBotDifficulty.Zod;
            bool skilled = level == ZBotDifficulty.Skilled;
            int limit = expert ? 4 : skilled ? 2 : 1;
            if (isolationSearches >= limit || !isolationOrders.ContainsKey(unit.Id) && isolationOrders.Count >= limit)
                return false;
            var (fx, fy) = FiringApproach(unit, focus);
            double approachTime = unit.WithinAttackRadius(focus) ? 0 : SalvageTravel(unit, fx, fy);
            bool groupContact = HasIsolationInterference(unit, focus, fx, fy, approachTime + 1.5) ||
                HasIsolationInterference(unit, focus, unit.CenterX, unit.CenterY, 1.5);
            if (!groupContact && !reengaging && !intercepted) return false;
            isolationSearches++;

            double opportunityCost = 0;
            double groupExchange = double.NaN;
            if (groupContact && enemies.Contains(focus) &&
                ReferenceSides(unit, focus, fx, fy, 0, true, out var support, out var second) &&
                support == null && second != null)
            {
                double firstDps = ExpectedCombatFirepower(unit, focus);
                double secondDps = ExpectedCombatFirepower(unit, second);
                double clearTime = focus.Health / Math.Max(1, firstDps) + second.Health / Math.Max(1, secondDps);
                double incoming = ExpectedCombatFirepower(focus, unit) + ExpectedCombatFirepower(second, unit);
                double live = unit.Health / Math.Max(1, clearTime * incoming);
                groupExchange = CanUseCombatTables ? JudgeReferenceGroup(unit, focus, null, second, fx, fy, live) : live;
                opportunityCost = Math.Clamp((groupExchange - 1) * .04, 0, .10);
            }
            int own = DuelUnitIndex(unit);
            int angles = expert ? 4 : 1;
            double maxTravel = expert ? 7 : skilled ? 5 : 4.5;
            double speed = unit.AiTravelSpeed;
            double maxDistance = maxTravel * speed;
            double best = 0, bestTravel = 0;
            int bestX = 0, bestY = 0;
            ZObject selected = null;
            bool fireInPlace = false;
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            foreach (var target in enemies)
            {
                if (keepFocus && target != focus) continue;
                if (!target.IsMobile || target.IsMinion || target.Stunned || !unit.CanAttackObject(target) ||
                    !target.CanAttackObject(unit) || !SafeShot(unit, target)) continue;
                int range = unit.RangeTo(target);
                double dx = unit.CenterX - target.CenterX, dy = unit.CenterY - target.CenterY;
                double gap = Math.Sqrt(dx * dx + dy * dy);
                if (range < 28 || gap < 1 || gap > range + maxDistance ||
                    target != focus && ZAiGeometry.DistanceSquared(focus, target.CenterX, target.CenterY) >
                        (long)(range + 64) * (range + 64)) continue;
                if (!expert && range < target.RangeTo(unit) + 8 &&
                    speed <= target.AiTravelSpeed * 1.10) continue;

                if ((reengaging || intercepted) && unit.WithinAttackRadius(target))
                {
                    double window = HitAndRunReload(unit) + tuning.Tactics;
                    bool pressured = HasIsolationInterference(unit, target, unit.CenterX, unit.CenterY, window);
                    double splash = IsolationSplashGain(unit, target, window);
                    if (!pressured || splash > 0)
                    {
                        double damage = RouteDamage(unit, unit.CenterX, unit.CenterY, window);
                        double score = IsolationDuelValue(unit, target, own, unit.CenterX, unit.CenterY, damage, splash);
                        bool clearFirstShot = intercepted && HitAndRunReload(unit) <= tuning.Tactics &&
                            !target.WithinAttackRadius(unit) && damage < unit.Health * .12 &&
                            (splash > .12 || !pressured && unit.Damage >= target.Health);
                        if (score > best && (!beforeNextPursuer || CanFinishBeforePursuers(unit, target, unit.CenterX,
                            unit.CenterY, window, score)) && (clearFirstShot ||
                            FindIsolationExit(unit, target, unit.CenterX, unit.CenterY, 0, out _, out _)))
                        {
                            (selected, best) = (target, score);
                            fireInPlace = true;
                        }
                    }
                }
                if (skilled && !beforeNextPursuer &&
                    (!AllowsTactic(Tactic.IsolationAngle, unit.Id, target.Id) ||
                     skilledAngles.TryGetValue(unit.Id, out var prior) && prior.Target == target.Id && prior.Corrected))
                    continue;
                double facing = Math.Atan2(dy, dx);
                for (int step = -angles; step <= angles; step++)
                {
                    if (step == 0 && (skilled || target == focus && !reengaging)) continue;
                    double angle = facing + step * Math.PI / (expert ? 9 : skilled ? 12 : 10);
                    contacts.TryGetValue(target.Id, out var movement);
                    double lead = intercepted ? Math.Clamp((gap - range + 24) /
                        Math.Max(1, target.AiTravelSpeed + speed), 0, skilled ? 1 : 2) : 0;
                    int x = target.CenterX + (int)(movement.Vx * lead + Math.Cos(angle) * (range - 8));
                    int y = target.CenterY + (int)(movement.Vy * lead + Math.Sin(angle) * (range - 8));
                    long distance = ZAiGeometry.DistanceSquared(unit, x, y);
                    if (distance < 17 * 17 || distance > maxDistance * maxDistance ||
                        RepeatsStoppedApproach(unit, -1, x, y) || !IsolationPointOnMap(x, y) ||
                        !unit.AiSalvageLine(x, y, target) ||
                        world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY)) continue;
                    double arrival = SalvageTravel(unit, x, y, before: maxTravel) + RetreatTurnTime(unit, x, y);
                    double fireWindow = Math.Max(arrival, HitAndRunReload(unit)) + tuning.Tactics;
                    if (arrival > maxTravel || HasIsolationInterference(unit, target, x, y, fireWindow)) continue;
                    double damage = EvaluateRouteDamage(unit, x, y, fireWindow, false, out _, out _);
                    double value = IsolationDuelValue(unit, target, own, x, y, damage);
                    if (value <= 0 || beforeNextPursuer && !CanFinishBeforePursuers(unit, target, x, y, fireWindow, value) ||
                        !FindIsolationExit(unit, target, x, y, fireWindow, out _, out _)) continue;
                    double score = value - (.055 + opportunityCost) * fireWindow + (target == focus ? .05 : 0);
                    if (score <= best) continue;
                    best = score;
                    fireInPlace = false;
                    (selected, bestX, bestY, bestTravel) = (target, x, y, arrival);
                    if (skilled) break;
                }
            }
            if (selected == null)
            {
                if (!reengaging) isolationRetryAt[unit.Id] = world.Time + Math.Max(.6, 2 * tuning.Tactics);
                if (keepFocus || reengaging || !(groupExchange < tuning.HoldRatio) ||
                    !BackOut(unit, focus, requireEscape: true, anticipate: true)) return false;
                world.DebugDecision?.Invoke(unit, "AI 2026", "Isolation: no safe angle and unfavorable group exchange");
                return true;
            }
            if (fireInPlace)
            {
                double reload = HitAndRunReload(unit);
                bool splash = IsolationSplashGain(unit, selected, reload + tuning.Tactics) > 0;
                return FireAtIsolatedOpponent(unit, selected, reload, splash);
            }
            bool hitAndRun = keepFocus && hitAndRunAssignments.ContainsKey(unit.Id);
            if (!(hitAndRun ? SendHitAndRunMove(unit, selected, ZWaypoint.Move(bestX, bestY), "Take a firing angle for hit and run") :
                SendIsolationMove(unit, bestX, bestY, false, "Angle to isolate an opponent"))) return false;
            if (!keepFocus) hitAndRunAssignments.Remove(unit.Id);
            if (skilled && !beforeNextPursuer)
                skilledAngles[unit.Id] = (selected.Id, skilledAngles.TryGetValue(unit.Id, out var previousAngle) &&
                    previousAngle.Target == selected.Id);
            var wp = unit.Waypoints[0];
            isolationOrders[unit.Id] = (selected.Id, wp.x, wp.y, IsolationPhase.Approach,
                world.Time + bestTravel + 2 * tuning.Tactics, 0, selected.Health);
            world.DebugDecision?.Invoke(unit, "AI 2026",
                $"Isolation: target #{selected.Id}, angle score {best:F2}, group exchange {groupExchange:F2}");
            return true;
        }

        bool FireAtIsolatedOpponent(ZObject unit, ZObject target, double reload, bool splash = false)
        {
            if (TryMovingWithdrawalFire(unit, target, splash)) return true;
            if (!Issue(unit, target, WpMode.Attack, urgent: true, reason: splash ?
                "Fire into the clustered pursuers" : "Fire at the isolated opponent")) return false;
            isolationOrders[unit.Id] = (target.Id, unit.CenterX, unit.CenterY, IsolationPhase.Fire,
                world.Time + reload + 3 * tuning.Tactics, unit.AiReloadUntil, target.Health);
            return true;
        }

        static bool CanFireWhileWithdrawing(ZObject unit) => unit.Kind == ZKind.Vehicle || unit.FiresOnMove;

        bool KeepWithdrawalTarget(ZObject unit, ZObject target)
        {
            if (!CanFireWhileWithdrawing(unit) || target == null || !Alive(target) ||
                !unit.CanAttackObject(target) || !unit.WithinAttackRadius(target) || !SafeShot(unit, target)) return false;
            unit.Engage(target);
            foreach (var member in unit.Minions)
                if (member.FiresOnMove && member.CanAttackObject(target) &&
                    member.WithinAttackRadius(target) && SafeShot(member, target))
                    member.Engage(target);
            return true;
        }

        bool TryMovingWithdrawalFire(ZObject unit, ZObject target, bool splash = false)
        {
            if (!CanFireWhileWithdrawing(unit) || !unit.WithinAttackRadius(target) || !SafeShot(unit, target) ||
                !unit.CanAttackObject(target) || !target.CanAttackObject(unit)) return false;
            if (!ReloadingAfterShotAt(unit, target)) return false;

            double dx = unit.CenterX - target.CenterX, dy = unit.CenterY - target.CenterY;
            double gap = Math.Sqrt(dx * dx + dy * dy);
            int range = unit.RangeTo(target);
            int returnRange = target.RangeTo(unit);
            double reload = HitAndRunReload(unit);
            double speed = unit.AiTravelSpeed;
            if (gap < 1 || speed <= 0 || gap > returnRange + 20 || reload > 2.5) return false;
            int limit = level == ZBotDifficulty.Zod ? 4 : level == ZBotDifficulty.Skilled ? 2 : 1;
            if (movingFireSearches >= limit) return false;
            movingFireSearches++;

            double facing = Math.Atan2(dy, dx);
            double shotReach = range - (target.CanMove ? 2 : 4);
            if (shotReach <= 0) return false;
            double best = double.NegativeInfinity, bestTravel = 0;
            int bestX = 0, bestY = 0;
            contacts.TryGetValue(target.Id, out var movement);
            int angles = level == ZBotDifficulty.Zod ? 2 : 1;
            for (int step = -angles; step <= angles; step++)
            {
                double angle = facing + step * Math.PI / (angles + 3);
                double distance = Math.Clamp(speed * (reload + 1.5), 24, 64);
                int x = unit.CenterX + (int)(Math.Cos(angle) * distance);
                int y = unit.CenterY + (int)(Math.Sin(angle) * distance);
                if (!IsolationPointOnMap(x, y) || RepeatsStoppedApproach(unit, -1, x, y) ||
                    !CanResumeHitAndRun(unit, target, x, y)) continue;
                var route = ObjectiveExposureRoute(unit, x, y);
                if (route == null) continue;
                double travel = route[route.Count - 1].Time;
                if (travel >= 4.5) continue;
                double turn = unit.Behavior?.On(ZBehaviorKey.Enabled) == true ? RetreatTurnTime(unit, x, y) : 0;
                double shot = Math.Max(reload, Math.Max(.15, turn));
                if (shot >= turn + travel) continue;
                // A reverse leg can start before the full turn estimate. Check range at the farther point.
                int segment = 0;
                var (sx, sy) = SampleObjectiveRoute(route, shot, ref segment);
                double lookAhead = Math.Min(shot, 2);
                double shotDx = sx - target.CenterX - movement.Vx * lookAhead;
                double shotDy = sy - target.CenterY - movement.Vy * lookAhead;
                if (shotDx * shotDx + shotDy * shotDy > shotReach * shotReach ||
                    !unit.AiSalvageLine(sx, sy, target) ||
                    world.EngageBarrierBetween(sx, sy, target.CenterX, target.CenterY) ||
                    HasIsolationInterference(unit, target, sx, sy, shot + tuning.Tactics) &&
                        (!splash || IsolationSplashGain(unit, target, shot) <= 0)) continue;

                double damage = RouteDamage(unit, x, y, turn + travel);
                double escapeGap = Math.Sqrt(ZAiGeometry.DistanceSquared(target, x, y));
                if (escapeGap <= gap + 5 || damage >= unit.Health * .25) continue;
                double score = (escapeGap - gap) / (travel + turn) - 25 * damage / unit.Health;
                if (score <= best) continue;
                best = score;
                (bestX, bestY, bestTravel) = (x, y, travel + turn);
            }
            if (!double.IsFinite(best) || !SendIsolationMove(unit, bestX, bestY, true,
                "Withdraw while firing", target)) return false;
            hitAndRunAssignments.Remove(unit.Id);
            var wp = unit.Waypoints[0];
            isolationOrders[unit.Id] = (target.Id, wp.x, wp.y, IsolationPhase.Withdraw,
                world.Time + bestTravel + 2 * tuning.Tactics, unit.AiReloadUntil, target.Health);
            return true;
        }

        bool SendIsolationMove(ZObject unit, int x, int y, bool urgent, string reason, ZObject fireTarget = null)
        {
            var waypoint = ZWaypoint.Move(x, y);
            waypoint.directMove = unit.Minions.Count == 0;
            bool escape = fireTarget != null && unit.IsRobot && level == ZBotDifficulty.Zod &&
                enemies.Exists(tank => ExposedToArmor(unit, tank) &&
                    ZAiGeometry.DistanceSquared(tank, x, y) > ZAiGeometry.DistanceSquared(tank, unit.CenterX, unit.CenterY) &&
                    HasRetreatExit(unit, tank, x, y));
            if (!(escape ? orders.SendWithdrawal(unit, waypoint, urgent, reason, escapeConfirmed: true) :
                orders.Send(unit, waypoint, urgent, reason))) return false;
            if (!KeepWithdrawalTarget(unit, fireTarget)) unit.Disengage();
            return true;
        }

        bool IsolationPointOnMap(int x, int y) => x >= 0 && y >= 0 &&
            x < world.Map.WidthPix && y < world.Map.HeightPix;

        bool HasIsolationInterference(ZObject unit, ZObject target, int x, int y, double window)
        {
            foreach (var enemy in enemies)
            {
                if ((enemy.Leader ?? enemy) == target) continue;
                if (enemy.IsFort ? FortIntervenesInDuel(enemy, x, y) :
                    CanCoverIsolationPoint(enemy, unit, x, y, window, clearance: 8)) return true;
            }
            return false;
        }

        bool CanCoverIsolationPoint(ZObject enemy, ZObject unit, int x, int y, double window, int clearance)
        {
            double radius = enemy.RangeTo(unit) + clearance;
            double speed = enemy.CanMove ? enemy.AiTravelSpeed : 0;
            double reach = radius + Math.Min(96, speed * window);
            if (!enemy.IsUnit || enemy.Stunned || reach <= 0 ||
                ZAiGeometry.DistanceSquared(enemy, x, y) > reach * reach || !enemy.CanAttackObject(unit)) return false;
            if (CanInterveneInDuel(enemy, unit, x, y, Math.Min(window, 1), clearance)) return true;
            if (!contacts.TryGetValue(enemy.Id, out var contact)) return false;
            // Extrapolate observed movement briefly, then allow time for a change of heading.
            double dx = contact.Vx, dy = contact.Vy;
            double lookAhead = Math.Min(2, window);
            int ex = enemy.CenterX + (int)(dx * lookAhead), ey = enemy.CenterY + (int)(dy * lookAhead);
            double closing = ((x - enemy.CenterX) * dx + (y - enemy.CenterY) * dy);
            bool following = PursuingIsolationUnit(enemy, unit);
            reach = radius + speed * (following ? Math.Max(0, window - lookAhead) : closing > 0 ? 1 : .5);
            long deltaX = (long)x - ex, deltaY = (long)y - ey;
            return deltaX * deltaX + deltaY * deltaY <= reach * reach &&
                !world.EngageBarrierBetween(ex, ey, x, y) &&
                (!enemy.LosActive || world.Sight.Clear(ex, ey, world.Sight.ExemptOf(enemy), x, y, 0));
        }

        double IsolationSplashGain(ZObject unit, ZObject target, double window)
        {
            if (!unit.DamageIsMissile || unit.DamageRadius <= 0 || !SafeShot(unit, target) ||
                world.SkirmishFriendlyFire && !SafeShot(unit, target.CenterX, target.CenterY, world.ShellScatter(unit.Type)))
                return 0;
            double flight = window + ZAiGeometry.Distance(unit, target) / Math.Max(1, unit.MissileSpeed);
            double margin = Math.Sqrt(2) * world.ShellScatter(unit.Type) + 8;
            double best = 0;
            contacts.TryGetValue(target.Id, out var first);
            foreach (var enemy in enemies)
            {
                if (enemy == target || (enemy.Leader ?? enemy) == target || !enemy.IsMobile ||
                    !PursuingIsolationUnit(enemy, unit) || !unit.CanAttackObject(enemy)) continue;
                contacts.TryGetValue(enemy.Id, out var second);
                double horizon = Math.Min(2, flight);
                double dx = target.CenterX - enemy.CenterX + (first.Vx - second.Vx) * horizon;
                double dy = target.CenterY - enemy.CenterY + (first.Vy - second.Vy) * horizon;
                double reach = Math.Sqrt(dx * dx + dy * dy) + margin;
                if (reach >= unit.DamageRadius || world.EngageBarrierBetween(target.CenterX, target.CenterY,
                    enemy.CenterX, enemy.CenterY)) continue;
                best = Math.Max(best, Math.Min(unit.Damage, enemy.Health) / (double)Math.Max(1, enemy.Health) *
                    (1 - reach / unit.DamageRadius));
            }
            return best;
        }

        double IsolationDuelValue(ZObject unit, ZObject target, int own, int x, int y, double damage, double splash = 0)
        {
            double health = unit.Health;
            if (damage > health * (level == ZBotDifficulty.Zod ? .30 : level == ZBotDifficulty.Skilled ? .18 : .08))
                return 0;
            int match = own < 0 || splash > 0 ? 0 : KnownHitAndRunMatchup(unit, own, target);
            int enemy = DuelUnitIndex(target);
            double liveAdvantage = (health - damage) / Math.Max(1, target.Health) *
                ExpectedCombatFirepower(unit, target) / Math.Max(1, ExpectedCombatFirepower(target, unit));
            if (splash > 0)
                return liveAdvantage * (.5 + splash) >= 1 ? .55 + splash - damage / health : 0;
            if (match == 0 && liveAdvantage < 1.25) return 0;
            double win = match == 0 ? .50 : (match >> 8) / 100d;
            if (CanUseCombatTables && own >= 0 && enemy >= 0 && KnowsDuel(unit, target) && MatchesFreshReference(unit) && MatchesFreshReference(target))
            {
                int terrain = ReferenceTerrain(unit, target, x, y);
                if (terrain >= 0)
                {
                    int measured = ZAi2026CombatTables.Solo(terrain, own, enemy, true);
                    if (measured != ZAi2026CombatTables.Missing) win = .4 * win + .6 * (measured & 15) / 10;
                }
            }
            double rangeEdge = unit.RangeTo(target) - target.RangeTo(unit);
            double liveAdjustment = .18 * Math.Clamp(Math.Log(Math.Max(.01, liveAdvantage)), -2, 2) +
                Math.Clamp(rangeEdge / 240, -.15, .16) - damage / health;
            double value = win + liveAdjustment;
            double required = level == ZBotDifficulty.Zod ? .48 : level == ZBotDifficulty.Skilled ? .65 : .75;
            return value >= required ? value : 0;
        }

        bool FindIsolationExit(ZObject unit, ZObject target, int fromX, int fromY, double delay, out int x, out int y)
        {
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            double dx = fromX - target.CenterX, dy = fromY - target.CenterY;
            double gap = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double distance = Math.Clamp(unit.AiTravelSpeed * 2.5, 48, 96);
            double angle = Math.Atan2(dy, dx);
            double best = double.PositiveInfinity;
            x = y = 0;
            for (int turn = -1; turn <= 1; turn++)
            {
                double heading = angle + turn * Math.PI / 4;
                int nextX = fromX + (int)(Math.Cos(heading) * distance);
                int nextY = fromY + (int)(Math.Sin(heading) * distance);
                double travel = RouteTimeFrom(unit, fromX, fromY, nextX, nextY);
                if (!double.IsFinite(travel)) continue;
                double window = delay + travel;
                if ((CanCoverIsolationPoint(target, unit, nextX, nextY, window, clearance: 0) &&
                    (unit.AiTravelSpeed <= target.AiTravelSpeed * 1.05 || gap <= target.RangeTo(unit) &&
                        gap + distance - target.AiTravelSpeed * window <= target.RangeTo(unit))) ||
                    HasIsolationInterference(unit, target, nextX, nextY, window)) continue;
                double damage = delay == 0 ? RouteDamage(unit, nextX, nextY, travel + RetreatTurnTime(unit, nextX, nextY)) : 0;
                if (damage >= unit.Health * .25 || damage + Math.Abs(turn) * .01 >= best) continue;
                best = damage + Math.Abs(turn) * .01;
                (x, y) = (nextX, nextY);
            }
            return double.IsFinite(best);
        }

        void ReviewIsolationManeuvers()
        {
            if (!world.UseAi2026IsolationManeuvers || level < ZBotDifficulty.Alright) return;
            foreach (var unit in units)
                if (CanPlanUnit(unit) && (ContinueIsolationManeuver(unit) || StartIsolationManeuver(unit)))
                    orders.Reserve(unit.Id);
        }

        bool ContinueIsolationManeuver(ZObject unit)
        {
            if (!isolationOrders.TryGetValue(unit.Id, out var plan)) return false;
            var target = world.Get(plan.Target);
            if (!OwnsIsolationOrder(unit, plan.Target, plan.X, plan.Y, plan.Phase))
            {
                isolationOrders.Remove(unit.Id);
                return false;
            }
            bool visible = target != null && Alive(target) && enemies.Contains(target);
            bool defeatedInView = target != null && !Alive(target) &&
                sight.CanSee(target.CenterX, target.CenterY, target.IsMobile);
            if (hitAndRunAssignments.ContainsKey(unit.Id)) return false;
            if (defeatedInView)
            {
                isolationOrders.Remove(unit.Id);
                var survivor = VisibleDuelSuccessor(target);
                if (survivor != null) return FindIsolationAngle(unit, survivor, reengaging: true, keepFocus: true);
                if (TryStartOrderedDuel(unit, minimumPursuers: 1) || TryLeaveNextPursuer(unit)) return true;
                return false;
            }
            bool arrived = ZAiGeometry.DistanceSquared(unit, plan.X, plan.Y) <= 16 * 16;
            double reload = HitAndRunReload(unit);
            if (plan.Phase == IsolationPhase.Withdraw)
            {
                if (!arrived && unit.Waypoints.Count != 0 && world.Time < plan.Until &&
                    RouteDamage(unit, plan.X, plan.Y, tuning.Tactics) < unit.Health * .20)
                {
                    if (visible && unit.AttackObject == null) KeepWithdrawalTarget(unit, target);
                    return true;
                }
                if (arrived && reload > tuning.Tactics * .5 && world.Time < plan.Until)
                    return true;
                bool madeProgress = defeatedInView || visible && target.Health < plan.TargetHealth;
                if (arrived && madeProgress && FindIsolationAngle(unit, target, reengaging: true)) return true;
                isolationOrders.Remove(unit.Id);
                isolationRetryAt[unit.Id] = world.Time + (madeProgress ? 2 : 4);
                return false;
            }

            if (visible && HitAndRunEligible(unit) && unit.CanAttackObject(target))
            {
                if (unit.WithinAttackRadius(target) && SafeShot(unit, target) &&
                    !HasIsolationInterference(unit, target, unit.CenterX, unit.CenterY, reload + tuning.Tactics))
                {
                    double damage = RouteDamage(unit, unit.CenterX, unit.CenterY, reload + tuning.Tactics);
                    bool favorable = IsolationDuelValue(unit, target, DuelUnitIndex(unit), unit.CenterX, unit.CenterY,
                        damage) > 0;
                    if (favorable && plan.Phase == IsolationPhase.Fire)
                    {
                        bool fired = unit.AiLastVolley.ReloadUntil > plan.ReloadUntil &&
                            unit.AiLastVolley.Target == (target.Leader ?? target).Id;
                        if (!fired && world.Time < plan.Until) return true;
                        if (fired && !CanCoverIsolationPoint(target, unit, unit.CenterX, unit.CenterY,
                            reload + tuning.Tactics, clearance: 0))
                        {
                            plan.ReloadUntil = unit.AiReloadUntil;
                            plan.Until = world.Time + reload + 3 * tuning.Tactics;
                            isolationOrders[unit.Id] = plan;
                            return true;
                        }
                    }
                    if (favorable && plan.Phase == IsolationPhase.Approach && arrived &&
                        FindIsolationExit(unit, target, unit.CenterX, unit.CenterY, 0, out _, out _) &&
                        FireAtIsolatedOpponent(unit, target, reload)) return true;
                }
                if (plan.Phase == IsolationPhase.Approach && world.Time < plan.Until && !arrived &&
                    unit.Waypoints.Count != 0 &&
                    !HasIsolationInterference(unit, target, plan.X, plan.Y, tuning.Tactics) &&
                    RouteDamage(unit, plan.X, plan.Y, tuning.Tactics) < unit.Health * .18) return true;
            }
            if (visible && !UnderActiveFire(unit) && FindIsolationExit(unit, target, unit.CenterX, unit.CenterY, 0, out int x, out int y) &&
                HasRetreatExit(unit, target, x, y) &&
                (!LastResortWithdrawal(unit, target) || LastResortEscape(unit, target, x, y)) &&
                SendIsolationMove(unit, x, y, true, "Disengage from the group", target))
            {
                var wp = unit.Waypoints[0];
                activeWithdrawalMoves[unit] = (target, wp);
                isolationOrders[unit.Id] = (target.Id, wp.x, wp.y, IsolationPhase.Withdraw, world.Time + 5, 0,
                    plan.TargetHealth);
                return true;
            }
            isolationOrders.Remove(unit.Id);
            isolationRetryAt[unit.Id] = world.Time + 2;
            if (unit.Waypoints.Count == 0 || !orders.Stop(unit, target)) return false;
            return true;
        }

        readonly Dictionary<int, (int Target, int Matchup, bool Withdrawing)> hitAndRunAssignments = new();
        readonly Dictionary<int, (int Target, ZWaypoint Move)> standoffReloads = new();
        readonly Dictionary<ZObject, (ZObject Target, ZWaypoint Move)> boostedEngagements = new();
        readonly List<ZObject> completedBoostedEngagements = new();
        readonly List<int> expiredHitAndRun = new();
        readonly List<(ZObject Unit, double Arrival)> orderedDuelPursuers = new();

        void ReviewActiveHitAndRun()
        {
            if (!AfterOpening) ReviewStandoffReloads();
            foreach (var unit in units)
            {
                if (unit.BehaviorDodging)
                {
                    ReviewDodgeFiringWindow(unit);
                    continue;
                }
                if (!CanPlanUnit(unit)) continue;
                if (level == ZBotDifficulty.Zod && unit.Type == ZFlameTank.Type && TryFlameStandoff(unit))
                {
                    hitAndRunAssignments.Remove(unit.Id);
                    continue;
                }
                if (!hitAndRunAssignments.ContainsKey(unit.Id) && CurrentHitAndRunTarget(unit) is ZObject target)
                    TrackHitAndRunTarget(unit, target);
                if (hitAndRunAssignments.ContainsKey(unit.Id) && TryHitAndRun(unit)) orders.Reserve(unit.Id);
            }
        }

        void ReviewDodgeFiringWindow(ZObject unit)
        {
            if (level != ZBotDifficulty.Zod || !IsTankThreat(unit) || !Alive(unit) ||
                unit.Stunned || unit.HumanDirectOrder || orders.IsReserved(unit.Id) ||
                !unit.CanOverwriteWP() ||
                unit.Waypoints.Count < 2 || HitAndRunReload(unit) > 0) return;

            var attack = unit.Waypoints[1];
            if (attack.mode is not (WpMode.Attack or WpMode.Agro)) return;
            var target = world.Get(attack.refId);
            if (target == null || !Alive(target) || !unit.CanAttackObject(target) ||
                !unit.WithinAttackRadius(target) || !SafeShot(unit, target)) return;

            var dodge = unit.Waypoints[0];
            double reach = unit.RangeTo(target);
            if (ZAiGeometry.DistanceSquared(target, dodge.x, dodge.y) <= reach * reach) return;
            double travel = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, dodge.x, dodge.y)) / unit.AiTravelSpeed;
            if (!double.IsFinite(travel) || travel <= 0) return;
            double BlastDamage(int x, int y) =>
                IncomingEscapeBlast(world.PendingMissiles, unit, x, y, travel) +
                IncomingEscapeBlast(world.QueuedMissiles, unit, x, y, travel);
            if (BlastDamage(dodge.x, dodge.y) < BlastDamage(unit.CenterX, unit.CenterY)) return;

            if (orders.SendCombatReaction(unit, attack, "Keep the ready shot in range", target))
                orders.Reserve(unit.Id);
        }

        // Only sample visible shooters that have fired on an actual pursuit.
        readonly Dictionary<ZObject, (ZObject Shooter, double Until)> pursuitShots = new();
        readonly List<ZObject> reviewedPursuits = new();
        readonly HashSet<Team> observedKiters = new();

        bool PursuingShooter(ZObject unit, ZObject shooter)
        {
            if (unit.WithinAttackRadius(shooter)) return false;
            if (boostedEngagements.TryGetValue(unit, out var boost) && boost.Target == shooter &&
                MaintainsDefense(unit, boost.Move)) return true;
            int index = unit.BehaviorDodging ? 1 : 0;
            if (unit.Waypoints.Count <= index) return false;
            var order = unit.Waypoints[index];
            return order.mode is WpMode.Attack or WpMode.Agro && world.Get(order.refId) is ZObject target &&
                (target.Leader ?? target) == (shooter.Leader ?? shooter);
        }

        void ObservePursuitShot(ZObject unit, ZObject shooter)
        {
            if (level == ZBotDifficulty.Noob || !shooter.IsMobile || !unit.IsMobile ||
                !world.IsHumanTeam(shooter.Owner) || world.AreAllied(team, shooter.Owner) ||
                !PursuingShooter(unit, shooter) || !sight.CanSee(shooter.CenterX, shooter.CenterY)) return;
            pursuitShots[unit] = (shooter, world.Time + 1.5);
        }

        // A path through a rock can consume the shell needed for a pursuing tank.
        readonly Dictionary<ZObject, (ZObject Foe, ZWaypoint Post, double Gap)> rockPulls = new();

        void FireOnRockPursuers()
        {
            if (rockPulls.Count == 0) return;
            reviewedPursuits.Clear();
            foreach (var (unit, pull) in rockPulls)
            {
                if (!Alive(unit) || unit.Owner != team || !Alive(pull.Foe) || world.AreAllied(team, pull.Foe.Owner) ||
                    !MaintainsDefense(unit, pull.Post) || unit.HoldPosition || unit.Stunned || unit.PathHeld ||
                    !ProactiveCombat || sight.HasLimitedInformation || EmergencyAtHome)
                {
                    reviewedPursuits.Add(unit);
                    continue;
                }
                if (!unit.WithinAttackRadius(pull.Foe) || !SafeShot(unit, pull.Foe)) continue;
                if (orders.SendCombatReaction(unit,
                    new ZWaypoint { mode = WpMode.Attack, refId = pull.Foe.Id, x = pull.Foe.CenterX, y = pull.Foe.CenterY },
                    "Fire on the exposed pursuer", pull.Foe)) reviewedPursuits.Add(unit);
            }
            foreach (var unit in reviewedPursuits) rockPulls.Remove(unit);
        }

        void ReviewRockPursuit()
        {
            if (!ProactiveCombat || sight.HasLimitedInformation || EmergencyAtHome)
            {
                rockPulls.Clear();
                return;
            }
            foreach (var unit in units)
            {
                bool holding = rockPulls.Remove(unit, out var pull);
                if (!IsTankThreat(unit) || !CanPlanUnit(unit) || HasCommittedFormation(unit) ||
                    UnderActiveFire(unit) || unit.HoldPosition) continue;
                if (holding && Pursuing(pull.Foe) && MaintainsDefense(unit, pull.Post) &&
                    (unit.PathMode != WpMode.None ||
                        ZAiGeometry.Distance(unit, pull.Foe) < pull.Gap) &&
                    FlankSegmentIsClear(unit, unit.CenterX, unit.CenterY,
                        pull.Post.x, pull.Post.y, duelTarget: pull.Foe))
                {
                    rockPulls[unit] = (pull.Foe, pull.Post, ZAiGeometry.Distance(unit, pull.Foe));
                    orders.Reserve(unit.Id);
                    continue;
                }
                if (unit.PathMode != WpMode.Attack || unit.Waypoints.Count != 2 ||
                    unit.Waypoints[0].humanOrder || unit.Waypoints[1].humanOrder || unit.Waypoints[1].mode != WpMode.Move ||
                    world.Get(unit.Waypoints[0].refId) is not { Type: "rock", Owner: Team.Neutral }) continue;
                foreach (var foe in enemies)
                {
                    if (!Pursuing(foe)) continue;
                    int dx = unit.CenterX - foe.CenterX, dy = unit.CenterY - foe.CenterY;
                    bool horizontal = Math.Abs(dx) >= Math.Abs(dy);
                    int x = unit.CenterX + (horizontal ? Math.Sign(dx) * unit.WidthPix : 0);
                    int y = unit.CenterY + (horizontal ? 0 : Math.Sign(dy) * unit.HeightPix);
                    if (!Reachable(unit, x, y) ||
                        !FlankSegmentIsClear(unit, unit.CenterX, unit.CenterY, x, y, duelTarget: foe) ||
                        !orders.SendCombatReaction(unit, ZWaypoint.Move(x, y), "Draw the pursuer away from the rock", foe)) continue;
                    unit.Disengage();
                    rockPulls[unit] = (foe, unit.Waypoints[0], ZAiGeometry.Distance(unit, foe));
                    orders.Reserve(unit.Id);
                    break;
                }

                bool Pursuing(ZObject foe) => Alive(foe) && IsTankThreat(foe) && !foe.Stunned &&
                    foe.CanAttackObject(unit) && foe.RangeTo(unit) == unit.RangeTo(foe) &&
                    !unit.WithinAttackRadius(foe) && ZAiGeometry.Distance(unit, foe) <= 1.5 * foe.RangeTo(unit) &&
                    (foe.AttackObject == unit || foe.PathMode is WpMode.Attack or WpMode.Agro &&
                        foe.Waypoints[0].refId == unit.Id);
            }
        }

        void ReviewPursuitShots()
        {
            if (pursuitShots.Count == 0) return;
            reviewedPursuits.Clear();
            foreach (var (unit, shot) in pursuitShots)
            {
                var shooter = shot.Shooter;
                reviewedPursuits.Add(unit);
                if (world.Time > shot.Until || !Alive(unit) || unit.Owner != team || !Alive(shooter) ||
                    !enemies.Contains(shooter) || !PursuingShooter(unit, shooter)) continue;
                if (!CanPlanUnit(unit) || shooter.BehaviorDodging || !RecedingFrom(unit, shooter))
                {
                    reviewedPursuits.RemoveAt(reviewedPursuits.Count - 1);
                    continue;
                }
                if (EmergencyAtHome || HasFireSupport(unit, shooter) || !OpenKitingLane(unit, shooter)) continue;
                observedKiters.Add(shooter.Owner);
                if (BackOut(unit, shooter, requireEscape: true, anticipate: true, urgentExit: true) &&
                    !PursuingShooter(unit, shooter))
                {
                    boostedEngagements.Remove(unit);
                    hitAndRunAssignments.Remove(unit.Id);
                }
            }
            foreach (var unit in reviewedPursuits) pursuitShots.Remove(unit);
        }

        static bool RecedingFrom(ZObject unit, ZObject shooter)
        {
            double dx = shooter.CenterX - unit.CenterX, dy = shooter.CenterY - unit.CenterY;
            double radial = shooter.Dx * dx + shooter.Dy * dy;
            return radial > Math.Sqrt(dx * dx + dy * dy) * Math.Max(1, unit.AiTravelSpeed * .65);
        }

        bool BreakingPursuit(ZObject unit, ZObject shooter) =>
            observedKiters.Count != 0 && observedKiters.Contains(shooter.Owner) &&
            (pursuitShots.TryGetValue(unit, out var shot) && shot.Shooter == shooter ||
             activeWithdrawalMoves.TryGetValue(unit, out var move) && move.Threat == shooter) &&
            !unit.WithinAttackRadius(shooter) && enemies.Contains(shooter) && RecedingFrom(unit, shooter);

        readonly List<(int X, int Y, double Time)> separationRoute = new();

        // A short separation move can end a chase even if a sustained race would fail.
        bool BreakFiringContact(ZObject unit, ZObject shooter)
        {
            double dx = unit.CenterX - shooter.CenterX, dy = unit.CenterY - shooter.CenterY;
            double gap = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double step = Math.Max(32, shooter.RangeTo(unit) + 24 - gap);
            int x = unit.CenterX + (int)(dx * step / gap), y = unit.CenterY + (int)(dy * step / gap);
            if (!HasRetreatExit(unit, shooter, x, y)) return false;
            double turn = RetreatTurnTime(unit, x, y);
            var route = ObjectiveExposureRoute(unit, x, y);
            if (route == null || route.Count < 2) return false;
            double duration = route[route.Count - 1].Time + turn;
            if (!double.IsFinite(duration) || duration > 8) return false;
            // Sample turning and driving together so a single reload cannot fire twice.
            separationRoute.Clear();
            separationRoute.Add((unit.CenterX, unit.CenterY, 0));
            foreach (var point in route) separationRoute.Add((point.X, point.Y, point.Time + turn));
            double damage = EvaluateRouteDamage(unit, x, y, duration, false, out _, out _, route: separationRoute) +
                IncomingEscapeBlast(world.PendingMissiles, unit, x, y, duration) +
                IncomingEscapeBlast(world.QueuedMissiles, unit, x, y, duration);
            if (damage * 1.3 >= unit.Health ||
                !orders.SendWithdrawal(unit, ZWaypoint.Move(x, y), true, "Break pursuit outside return range")) return false;
            TrackWithdrawalMove(unit, shooter);
            unit.Disengage();
            foreach (var member in unit.Minions) member.Disengage();
            return true;
        }

        // Extrapolate visible motion only. A blocked lane or a closing shot keeps the attack live.
        bool OpenKitingLane(ZObject unit, ZObject target)
        {
            const double seconds = 3;
            double dx = target.CenterX - unit.CenterX, dy = target.CenterY - unit.CenterY;
            double gap = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double vx = target.IsMoving ? target.Dx : target.AiTravelSpeed * dx / gap;
            double vy = target.IsMoving ? target.Dy : target.AiTravelSpeed * dy / gap;
            double closure = unit.AiTravelSpeed - (dx * vx + dy * vy) / gap;
            if (gap - unit.RangeTo(target) <= seconds * closure) return false;
            int x = target.CenterX + (int)(vx * seconds), y = target.CenterY + (int)(vy * seconds);
            return x >= 0 && y >= 0 && x < world.Map.width * 16 && y < world.Map.height * 16 &&
                world.Path.TilePassable(x >> 4, y >> 4, target.IsRobot) &&
                !world.EngageBarrierBetween(target.CenterX, target.CenterY, x, y);
        }

        bool AvoidKnownKite(ZObject unit, ZObject target)
        {
            if (level < ZBotDifficulty.Skilled || observedKiters.Count == 0 || !observedKiters.Contains(target.Owner) ||
                EmergencyAtHome || !CanUseCombatTables || !target.IsMobile || target.Stunned ||
                !target.CanAttackObject(unit) || unit.WithinAttackRadius(target) ||
                target.RangeTo(unit) <= unit.RangeTo(target) || !MatchesFreshReference(unit) || !MatchesFreshReference(target))
                return false;
            int terrain = ReferenceTerrain(unit, target, target.CenterX, target.CenterY);
            if (terrain < 0 || !KnowsDuel(unit, target)) return false;
            int result = ZAi2026CombatTables.Solo(terrain, DuelUnitIndex(target), DuelUnitIndex(unit), true);
            if (result == ZAi2026CombatTables.Missing || (result & 15) < CombatReferenceBand ||
                HasFireSupport(unit, target) || HasImmediateFinishingShot(unit, target)) return false;
            if (target.IsMoving && !RecedingFrom(unit, target) || !OpenKitingLane(unit, target)) return false;
            int escape = EscapeReference(unit, target);
            return escape == ZAi2026CombatTables.Missing || escape < CombatReferenceBand || RecedingFrom(unit, target);
        }

        // A cooldown can come from a blocked shot or a previous target. Neither authorizes a reload leg.
        static bool ReloadingAfterShotAt(ZObject unit, ZObject target) =>
            unit.AiWeaponReloading && unit.AiLastVolley.Target == (target.Leader ?? target).Id &&
            unit.AiLastVolley.ReloadUntil == unit.AiReloadUntil;

        // An escort has opened fire. A tank retreating from that same opponent
        // can now return behind the escort instead of leaving it in a solo duel.
        void CoverArmorEscort(ZObject escort, ZObject foe)
        {
            if (!ProactiveCombat || EmergencyAtHome || activeWithdrawalMoves.Count == 0 ||
                !IsTankThreat(escort) || !IsTankThreat(foe) || !enemies.Contains(foe) ||
                !Alive(foe) || !Alive(escort) || !foe.CanAttackObject(escort) ||
                !foe.WithinAttackRadius(escort) || !sight.CanSee(foe.CenterX, foe.CenterY, foe.IsMobile)) return;
            foreach (var u in units)
            {
                if (u == escort || !IsTankThreat(u) || !TryGetActiveWithdrawal(u, out var threat) || threat != foe ||
                    !Alive(u) || u.Stunned || u.BehaviorDodging || u.HumanDirectOrder || IsFortGuard(u) ||
                    !u.CanAttackObject(foe) || !SafeShot(u, foe) || UnderActiveFire(u) ||
                    ZAiGeometry.Distance(u, escort) > escort.RangeTo(foe) ||
                    ZAiGeometry.Distance(u, foe) <= ZAiGeometry.Distance(escort, foe)) continue;
                var (x, y) = FiringApproach(u, foe);
                if (!FlankLegIsClear(u, u.CenterX, u.CenterY, x, y, foe)) continue;
                var attack = new ZWaypoint { mode = WpMode.Attack, refId = foe.Id, x = foe.CenterX, y = foe.CenterY };
                const string reason = "Support the escort against the pursuer";
                bool together = formationOf.TryGetValue(u, out var group) && group.Members.Contains(escort);
                if (!(together ? orders.SendFormationOrder(u, attack, reason, objective: foe) :
                    orders.SendCombatReaction(u, attack, reason, foe))) continue;
                activeWithdrawalMoves.Remove(u);
                withdrawals.Remove(u.Id);
                orders.Reserve(u.Id);
                break;
            }
        }

        void ReactToStandoffShots(int firstEvent)
        {
            if (home == null) return;
            if (world.MoveSpeed1996 && level == ZBotDifficulty.Zod) ContinueBoostedEngagements();
            int end = world.Events.Count;
            for (int i = firstEvent; i < end; i++)
            {
                var shot = world.Events[i];
                if (shot.type is not (ZEventType.MissileFired or ZEventType.Hitscan or ZEventType.ElectroBolt)) continue;
                var shooter = world.Get(shot.objId);
                if (shooter == null || shooter.GhillieHiddenFrom(team)) continue;
                var target = world.Get(shot.otherId);
                if (target == null) continue;
                if (shooter.Owner != team)
                {
                    if (target.Owner == team)
                    {
                        if (shot.type == ZEventType.MissileFired && target.PathMode == WpMode.Dodge &&
                            target.Waypoints.Count > 1 && target.Waypoints[1].mode == WpMode.Move &&
                            world.Get(target.Waypoints[1].refId)?.Type == "flag" && ProactiveCombat)
                        {
                            var dodge = target.Waypoints[0];
                            int length = (int)Math.Round(Math.Sqrt(ZAiGeometry.DistanceSquared(target, dodge.x, dodge.y)));
                            SeparateArmorDodge(target, shooter.Id, shot.x, shot.y, shot.radius, shot.value, length,
                                ref dodge.x, ref dodge.y, escape: true);
                            target.Waypoints[0] = dodge;
                        }
                        ObservePursuitShot(target.Leader ?? target, shooter);
                        ReturnArmorFire(shooter, target.Leader ?? target);
                    }
                    if (world.MoveSpeed1996 && level == ZBotDifficulty.Zod && target.Owner == team)
                        TryBoostedEngagement(target.Leader ?? target, shooter);
                    continue;
                }
                // A Heavy's already queued second barrel does not restart its withdrawal.
                if (shot.type == ZEventType.MissileFired && shot.flag2) continue;
                CoverArmorEscort(shooter, target);
                shooter.AiLastVolley = ((target.Leader ?? target).Id, shooter.AiReloadUntil);
                if (!HitAndRunEligible(shooter)) continue;
                if (MakeRoomDuringReload(shooter, target) || ReverseAfterMediumVolley(shooter, target)) continue;
                if (!PrefersHitAndRun(shooter, target) || CurrentHitAndRunTarget(shooter) is ZObject engaged &&
                    engaged != target && (engaged.Leader ?? engaged) != (target.Leader ?? target)) continue;
                TrackHitAndRunTarget(shooter, target);
                if (!hitAndRunAssignments.TryGetValue(shooter.Id, out var assignment) ||
                    assignment.Target != target.Id || assignment.Withdrawing) continue;
                double reload = HitAndRunReload(shooter);
                if (TryReloadManeuver(shooter, target, reload, justFired: true))
                    hitAndRunAssignments[shooter.Id] = (target.Id, assignment.Matchup, true);
            }
        }

        void TryBoostedEngagement(ZObject unit, ZObject attacker)
        {
            // The shell can insert an automatic dodge before the bot sees its firing event.
            int commitment = unit.BehaviorDodging ? 1 : 0;
            bool pursuing = boostedEngagements.TryGetValue(unit, out var pursuit);
            if (!Alive(unit) || unit.Stunned || !unit.CanMove ||
                unit.IsMinion || unit.IsShuttle || !unit.CanOverwriteWP() || !enemies.Contains(attacker) ||
                !Alive(attacker) || !unit.CanAttackObject(attacker) || WithdrawalInProgress(unit) ||
                unit.Waypoints.Count <= commitment || unit.WithinAttackRadius(attacker) ||
                unit.RangeTo(attacker) >= attacker.RangeTo(unit) || unit.AiMoveBoostWindow1996(startMove: true) <= ZConst.TICK)
                return;
            var previous = unit.Waypoints[commitment];
            if (pursuing ? commitment == 0 || pursuit.Target != attacker || !pursuit.Move.Equals(previous)
                : previous.mode != WpMode.Attack || previous.refId != attacker.Id) return;

            var (x, y) = FiringApproach(unit, attacker);
            if (!double.IsFinite(SalvageTravel(unit, x, y))) return;
            if (orders.SendCombatReaction(unit, ZWaypoint.Move(x, y),
                "Close on the longer-range attacker under 1996 boost", attacker, approach: true))
                boostedEngagements[unit] = (attacker, unit.Waypoints[0]);
        }

        void ContinueBoostedEngagements()
        {
            if (boostedEngagements.Count == 0) return;
            completedBoostedEngagements.Clear();
            foreach (var (unit, pursuit) in boostedEngagements)
            {
                var (target, move) = pursuit;
                if (!Alive(unit) || unit.Owner != team || !Alive(target) || !enemies.Contains(target))
                {
                    completedBoostedEngagements.Add(unit);
                    continue;
                }
                if (unit.BehaviorDodging && unit.Waypoints.Count > 1 && unit.Waypoints[1].Equals(move)) continue;
                if (unit.Waypoints.Count != 0 && !unit.Waypoints[0].Equals(move))
                {
                    completedBoostedEngagements.Add(unit);
                    continue;
                }
                if (unit.AiMoveBoostWindow1996() > ZConst.TICK &&
                    (!unit.WithinAttackRadius(target) || HitAndRunReload(unit) > ZConst.TICK || !SafeShot(unit, target))) continue;
                if (!unit.CanOverwriteWP() || unit.Stunned) continue;
                if (orders.SendCombatReaction(unit, new ZWaypoint
                    { mode = WpMode.Attack, refId = target.Id, x = target.CenterX, y = target.CenterY },
                    "Resume the attack after the boosted approach", target)) completedBoostedEngagements.Add(unit);
            }
            foreach (var unit in completedBoostedEngagements) boostedEngagements.Remove(unit);
        }

        void ReviewStandoffReloads()
        {
            if (EmergencyAtHome) return;
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || !HitAndRunEligible(unit)) continue;
                if (boostedEngagements.ContainsKey(unit))
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                if (unit.HasNativeHitAndRunTracks) continue;
                var target = unit.AttackObject;
                if (standoffReloads.TryGetValue(unit.Id, out var leg))
                {
                    if (unit.Waypoints.Count != 0 && unit.Waypoints[0].Equals(leg.Move))
                        target = world.Get(leg.Target);
                    else standoffReloads.Remove(unit.Id);
                }
                double reload = HitAndRunReload(unit);
                if (reload <= ZConst.TICK && hitAndRunAssignments.TryGetValue(unit.Id, out var active) && active.Withdrawing)
                    continue;
                if (target != null && ReloadingAfterShotAt(unit, target) && PrefersHitAndRun(unit, target) &&
                    (TrySplitStandoff(unit, reload) || TryStandoffReload(unit, target, reload)))
                {
                    TrackHitAndRunTarget(unit, target);
                    if (hitAndRunAssignments.TryGetValue(unit.Id, out var assignment))
                        hitAndRunAssignments[unit.Id] = (target.Id, assignment.Matchup, true);
                    orders.Reserve(unit.Id);
                }
            }
        }

        bool TrySplitStandoff(ZObject unit, double reload)
        {
            if (level != ZBotDifficulty.Zod || !world.UseAi2026IsolationManeuvers || !unit.CanOverwriteWP()) return false;
            ObserveDuelPursuers(unit);
            if (orderedDuelPursuers.Count < 2) return false;
            var (first, arrival) = orderedDuelPursuers[0];
            var (second, otherArrival) = orderedDuelPursuers[1];
            if (arrival > 10 || otherArrival - arrival > 3 ||
                unit.RangeTo(first) <= first.RangeTo(unit) + 4 || unit.RangeTo(second) <= second.RangeTo(unit) + 4)
                return false;

            double dx = unit.CenterX - first.CenterX, dy = unit.CenterY - first.CenterY;
            double ox = unit.CenterX - second.CenterX, oy = unit.CenterY - second.CenterY;
            double gap = Math.Sqrt(dx * dx + dy * dy), otherGap = Math.Sqrt(ox * ox + oy * oy);
            if (gap < 1 || otherGap < 1 || dx * ox + dy * oy > .96 * gap * otherGap) return false;

            double horizon = Math.Clamp(arrival + tuning.Tactics, 2.5, 5);
            double boost = unit.AiMoveBoostWindow1996(startMove: true);
            double step = unit.AiTravelSpeed * horizon;
            double bearing = Math.Atan2(dy, dx);
            double best = SplitStandoffValue(unit.CenterX, unit.CenterY, out _) + 3;
            int bestX = 0, bestY = 0;
            ZObject focus = null;
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            if (standoffReloads.TryGetValue(unit.Id, out var existing) && unit.Waypoints.Count != 0 &&
                unit.Waypoints[0].Equals(existing.Move) && !unit.PathHeld &&
                SplitStandoffValue(existing.Move.x, existing.Move.y, out var existingFocus) > best)
            {
                if (unit.AiMoveBoostWindow1996() <= 0) KeepWithdrawalTarget(unit, existingFocus);
                return true;
            }
            for (int direction = 0; direction < 12; direction++)
            {
                double angle = bearing + direction * Math.PI / 6;
                int x = unit.CenterX + (int)(Math.Cos(angle) * step);
                int y = unit.CenterY + (int)(Math.Sin(angle) * step);
                if (!double.IsFinite(SalvageTravel(unit, x, y, before: horizon))) continue;
                double score = SplitStandoffValue(x, y, out var target);
                if (score <= best || RouteDamage(unit, x, y, horizon) > unit.Health * .25) continue;
                (best, bestX, bestY, focus) = (score, x, y, target);
            }
            if (focus == null) return false;
            var move = ZWaypoint.Move(bestX, bestY);
            move.fightOnWay = boost > reload && CanFireWhileWithdrawing(unit);
            if (!orders.Send(unit, move, urgent: true, reason: "Move across the attack to separate converging pursuers")) return false;
            standoffReloads[unit.Id] = (focus.Id, unit.Waypoints[0]);
            if (unit.AiMoveBoostWindow1996() <= 0) KeepWithdrawalTarget(unit, focus);
            return true;

            double SplitStandoffValue(int x, int y, out ZObject target)
            {
                double nearest = double.PositiveInfinity, next = double.PositiveInfinity;
                target = first;
                foreach (var (enemy, _) in orderedDuelPursuers)
                {
                    double clearance = PursuitGapAt(enemy, x, y, horizon) - enemy.RangeTo(unit);
                    if (clearance < nearest)
                    {
                        (next, nearest) = (nearest, clearance);
                        target = enemy;
                    }
                    else if (clearance < next) next = clearance;
                }
                // Preserve a shot at the leading pursuer while opening a gap to its support.
                double firingGap = PursuitGapAt(target, x, y, horizon) - unit.RangeTo(target);
                return nearest + Math.Clamp(next - nearest, 0, 60) * .65 - Math.Max(0, firingGap) * .75;
            }
        }

        bool TryStandoffReload(ZObject unit, ZObject target, double reload, bool justFired = false)
        {
            if (level == ZBotDifficulty.Skilled && !AllowsTactic(Tactic.Standoff, unit.Id, target.Id)) return false;
            int returnRange = target.RangeTo(unit);
            if (reload <= ZConst.TICK || !PrefersHitAndRun(unit, target) || !target.CanAttackObject(unit) ||
                unit.RangeTo(target) <= returnRange + 4 || !unit.CanAttackObject(target)) return false;

            double dx = unit.CenterX - target.CenterX, dy = unit.CenterY - target.CenterY;
            double gap = Math.Sqrt(dx * dx + dy * dy);
            if (gap <= returnRange) return false;
            bool pursuing = FiringAtGroup(target, unit) ||
                confirmedApproaches.TryGetValue(target, out var approach) && approach.Mode == WpMode.Attack &&
                (world.Get(approach.Target) is ZObject victim && (victim.Leader ?? victim) == unit);
            if (!pursuing && contacts.TryGetValue(target.Id, out var contact))
                pursuing = dx * contact.Vx + dy * contact.Vy > 2 * gap;
            if ((!pursuing && !justFired) || !target.CanMove || target.Stunned) return false;

            double horizon = Math.Max(reload, unit.AiMoveBoostWindow1996()) + tuning.Tactics;
            const double buffer = 3;
            if (standoffReloads.TryGetValue(unit.Id, out var existing) && existing.Target == target.Id &&
                unit.Waypoints.Count != 0 && unit.Waypoints[0].Equals(existing.Move) && !unit.PathHeld &&
                StandoffClearance(unit, target, existing.Move.x, existing.Move.y, horizon, returnRange) >= buffer)
            {
                if (unit.AiMoveBoostWindow1996() <= 0) KeepWithdrawalTarget(unit, target);
                return true;
            }

            if (!justFired && PursuitGapAt(target, unit.CenterX, unit.CenterY, horizon) > returnRange + buffer) return false;

            int bestX = 0, bestY = 0;
            double best = buffer;
            bool bestBoost = false;
            double moveBoost = unit.AiMoveBoostWindow1996(startMove: true);
            double travel = Math.Clamp(unit.AiTravelSpeed * (horizon + tuning.Tactics), 20, 72);
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            int lanes = level == ZBotDifficulty.Zod ? 2 : 1;
            for (int side = -lanes; side <= lanes; side++)
            {
                int x = unit.CenterX + (int)((dx - dy * side * .45) * travel / gap);
                int y = unit.CenterY + (int)((dy + dx * side * .45) * travel / gap);
                if (!IsolationPointOnMap(x, y)) continue;
                double clearance = StandoffClearance(unit, target, x, y, horizon, returnRange, plannedBoost: 0);
                bool boost = moveBoost > 0 && (reload >= moveBoost || clearance < buffer);
                if (boost)
                    clearance = StandoffClearance(unit, target, x, y,
                        Math.Max(horizon, moveBoost + tuning.Tactics), returnRange, moveBoost);
                if (clearance <= best || RouteDamage(unit, x, y, horizon) >= unit.Health * .15) continue;
                best = clearance;
                bestX = x;
                bestY = y;
                bestBoost = boost;
                if (level == ZBotDifficulty.Skilled) break;
            }

            if (best <= buffer) return false;
            var move = ZWaypoint.Move(bestX, bestY);
            move.fightOnWay = moveBoost > 0 && !bestBoost;
            const string reason = "Back out during reload before the pursuer can return fire";
            if (!SendHitAndRunMove(unit, target, move, reason)) return false;
            activeWithdrawalMoves.Remove(unit);
            standoffReloads[unit.Id] = (target.Id, unit.Waypoints[0]);
            if (!bestBoost) KeepWithdrawalTarget(unit, target);
            return true;
        }

        double StandoffClearance(ZObject unit, ZObject target, int x, int y, double horizon,
            int returnRange, double? plannedBoost = null)
        {
            var route = ObjectiveExposureRoute(unit, x, y);
            if (route == null) return double.NegativeInfinity;
            double activeBoost = unit.AiMoveBoostWindow1996();
            double boost = activeBoost > 0 ? 0 : plannedBoost ?? 0;
            double turn = unit.Behavior?.On(ZBehaviorKey.Enabled) == true ? RetreatTurnTime(unit, x, y) : ZConst.TICK;
            double clearance = double.PositiveInfinity;
            var pursuit = ObjectiveRoute(target, x, y, boarding: true);
            // Check the turn, the reload and any stop at the move destination.
            int segment = 0, pursuitSegment = 0;
            for (int sample = 0; sample <= 4; sample++)
            {
                double time = sample * horizon / 4;
                double timeMoving = Math.Max(0, time - turn);
                var (px, py) = SampleObjectiveRoute(route,
                    timeMoving + StandoffBoostTime(timeMoving, boost - turn), ref segment);
                var (tx, ty) = pursuit == null ? (target.CenterX, target.CenterY) :
                    SampleObjectiveRoute(pursuit, time, ref pursuitSegment);
                double dx = px - tx, dy = py - ty;
                clearance = Math.Min(clearance, Math.Sqrt(dx * dx + dy * dy) - returnRange);
            }
            return clearance;
        }

        static double StandoffBoostTime(double time, double window) =>
            Math.Min(time, Math.Max(0, window)) * (ZWorld.SprintPct / 100.0 - 1);

        double PursuitGapAt(ZObject unit, int x, int y, double time)
        {
            var route = ObjectiveRoute(unit, x, y, boarding: true);
            int segment = 0;
            var (px, py) = route == null ? (unit.CenterX, unit.CenterY) : SampleObjectiveRoute(route, time, ref segment);
            double dx = x - px, dy = y - py;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        void PlanHitAndRun()
        {
            expiredHitAndRun.Clear();
            foreach (var assignment in hitAndRunAssignments)
            {
                var unit = world.Get(assignment.Key);
                if (unit == null || !Alive(unit) || unit.Owner != team) expiredHitAndRun.Add(assignment.Key);
            }
            foreach (int id in expiredHitAndRun) hitAndRunAssignments.Remove(id);
            expiredHitAndRun.Clear();
            foreach (var leg in standoffReloads)
            {
                var unit = world.Get(leg.Key);
                if (unit == null || !Alive(unit) || unit.Owner != team) expiredHitAndRun.Add(leg.Key);
            }
            foreach (int id in expiredHitAndRun) standoffReloads.Remove(id);

        }

        bool HitAndRunEligible(ZObject unit) => level >= ZBotDifficulty.Skilled && unit != null && Alive(unit) && unit.Owner == team &&
            !unit.IsMinion && unit.CanMove && unit.CanAttack() && !unit.Stunned && !unit.BehaviorDodging && !unit.IsShuttle &&
            !HasMissionOtherThanCombat(unit);

        bool SendHitAndRunMove(ZObject unit, ZObject target, ZWaypoint order, string reason)
        {
            if (!orders.SendCombatReaction(unit, order, reason, target)) return false;
            unit.SetNativeHitAndRunTarget(target, unit.Waypoints[0]);
            if (formationOf.TryGetValue(unit, out var formation))
            {
                // Reload movement remains part of the focus fire, but must run at natural speed.
                if (formation.CombatTarget == target || formation.NearbyThreats.Contains(target))
                    formationReloads[unit] = (target, unit.Waypoints[0]);
                else formationDetachedOrders[unit] = unit.Waypoints[0];
                RefreshFormationPace(formation);
            }
            return true;
        }

        ZObject CurrentHitAndRunTarget(ZObject unit) =>
            unit.Waypoints.Count > 0 && unit.Waypoints[0].mode is WpMode.Attack or WpMode.Agro
                ? world.Get(unit.Waypoints[0].refId)
                : unit.AttackObject;

        bool PrefersHitAndRun(ZObject unit, ZObject target) =>
            (level != ZBotDifficulty.Skilled || target != null && (focusedDuel == null || focusedDuel == unit ||
                hitAndRunAssignments.ContainsKey(unit.Id)) &&
                AllowsTactic(Tactic.HitAndRun, unit.Id, (target.Leader ?? target).Id)) &&
            CanUseHitAndRun(unit, target);

        bool CanUseHitAndRun(ZObject unit, ZObject target)
        {
            if (target == null || !Alive(target) || !target.IsUnit || target.Owner == Team.Neutral ||
                world.AreAllied(unit.Owner, target.Owner) || !unit.CanAttackObject(target) || unit.RangeTo(target) <= 0)
                return false;
            // A reload dodge must not replace a live withdrawal or break a firing
            // position against a faster pursuer whose shots cannot be dodged.
            if (target.CanAttackObject(unit) && target.WithinAttackRadius(unit))
            {
                if (!target.DamageIsMissile && unit.AiTravelSpeed <= target.AiTravelSpeed &&
                    unit.RangeTo(target) <= target.RangeTo(unit)) return false;
                if (LosingFiringExchange(unit, target)) return false;
            }
            if (!CanUseCombatTables || !KnowsDuel(unit, target)) return true;
            int own = NativeReferenceUnit(unit), enemy = NativeReferenceUnit(target);
            if (own < 0 || enemy < 0) return true;
            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
            int terrain = ReferenceTerrain(unit, target, x, y);
            if (terrain < 0) return true;
            return !ZAi2026CombatTables.HitAndRunWinsLess(terrain, own, enemy);
        }

        void TrackHitAndRunTarget(ZObject unit, ZObject target)
        {
            if (!HitAndRunEligible(unit)) return;
            if (!PrefersHitAndRun(unit, target))
            {
                hitAndRunAssignments.Remove(unit.Id);
                unit.SetNativeHitAndRunTarget(null);
                return;
            }
            unit.SetNativeHitAndRunTarget(target);
            if (hitAndRunAssignments.TryGetValue(unit.Id, out var assignment) && assignment.Target == target.Id) return;
            int own = DuelUnitIndex(unit);
            hitAndRunAssignments[unit.Id] = (target.Id, own < 0 ? 0 : KnownHitAndRunMatchup(unit, own, target), false);
        }

        bool TryPrepareHitAndRun(ZObject unit, ZObject target)
        {
            if (unit.WithinAttackRadius(target) || !HitAndRunEligible(unit) || !PrefersHitAndRun(unit, target))
                return false;
            TrackHitAndRunTarget(unit, target);
            if (FindIsolationAngle(unit, target, keepFocus: true)) return true;
            hitAndRunAssignments.Remove(unit.Id);
            return false;
        }

        bool TryHitAndRunFromGroupLane(ZObject unit, ZObject target)
        {
            if (!HitAndRunEligible(unit) || !PrefersHitAndRun(unit, target)) return false;
            TrackHitAndRunTarget(unit, target);
            if (TryHitAndRun(unit))
            {
                orders.Reserve(unit.Id);
                return true;
            }
            hitAndRunAssignments.Remove(unit.Id);
            return false;
        }

        bool TryHitAndRun(ZObject unit)
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiReload);
            bool expert = level == ZBotDifficulty.Zod;
            if (!HitAndRunEligible(unit)) return false;
            if (!hitAndRunAssignments.ContainsKey(unit.Id) && CurrentHitAndRunTarget(unit) is ZObject engaged)
                TrackHitAndRunTarget(unit, engaged);
            bool continuing = hitAndRunAssignments.TryGetValue(unit.Id, out var assignment);
            if (!continuing && TryStartOrderedDuel(unit, minimumPursuers: 2)) return true;
            if (!continuing && (!expert || (unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move))) return false;
            double reload = HitAndRunReload(unit);
            var target = continuing ? world.GetAny(assignment.Target) : null;
            if (continuing && (target == null || !Alive(target) || !enemies.Contains(target)))
            {
                var survivor = VisibleDuelSuccessor(target);
                hitAndRunAssignments.Remove(unit.Id);
                isolationOrders.Remove(unit.Id);
                if (survivor != null && PrefersHitAndRun(unit, survivor))
                {
                    target = survivor;
                    int own = DuelUnitIndex(unit);
                    assignment = (survivor.Id, own >= 0 ? KnownHitAndRunMatchup(unit, own, survivor) : 0, false);
                    hitAndRunAssignments[unit.Id] = assignment;
                }
                else
                {
                    bool defeated = target != null && !Alive(target) && sight.CanSee(target.CenterX, target.CenterY, target.IsMobile);
                    if (defeated && (TryStartOrderedDuel(unit, minimumPursuers: 1) || TryLeaveNextPursuer(unit))) return true;
                    return false;
                }
            }
            if (continuing && !PrefersHitAndRun(unit, target))
            {
                hitAndRunAssignments.Remove(unit.Id);
                unit.SetNativeHitAndRunTarget(null);
                return false;
            }
            if (assignment.Withdrawing && reload > ZConst.TICK &&
                unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move) return true;
            if (continuing && !assignment.Withdrawing)
            {
                if (TryKeepDuelAngle(unit, target)) return true;
                if (!hitAndRunAssignments.ContainsKey(unit.Id)) return false;
            }
            bool firing = !assignment.Withdrawing && target != null && Alive(target) && FiringAtGroup(unit, target) &&
                unit.CanAttackObject(target) && unit.WithinAttackRadius(target) && SafeShot(unit, target);
            if (!continuing)
            {
                int own = DuelUnitIndex(unit);
                target = own < 0 ? null : PickIsolatedDuel(unit, own, reload, out assignment.Matchup);
                if (target == null) return false;
                assignment = (target.Id, assignment.Matchup, false);
            }
            bool alreadyAttacking = unit.Waypoints.Count > 0 && unit.Waypoints[0].mode is (WpMode.Attack or WpMode.Agro) &&
                unit.Waypoints[0].refId == target.Id;
            bool dodgeOnReload = reload > ZConst.TICK && FiringAtGroup(unit, target) &&
                ReloadingAfterShotAt(unit, target);
            if (firing && (!alreadyAttacking || dodgeOnReload) &&
                !IsIsolatedDuel(unit, target, unit.CenterX, unit.CenterY, expert ? 16 : 32))
            {
                if (FindIsolationAngle(unit, target, reengaging: true, keepFocus: true)) return true;
                // Keep the legal shot when a better firing angle is unavailable.
                if (alreadyAttacking) return true;
            }
            if (dodgeOnReload && TryReloadManeuver(unit, target, reload))
            {
                hitAndRunAssignments[unit.Id] = (target.Id, assignment.Matchup, true);
                return true;
            }
            if (!alreadyAttacking && !FireForHitAndRun(unit, target, assignment.Withdrawing)) return false;
            hitAndRunAssignments[unit.Id] = (target.Id, assignment.Matchup, false);
            return true;
        }

        bool TryReloadManeuver(ZObject unit, ZObject target, double reload, bool justFired = false)
        {
            if (reload <= ZConst.TICK || !target.CanAttackObject(unit)) return false;
            // A normal withdrawal drops the attack order. Keep the second gun in
            // the duel while its partner takes fire. Tracked reverses keep aiming.
            if (!unit.HasNativeHitAndRunTracks && ProactiveCombat && IsTankThreat(unit) && IsTankThreat(target) &&
                target.AttackObject is ZObject ally && ally != unit && ally.Owner == team && Alive(ally) &&
                IsTankThreat(ally) && (justFired || ReloadingAfterShotAt(unit, target)) && !UnderActiveFire(unit)) return false;
            if (!unit.HasNativeHitAndRunTracks)
                return TryStandoffReload(unit, target, reload, justFired) ||
                    TryRetreat(unit, target, false, requireEscape: true, anticipate: true, reloadManeuver: true);

            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            // A reload leg can outlive its target. Never leave a map-length move for the formation to follow.
            double reverseDistance = Math.Max(unit.WidthPix, unit.AiTravelSpeed * (reload + tuning.Tactics));
            if (!unit.TryHitAndRunWaypoint(target, reverseDistance, out var retreat)) return false;
            if (!SendHitAndRunMove(unit, target, retreat, "Reverse while reloading for hit and run"))
                return false;
            unit.Disengage();
            return true;
        }

        bool FireForHitAndRun(ZObject unit, ZObject target, bool resume)
        {
            if (UnsupportedGunApproach(unit, target)) return false;
            if (!resume) return Issue(unit, target, WpMode.Attack, reason: "Engage for hit and run");
            if (!CanAttackObjective(unit, target, target.CenterX, target.CenterY, urgent: true)) return false;
            var attack = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = target.CenterX,
                y = target.CenterY, attackTo = true };
            return orders.SendCombatReaction(unit, attack, "Resume fire after the hit-and-run reload", target);
        }

        ZObject VisibleDuelSuccessor(ZObject defeated)
        {
            if (defeated == null || Alive(defeated) ||
                !sight.CanSee(defeated.CenterX, defeated.CenterY, defeated.IsMobile)) return null;
            for (var successor = defeated.Successor; successor != null; successor = successor.Successor)
                if (Alive(successor) && enemies.Contains(successor)) return successor;
            foreach (var member in defeated.Minions)
                if (Alive(member) && enemies.Contains(member)) return member;
            return null;
        }

        bool TryKeepDuelAngle(ZObject unit, ZObject target)
        {
            if (isolationOrders.TryGetValue(unit.Id, out var plan) && plan.Target == target.Id &&
                plan.Phase != IsolationPhase.Fire && OwnsIsolationOrder(unit, plan.Target, plan.X, plan.Y, plan.Phase) &&
                unit.Waypoints.Count != 0 && world.Time < plan.Until &&
                ZAiGeometry.DistanceSquared(unit, plan.X, plan.Y) > 16L * 16 &&
                HasDuelFiringLine(unit, target, plan.X, plan.Y) &&
                !HasIsolationInterference(unit, target, plan.X, plan.Y, tuning.Tactics))
                return true;
            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
            if (HasDuelFiringLine(unit, target, x, y) &&
                !HasIsolationInterference(unit, target, x, y, HitAndRunReload(unit) + 1)) return false;
            if (FindIsolationAngle(unit, target, reengaging: true, keepFocus: true)) return true;
            if (unit.WithinAttackRadius(target) && SafeShot(unit, target)) return false;
            // A failed angle on the old opponent must not cancel a different fight every review.
            if (unit.Waypoints.Count != 0 && unit.PathMode is WpMode.Attack or WpMode.Agro &&
                world.Get(unit.Waypoints[0].refId) is { Kind: ZKind.Cannon } gun && gun != target &&
                Alive(gun) && unit.CanAttackObject(gun) && unit.Health > gun.Damage &&
                !UnsupportedGunApproach(unit, gun))
            {
                hitAndRunAssignments.Remove(unit.Id);
                isolationOrders.Remove(unit.Id);
                unit.SetNativeHitAndRunTarget(null);
                return false;
            }
            if (unit.Waypoints.Count != 0 && orders.Stop(unit, target)) orders.Reserve(unit.Id);
            return true;
        }

        bool HasDuelFiringLine(ZObject unit, ZObject target, int x, int y) =>
            !world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) && unit.AiSalvageLine(x, y, target);

        void ObserveDuelPursuers(ZObject unit)
        {
            orderedDuelPursuers.Clear();
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile || enemy.IsMinion || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                if (!FiringAtGroup(enemy, unit) && confirmedApproaches.TryGetValue(enemy, out var order) &&
                    order.Mode == WpMode.Attack && world.Get(order.Target) is ZObject otherTarget &&
                    (otherTarget.Leader ?? otherTarget) != unit) continue;
                double eta = ObservedApproachArrival(enemy, unit, out double confidence);
                if (confidence < .62)
                {
                    if (!FiringAtGroup(enemy, unit)) continue;
                    var (x, y) = FiringApproach(enemy, unit);
                    eta = enemy.WithinAttackRadius(unit) ? 0 : SalvageTravel(enemy, x, y, before: ApproachHorizon);
                }
                if (double.IsFinite(eta) && eta < ApproachHorizon)
                    orderedDuelPursuers.Add((enemy, Math.Max(eta, enemy.AiWeaponWait)));
            }
            orderedDuelPursuers.Sort((a, b) => a.Arrival != b.Arrival
                ? a.Arrival.CompareTo(b.Arrival) : a.Unit.Id.CompareTo(b.Unit.Id));
        }

        bool TryStartOrderedDuel(ZObject unit, int minimumPursuers)
        {
            if (!HitAndRunEligible(unit)) return false;
            ObserveDuelPursuers(unit);
            if (orderedDuelPursuers.Count < minimumPursuers) return false;
            var (target, _) = orderedDuelPursuers[0];
            if (!CanUseHitAndRun(unit, target) || !SafeShot(unit, target)) return false;
            int own = DuelUnitIndex(unit);
            int matchup = own >= 0 ? KnownHitAndRunMatchup(unit, own, target) : 0;
            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
            double firstShot = TimeToFire(unit, target, 8);
            double damage = double.IsFinite(firstShot) ? RouteDamage(unit, x, y, firstShot) : unit.Health;
            double value = IsolationDuelValue(unit, target, own, x, y, damage);
            bool inPlace = CanFinishBeforePursuers(unit, target, x, y, firstShot, value) &&
                (!HasIsolationInterference(unit, target, x, y, firstShot + 1)) &&
                Issue(unit, target, WpMode.Attack, urgent: true, reason: "Finish the leading pursuer before the next arrives");
            if (!inPlace && !FindIsolationAngle(unit, target, reengaging: true, intercepted: true,
                keepFocus: true, beforeNextPursuer: true)) return false;
            hitAndRunAssignments[unit.Id] = (target.Id, matchup, false);
            return true;
        }

        bool CanFinishBeforePursuers(ZObject unit, ZObject target, int x, int y, double firstShot, double score)
        {
            if (!double.IsFinite(firstShot) || score < .70) return false;
            double volley = ExpectedCombatFirepower(unit, target) * Math.Max(.25, unit.ReloadSeconds);
            if (volley <= 0) return false;
            int health = target.Health;
            foreach (var member in target.Minions)
                if (Alive(member) && enemies.Contains(member)) health += member.Health;
            double finish = firstShot + Math.Max(0, Math.Ceiling(health / volley) - 1) * Math.Max(.25, unit.ReloadSeconds);
            if (unit.DamageIsMissile)
                finish += Math.Sqrt(ZAiGeometry.DistanceSquared(target, x, y)) / Math.Max(1, unit.MissileSpeed);
            foreach (var (other, _) in orderedDuelPursuers)
            {
                if ((other.Leader ?? other) == (target.Leader ?? target)) continue;
                double contact = TimeToThreatenPosition(other, unit, x, y, finish + tuning.Tactics + 1);
                if (contact <= finish + tuning.Tactics + 1) return false;
            }
            return true;
        }

        bool TryLeaveNextPursuer(ZObject unit)
        {
            if (UnderActiveFire(unit)) return false;
            ObserveDuelPursuers(unit);
            if (orderedDuelPursuers.Count == 0) return false;
            var (pursuer, arrival) = orderedDuelPursuers[0];
            return arrival < ApproachHorizon && ZAiCombat.Exchange(unit, pursuer, detailed: level >= ZBotDifficulty.Skilled) < tuning.HoldRatio &&
                BackOut(unit, pursuer, requireEscape: true, anticipate: true, urgentExit: true);
        }

        ZObject PickIsolatedDuel(ZObject unit, int own, double reload, out int matchup)
        {
            ZObject selected = null;
            matchup = 0;
            double best = double.NegativeInfinity;
            if (DuelAlreadyInProgress(unit, null)) return null;
            foreach (var enemy in enemies)
            {
                if (enemy.Leader != null && Alive(enemy.Leader)) continue;
                bool higherValue = selected != null && PreferCoArrivingTarget(unit, enemy, selected);
                if (selected != null && PreferCoArrivingTarget(unit, selected, enemy) ||
                    !CanIsolateForHitAndRun(unit, own, enemy, reload, out var candidate,
                        minimumRank: higherValue ? double.NegativeInfinity : best)) continue;
                selected = enemy;
                matchup = candidate.Matchup;
                best = candidate.Rank;
            }
            return selected;
        }

        bool CanIsolateForHitAndRun(ZObject unit, int own, ZObject target, double reload,
            out (int Advantage, double Rank, int Matchup) candidate, double minimumRank = double.NegativeInfinity,
            int knownMatchup = 0, bool reengaging = false)
        {
            candidate = default;
            if (own < 0 || !target.IsUnit || !Alive(target) ||
                !PrefersHitAndRun(unit, target) || knownMatchup == 0 && DuelAlreadyInProgress(unit, target)) return false;
            bool expert = level == ZBotDifficulty.Zod;
            int reach = unit.RangeTo(target);
            int approachMargin = reengaging ? 112 : expert ? 48 : 24;
            long approachLimit = (long)reach + approachMargin;
            long distanceSquared = ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY);
            if (approachLimit < 0 || distanceSquared > approachLimit * approachLimit) return false;
            int enemyReach = target.RangeTo(unit);
            if (!expert && reach < enemyReach + 32) return false;
            double distance = Math.Sqrt(distanceSquared);
            double approach = unit.WithinAttackRadius(target) ? 0 : Math.Max(0, distance - Math.Max(0, reach - 8));
            double intoRange = approach / Math.Max(1, distance);
            int firingX = unit.CenterX + (int)((target.CenterX - unit.CenterX) * intoRange);
            int firingY = unit.CenterY + (int)((target.CenterY - unit.CenterY) * intoRange);
            double arrival = approach > 0 ? SalvageTravel(unit, firingX, firingY) : 0;
            if (!double.IsFinite(arrival)) return false;
            double firingWindow = Math.Max(arrival, reload) + tuning.Tactics;
            bool outsideReturnFire = TimeToThreatenPosition(target, unit, firingX, firingY, firingWindow) > firingWindow;
            if (approach > 0 && (stoppedApproaches.ContainsKey(unit.Id) || FortLaneTurret(unit) != null) &&
                (RepeatsStoppedApproach(unit, target.Id, firingX, firingY) ||
                    !FlankLegIsClear(unit, unit.CenterX, unit.CenterY, firingX, firingY,
                        duelTarget: target))) return false;
            if (!IsIsolatedDuel(unit, target, firingX, firingY, expert ? 16 : 32)) return false;

            int matchup = knownMatchup != 0 ? knownMatchup : KnownHitAndRunMatchup(unit, own, target);
            int winChance = matchup >> 8;
            int minimumWin = expert ? 45 : 60;
            // Keep the rank of an existing favorable opening. A new measurement can admit a borderline option.
            if (expert && !outsideReturnFire && winChance < minimumWin && winChance >= minimumWin - 10 &&
                CanUseCombatTables && knownMatchup == 0 &&
                MatchesFreshReference(unit) && MatchesFreshReference(target))
            {
                int terrain = ReferenceTerrain(unit, target, firingX, firingY);
                if (terrain >= 0)
                {
                    int result = ZAi2026CombatTables.Solo(terrain, own, DuelUnitIndex(target), true);
                    if (result != ZAi2026CombatTables.Missing)
                    {
                        int band = result & 15;
                        if (band < CombatReferenceBand) return false;
                        winChance = band * 10;
                        matchup = winChance << 8 | matchup & byte.MaxValue;
                    }
                }
            }
            if (winChance < minimumWin && !outsideReturnFire) return false;
            int maxHealth = Math.Max(1, unit.MaxHealth);
            double distancePenalty = distance / 8;
            if (minimumRank > double.NegativeInfinity &&
                winChance + (int)(100d * unit.Health / maxHealth) - distancePenalty <= minimumRank) return false;
            double incoming = outsideReturnFire ? 0 : HitAndRunDamage(unit, target, firingWindow,
                matchup & byte.MaxValue);
            incoming += IncomingEscapeBlast(world.PendingMissiles, unit, firingX, firingY, firingWindow) +
                IncomingEscapeBlast(world.QueuedMissiles, unit, firingX, firingY, firingWindow);
            if (unit.Health <= incoming) return false;
            int advantage = winChance + (int)(100 * (unit.Health - incoming) / maxHealth);
            double rank = advantage - distancePenalty;
            if (rank <= minimumRank) return false;

            var group = target.Leader ?? target;
            foreach (var pairing in hitAndRunAssignments)
            {
                if (pairing.Key == unit.Id) continue;
                var otherTarget = world.Get(pairing.Value.Target);
                if (otherTarget != null && (otherTarget.Leader ?? otherTarget) == group) return false;
            }

            if ((!outsideReturnFire && (reach <= enemyReach + 16 || !expert) && !CanOpenGap(unit, target)) ||
                !SafeShot(unit, target) || (distance > reach && !Reachable(unit, target.CenterX, target.CenterY, 6))) return false;
            candidate = (advantage, rank, matchup);
            return true;
        }

        double HitAndRunDamage(ZObject unit, ZObject target, double fireWindow, int lossPercent)
        {
            double liveTargetFraction = target.Health / (double)Math.Max(1, target.MaxHealth);
            double damage = unit.MaxHealth * (lossPercent / 100d) * liveTargetFraction;
            if (HitAndRunReload(target) <= fireWindow)
                damage = Math.Max(damage, target.Damage);
            return damage;
        }

        double HitAndRunReload(ZObject unit)
        {
            if (unit.IsElectroWeapon)
                return unit.ElPhase == ElectroPhase.Recharging ? (unit.ElReadyTick - world.TickIndex) * ZConst.TICK : 0;
            if (unit.Type == ZFlameTank.Type)
            {
                double elapsed = world.Time - unit.FlameBurstStartedAt;
                return unit.FlameBurstDuration > 0 && elapsed >= unit.FlameBurstDuration
                    ? Math.Max(0, unit.FlameBurstDuration + unit.FlameCooldownDuration - elapsed) : 0;
            }
            return unit.AiWeaponWait;
        }
    }
}
